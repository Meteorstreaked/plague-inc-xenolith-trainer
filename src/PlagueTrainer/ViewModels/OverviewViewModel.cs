using System.ComponentModel;
using System.Windows.Input;
using PlagueTrainer.Models;
using PlagueTrainer.Services;

namespace PlagueTrainer.ViewModels;

/// <summary>总览页：连接状态 / 当前模式 / 大数字统计 / 启用项计数 / 快捷操作。</summary>
public sealed class OverviewViewModel : PageViewModel
{
    private readonly GeneralViewModel _general;
    private readonly AlienViewModel _alien;
    private readonly UnlockViewModel _unlock;
    private readonly NumericFieldViewModel[] _fields;

    private bool _isConnected;
    private string _modeTitle = "异星晶";
    private string _modeEnglish = "XENOLITH · SPECIAL PATHOGEN";
    private string _scenarioName = "异星晶 · 标准模式";
    private string _gameVersionText = "v1.24.0.9";
    private string _processLine = "PlagueIncEvolved.exe · PID 4820";
    private string _matchState = "对局进行中";
    private string _uptimeText = "00:00:00";
    private IReadOnlyList<string> _activeItems = Array.Empty<string>();

    public OverviewViewModel(
        ITrainerBackend backend,
        ISoundService sound,
        ToastCenter toasts,
        GeneralViewModel general,
        AlienViewModel alien,
        UnlockViewModel unlock)
        : base(backend, sound, toasts)
    {
        _general = general;
        _alien = alien;
        _unlock = unlock;
        _fields = general.Fields.Concat(alien.Fields).ToArray();

        foreach (var field in _fields) field.PropertyChanged += OnFieldChanged;
        _unlock.PropertyChanged += OnUnlockChanged;

        QuickAddDnaCommand = new AsyncRelayCommand(_ => _general.Dna.AddAsync(1000));
        QuickResetCureCommand = new AsyncRelayCommand(_ => _general.Cure.SetToAsync(0));
        QuickUnlockAllCommand = new AsyncRelayCommand(_ => _unlock.SetAllAsync(true));
        QuickMaxXenolithCommand = new AsyncRelayCommand(_ => _alien.MaxAllAsync());

        RebuildActiveItems();
    }

    public override string Key => "overview";
    public override string Title => "总览";
    public override string Kicker => "OVERVIEW · 01";
    public override string Subtitle => "对局状态、关键数值与最常用的快捷操作，一眼看清。";
    public override string IndexText => "01 / 05";

    public NumericFieldViewModel Dna => _general.Dna;
    public NumericFieldViewModel Cure => _general.Cure;
    public NumericFieldViewModel Xna => _alien.Xna;
    public NumericFieldViewModel Crystal => _alien.Crystal;

    public ICommand QuickAddDnaCommand { get; }
    public ICommand QuickResetCureCommand { get; }
    public ICommand QuickUnlockAllCommand { get; }
    public ICommand QuickMaxXenolithCommand { get; }

    public bool IsConnected { get => _isConnected; private set { if (SetProperty(ref _isConnected, value)) OnPropertyChanged(nameof(ConnectionLabel)); } }
    public string ConnectionLabel => _isConnected ? "已连接" : "未连接";
    public string ModeTitle { get => _modeTitle; private set => SetProperty(ref _modeTitle, value); }
    public string ModeEnglish { get => _modeEnglish; private set => SetProperty(ref _modeEnglish, value); }
    public string ScenarioName { get => _scenarioName; private set => SetProperty(ref _scenarioName, value); }
    public string GameVersionText { get => _gameVersionText; private set => SetProperty(ref _gameVersionText, value); }
    public string ProcessLine { get => _processLine; private set => SetProperty(ref _processLine, value); }
    public string MatchState { get => _matchState; private set => SetProperty(ref _matchState, value); }
    public string UptimeText { get => _uptimeText; private set => SetProperty(ref _uptimeText, value); }

    public int TotalCount => _fields.Length + _unlock.Items.Count;
    public int EnabledCount => _fields.Count(f => f.IsLocked) + _unlock.UnlockedCount;
    public string EnabledSummary => $"{EnabledCount} / {TotalCount}";
    public double EnabledRatio => TotalCount == 0 ? 0 : EnabledCount * 100.0 / TotalCount;
    public string EnabledCaption => EnabledCount == 0 ? "尚未启用任何修改" : $"{EnabledCount} 项修改正在生效";

    public IReadOnlyList<string> ActiveItems { get => _activeItems; private set { _activeItems = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasActiveItems)); OnPropertyChanged(nameof(HasNoActiveItems)); } }
    public bool HasActiveItems => _activeItems.Count > 0;
    public bool HasNoActiveItems => _activeItems.Count == 0;

    public override void ApplySnapshot(TrainerSnapshot snapshot)
    {
        IsConnected = snapshot.IsConnected;
        ModeTitle = snapshot.Mode == GameMode.Xenolith ? "异星晶" : "普通病原体";
        ModeEnglish = snapshot.Mode == GameMode.Xenolith ? "XENOLITH · SPECIAL PATHOGEN" : "STANDARD PATHOGEN";
        ScenarioName = snapshot.IsConnected ? snapshot.ScenarioName : "等待连接游戏";
        GameVersionText = $"v{snapshot.GameVersion}";
        ProcessLine = snapshot.IsConnected ? $"{snapshot.ProcessName} · PID {snapshot.ProcessId}" : "未检测到游戏进程";
        MatchState = snapshot.IsConnected ? snapshot.MatchState : "等待连接";
        UptimeText = snapshot.IsConnected && snapshot.SessionStartedAt != default
            ? UptimeFormatter.Format(DateTimeOffset.Now - snapshot.SessionStartedAt)
            : "--:--:--";
    }

    private void OnFieldChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(NumericFieldViewModel.IsLocked)) return;
        RaiseCounts();
        RebuildActiveItems();
    }

    private void OnUnlockChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(UnlockViewModel.UnlockedCount)) return;
        RaiseCounts();
        RebuildActiveItems();
    }

    private void RaiseCounts() => OnPropertiesChanged(nameof(EnabledCount), nameof(EnabledSummary), nameof(EnabledRatio), nameof(EnabledCaption));

    private void RebuildActiveItems()
    {
        var items = new List<string>();
        foreach (var field in _fields)
            if (field.IsLocked) items.Add($"{field.ToastName} · 锁定");
        foreach (var item in _unlock.Items)
            if (item.IsUnlocked) items.Add($"{item.Title} · 解锁");
        ActiveItems = items;
    }
}
