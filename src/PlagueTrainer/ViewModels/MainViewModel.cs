using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Threading;
using PlagueTrainer.Controls;
using PlagueTrainer.Models;
using PlagueTrainer.Services;

namespace PlagueTrainer.ViewModels;

/// <summary>
/// 壳层 ViewModel：持有后端、五个页面 VM、导航、toast、500ms 快照轮询与热键分发。
/// 所有 UI 状态均来自 <see cref="ITrainerBackend"/>，不包含任何内存读写。
/// </summary>
public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly ITrainerBackend _backend;
    private readonly ISoundService _sound;
    private readonly AppSettings _settings;
    private readonly DispatcherTimer _timer;

    private TrainerSnapshot _snapshot = TrainerSnapshot.Disconnected();
    private bool _refreshing;
    private bool _hasSnapshot;
    private bool _isConnected;
    private bool _disposed;
    private NavItem? _selectedNav;
    private PageViewModel _currentPage;
    private string _uptimeText = "00:00:00";

    public event EventHandler? PageChanged;

    public MainViewModel(ITrainerBackend backend, ISoundService sound, AppSettings settings, bool persistSettings = true)
    {
        _backend = backend;
        _sound = sound;
        _settings = settings;
        Motion.ReduceMotion = settings.ReduceMotion;

        Toasts = new ToastCenter();
        General = new GeneralViewModel(backend, sound, Toasts);
        Alien = new AlienViewModel(backend, sound, Toasts);
        Unlock = new UnlockViewModel(backend, sound, Toasts);
        Overview = new OverviewViewModel(backend, sound, Toasts, General, Alien, Unlock);
        Settings = new SettingsViewModel(backend, sound, Toasts, settings, persistSettings);

        NavItems = new ObservableCollection<NavItem>
        {
            new() { Key = "overview", Title = "总览", English = "OVERVIEW", Index = 0, Icon = IconGeometries.Overview, Page = Overview },
            new() { Key = "general", Title = "常规修改", English = "GENERAL", Index = 1, Icon = IconGeometries.Sliders, Page = General },
            new() { Key = "alien", Title = "异星体", English = "XENOLITH", Index = 2, Icon = IconGeometries.Crystal, Page = Alien },
            new() { Key = "unlock", Title = "解锁", English = "UNLOCKS", Index = 3, Icon = IconGeometries.LockOpen, Page = Unlock },
            new() { Key = "settings", Title = "设置", English = "SETTINGS", Index = 4, Icon = IconGeometries.Gear, Page = Settings },
        };

        _currentPage = Overview;
        _selectedNav = NavItems[0];
        _selectedNav.IsSelected = true;

        NavigateCommand = new RelayCommand(p =>
        {
            if (p is NavItem item) SelectedNav = item;
            else if (p is string key) NavigateTo(key);
        });

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _timer.Tick += async (_, _) => await RefreshAsync();
    }

    public OverviewViewModel Overview { get; }
    public GeneralViewModel General { get; }
    public AlienViewModel Alien { get; }
    public UnlockViewModel Unlock { get; }
    public SettingsViewModel Settings { get; }

    public ObservableCollection<NavItem> NavItems { get; }
    public ToastCenter Toasts { get; }
    public ObservableCollection<ToastViewModel> ToastItems => Toasts.Items;
    public ICommand NavigateCommand { get; }

    public PageViewModel CurrentPage
    {
        get => _currentPage;
        private set
        {
            if (ReferenceEquals(_currentPage, value)) return;
            _currentPage = value;
            OnPropertyChanged();
            PageChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public NavItem? SelectedNav
    {
        get => _selectedNav;
        set
        {
            if (value is null || ReferenceEquals(_selectedNav, value)) return;
            if (_selectedNav is not null) _selectedNav.IsSelected = false;
            _selectedNav = value;
            value.IsSelected = true;
            OnPropertyChanged();
            CurrentPage = value.Page;
            if (_hasSnapshot) _sound.Play(SoundCue.Tap);
        }
    }

    public bool IsConnected
    {
        get => _isConnected;
        private set
        {
            if (SetProperty(ref _isConnected, value)) OnPropertyChanged(nameof(ConnectionLabel));
        }
    }

    public string ConnectionLabel => _isConnected ? "已连接" : "未连接";
    public string ProcessLine => _snapshot.IsConnected ? $"{_snapshot.ProcessName} · PID {_snapshot.ProcessId}" : (!string.IsNullOrWhiteSpace(_snapshot.ErrorMessage) ? _snapshot.ErrorMessage! : "未检测到游戏进程");
    public string VersionLine => _snapshot.IsConnected ? $"瘟疫公司 PC · v{_snapshot.GameVersion}" : "等待游戏启动";
    public string ModeLabel => _snapshot.Mode == GameMode.Xenolith ? "异星晶" : "普通病原体";
    public string UptimeText { get => _uptimeText; private set => SetProperty(ref _uptimeText, value); }
    public string AppVersionText => "v1.0.0";

    public IEnumerable<NumericFieldViewModel> AllFields => General.Fields.Concat(Alien.Fields);

    public void NavigateTo(string key)
    {
        var nav = NavItems.FirstOrDefault(n => string.Equals(n.Key, key, StringComparison.OrdinalIgnoreCase));
        if (nav is not null) SelectedNav = nav;
    }

    public void NavigateToIndex(int index)
    {
        if (index >= 0 && index < NavItems.Count) SelectedNav = NavItems[index];
    }

    /// <summary>启动：先连接后端，再启动 500ms 快照轮询。</summary>
    public async Task StartAsync()
    {
        try
        {
            var result = await _backend.ConnectAsync();
            if (!result.Success)
            {
                Toasts.Show(ToastKind.Error, "连接游戏失败", result.Message);
                _sound.Play(SoundCue.Warn);
            }
            else if (result.Snapshot is not null)
            {
                ApplySnapshot(result.Snapshot);
            }
        }
        catch (Exception ex)
        {
            Toasts.Show(ToastKind.Error, "连接游戏失败", ex.Message);
            _sound.Play(SoundCue.Warn);
        }

        await RefreshAsync();
        _timer.Start();
    }

    private async Task RefreshAsync()
    {
        if (_refreshing || _disposed) return;
        _refreshing = true;
        try
        {
            var snapshot = await _backend.ReadStateAsync();
            if (!_disposed) ApplySnapshot(snapshot);
        }
        catch (Exception ex)
        {
            if (!_disposed) ApplySnapshot(TrainerSnapshot.Disconnected(ex.Message));
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void ApplySnapshot(TrainerSnapshot snapshot)
    {
        var wasConnected = _isConnected;
        var first = !_hasSnapshot;
        _hasSnapshot = true;
        _snapshot = snapshot;

        IsConnected = snapshot.IsConnected;
        OnPropertiesChanged(nameof(ProcessLine), nameof(VersionLine), nameof(ModeLabel));
        UptimeText = snapshot.IsConnected && snapshot.SessionStartedAt != default
            ? UptimeFormatter.Format(DateTimeOffset.Now - snapshot.SessionStartedAt)
            : "--:--:--";

        General.ApplySnapshot(snapshot);
        Alien.ApplySnapshot(snapshot);
        Unlock.ApplySnapshot(snapshot);
        Overview.ApplySnapshot(snapshot);
        Settings.ApplySnapshot(snapshot);

        if (first)
        {
            // 首次快照：同步后端报告的初始锁状态（示例后端默认锁定 5 项；
            // 真实后端可不返回 LockedFields，此时 UI 从全部未锁定开始）。
            var locked = snapshot.LockedFields ?? Array.Empty<TrainerField>();
            foreach (var field in AllFields)
                field.SetLockedFromSnapshot(locked.Contains(field.Field));
        }

        if (!first && wasConnected != snapshot.IsConnected)
        {
            if (snapshot.IsConnected)
            {
                _sound.Play(SoundCue.Success);
                Toasts.Show(ToastKind.Success, "已重新连接游戏", $"{snapshot.ProcessName} · v{snapshot.GameVersion}");
            }
            else
            {
                _sound.Play(SoundCue.Warn);
                Toasts.Show(ToastKind.Warning, "游戏连接已断开", snapshot.ErrorMessage ?? "未检测到瘟疫公司进程，正在等待重新连接。");
            }
        }
    }

    /// <summary>窗口聚焦时由 MainWindow.PreviewKeyDown 调用；匹配 HotkeySettings。</summary>
    public bool HandleHotkey(ModifierKeys modifiers, Key key)
    {
        var h = _settings.Hotkeys;
        if (HotkeyParser.Matches(h.Overview, modifiers, key)) { NavigateTo("overview"); return true; }
        if (HotkeyParser.Matches(h.General, modifiers, key)) { NavigateTo("general"); return true; }
        if (HotkeyParser.Matches(h.Alien, modifiers, key)) { NavigateTo("alien"); return true; }
        if (HotkeyParser.Matches(h.Unlock, modifiers, key)) { NavigateTo("unlock"); return true; }
        if (HotkeyParser.Matches(h.Settings, modifiers, key)) { NavigateTo("settings"); return true; }
        if (HotkeyParser.Matches(h.UnlockAll, modifiers, key)) { _ = Unlock.SetAllAsync(true); return true; }
        if (HotkeyParser.Matches(h.ResetCure, modifiers, key)) { _ = General.Cure.SetToAsync(0); return true; }
        if (HotkeyParser.Matches(h.ReleaseAllLocks, modifiers, key)) { _ = ReleaseAllLocksAsync(); return true; }
        if (modifiers == ModifierKeys.None && key >= Key.NumPad1 && key <= Key.NumPad8)
        {
            _ = LegacyNumpadAsync((int)key - (int)Key.NumPad0);
            return true;
        }
        return false;
    }

    /// <summary>供 MainWindow 注册系统级全局热键：现有 8 个可配置热键 + 原版 Numpad 1–8 八项。</summary>
    public IReadOnlyList<(ModifierKeys Modifiers, Key Key)> GetGlobalHotkeyBindings()
    {
        var list = new List<(ModifierKeys, Key)>();
        var h = _settings.Hotkeys;
        void Add(string g) { var p = HotkeyParser.Parse(g); if (p is not null) list.Add(p.Value); }
        Add(h.Overview); Add(h.General); Add(h.Alien); Add(h.Unlock); Add(h.Settings);
        Add(h.UnlockAll); Add(h.ResetCure); Add(h.ReleaseAllLocks);
        for (var i = 1; i <= 8; i++) list.Add((ModifierKeys.None, (Key)((int)Key.NumPad0 + i)));
        return list;
    }

    /// <summary>原版风灵月影 Numpad 1–8 的等价快捷操作（应用默认值 / 三项解锁之一）。</summary>
    private async Task LegacyNumpadAsync(int n)
    {
        switch (n)
        {
            case 1:
                if (_snapshot.Mode == GameMode.Xenolith) await Alien.Xna.SetToAsync(9999);
                else await General.Dna.SetToAsync(9999);
                break;
            case 2: await General.Infectivity.SetToAsync(100); break;
            case 3: await General.Severity.SetToAsync(100); break;
            case 4: await General.Lethality.SetToAsync(0); break;
            case 5: await General.Cure.SetToAsync(0); break;
            case 6: await LegacyUnlockAsync(UnlockKind.Diseases); break;
            case 7: await LegacyUnlockAsync(UnlockKind.Scenarios); break;
            case 8: await LegacyUnlockAsync(UnlockKind.Genes); break;
        }
    }

    private async Task LegacyUnlockAsync(UnlockKind kind)
    {
        try
        {
            var res = await _backend.ExecuteAsync(new SetUnlockCommand(kind, true));
            if (!res.Success) { _sound.Play(SoundCue.Warn); Toasts.Show(ToastKind.Error, "解锁失败", res.Message); return; }
            if (res.Snapshot != null) ApplySnapshot(res.Snapshot);
            _sound.Play(SoundCue.Success);
            Toasts.Show(ToastKind.Success, "解锁已开启", kind == UnlockKind.Diseases ? "全部病原体" : kind == UnlockKind.Scenarios ? "全部官方场景" : "全部基因 / 任务部队");
        }
        catch (Exception ex) { _sound.Play(SoundCue.Warn); Toasts.Show(ToastKind.Error, "解锁失败", ex.Message); }
    }

    /// <summary>解除所有字段锁定（热键 Ctrl+Shift+X）。</summary>
    public async Task ReleaseAllLocksAsync()
    {
        var locked = AllFields.Where(f => f.IsLocked).ToList();
        if (locked.Count == 0)
        {
            Toasts.Show(ToastKind.Info, "没有可解除的锁定", "当前所有字段都处于跟随游戏状态。");
            return;
        }

        var ok = 0;
        foreach (var field in locked)
            if (await field.SetLockAsync(false, announce: false)) ok++;

        if (ok == locked.Count)
        {
            _sound.Play(SoundCue.Tap);
            Toasts.Show(ToastKind.Success, $"已解除 {ok} 项锁定", "所有字段将重新跟随游戏数值。");
        }
        else
        {
            _sound.Play(SoundCue.Warn);
            Toasts.Show(ToastKind.Warning, $"已解除 {ok} / {locked.Count} 项锁定", "部分字段解除失败，请稍后重试。");
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
        try
        {
            _backend.DisposeAsync().AsTask().Wait(400);
        }
        catch
        {
            // 关闭阶段忽略后端释放异常
        }
    }
}