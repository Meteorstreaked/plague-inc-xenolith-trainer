using System.Collections.ObjectModel;
using System.Windows.Input;
using PlagueTrainer.Models;
using PlagueTrainer.Services;

namespace PlagueTrainer.ViewModels;

/// <summary>设置页：提示音 / 音量 / 试听、窗口与动效、热键一览（来自 HotkeySettings）、关于。</summary>
public sealed class SettingsViewModel : PageViewModel
{
    private readonly AppSettings _settings;
    private readonly bool _persist;
    private bool _soundEnabled;
    private double _soundVolume;
    private bool _reduceMotion;
    private bool _topMost;
    private string _gameVersionText = "1.24.0.9";

    public SettingsViewModel(ITrainerBackend backend, ISoundService sound, ToastCenter toasts, AppSettings settings, bool persist)
        : base(backend, sound, toasts)
    {
        _settings = settings;
        _persist = persist;
        _soundEnabled = settings.SoundEnabled;
        _soundVolume = settings.SoundVolume;
        _reduceMotion = settings.ReduceMotion;
        _topMost = settings.TopMost;

        Sound.Enabled = _soundEnabled;
        Sound.Volume = _soundVolume / 100.0;

        NavHotkeys = BuildNavHotkeys(settings.Hotkeys);
        ActionHotkeys = BuildActionHotkeys(settings.Hotkeys);
        PlayPreviewCommand = new RelayCommand(PlayPreview);
        ResetDefaultsCommand = new RelayCommand(_ => ResetDefaults());
    }

    public override string Key => "settings";
    public override string Title => "设置";
    public override string Kicker => "SETTINGS · 05";
    public override string Subtitle => "提示音、窗口与热键偏好，改动会自动保存在本机。";
    public override string IndexText => "05 / 05";

    public bool SoundEnabled
    {
        get => _soundEnabled;
        set
        {
            if (!SetProperty(ref _soundEnabled, value)) return;
            _settings.SoundEnabled = value;
            Sound.Enabled = value;
            OnPropertiesChanged(nameof(SoundStateText));
            Save();
            if (value)
            {
                Sound.Play(SoundCue.Chime);
                Toasts.Show(ToastKind.Info, "提示音已开启", "操作成功时会播放柔和提示音。");
            }
            else
            {
                Toasts.Show(ToastKind.Info, "提示音已关闭", "所有操作提示将保持静音。");
            }
        }
    }

    public double SoundVolume
    {
        get => _soundVolume;
        set
        {
            var v = Math.Clamp(Math.Round(value), 0, 100);
            if (!SetProperty(ref _soundVolume, v)) return;
            _settings.SoundVolume = (int)v;
            Sound.Volume = v / 100.0;
            OnPropertyChanged(nameof(VolumeText));
            Save();
        }
    }

    public string VolumeText => $"{_soundVolume:0}%";
    public string SoundStateText => _soundEnabled ? "提示音已开启" : "提示音已关闭";

    public bool ReduceMotion
    {
        get => _reduceMotion;
        set
        {
            if (!SetProperty(ref _reduceMotion, value)) return;
            _settings.ReduceMotion = value;
            Motion.ReduceMotion = value;
            OnPropertyChanged(nameof(MotionStateText));
            Save();
        }
    }

    public string MotionStateText => _reduceMotion ? "已减少动效" : "完整微交互动效";

    public bool TopMost
    {
        get => _topMost;
        set
        {
            if (!SetProperty(ref _topMost, value)) return;
            _settings.TopMost = value;
            Save();
        }
    }

    public string GameVersionText { get => _gameVersionText; private set => SetProperty(ref _gameVersionText, value); }
    public string AppVersionText => "1.0.0";
    public string BackendName => Backend.DisplayName;
    public string SettingsPathText => "%LOCALAPPDATA%\\PlagueTrainer\\settings.json";

    public ObservableCollection<HotkeyItemViewModel> NavHotkeys { get; private set; }
    public ObservableCollection<HotkeyItemViewModel> ActionHotkeys { get; private set; }

    public ICommand PlayPreviewCommand { get; }
    public ICommand ResetDefaultsCommand { get; }

    public override void ApplySnapshot(TrainerSnapshot snapshot)
    {
        if (snapshot.IsConnected && !string.IsNullOrWhiteSpace(snapshot.GameVersion))
            GameVersionText = snapshot.GameVersion;
    }

    private void PlayPreview(object? parameter)
    {
        if (!_soundEnabled)
        {
            Toasts.Show(ToastKind.Info, "提示音已关闭", "打开提示音开关后再试听。");
            return;
        }
        if (parameter is string name && Enum.TryParse<SoundCue>(name, ignoreCase: true, out var cue))
            Sound.Play(cue);
    }

    private void ResetDefaults()
    {
        var defaults = new AppSettings();
        SoundVolume = defaults.SoundVolume;
        SoundEnabled = defaults.SoundEnabled;
        ReduceMotion = defaults.ReduceMotion;
        TopMost = defaults.TopMost;

        _settings.Hotkeys = new HotkeySettings();
        NavHotkeys = BuildNavHotkeys(_settings.Hotkeys);
        ActionHotkeys = BuildActionHotkeys(_settings.Hotkeys);
        OnPropertiesChanged(nameof(NavHotkeys), nameof(ActionHotkeys));
        Save();
        Toasts.Show(ToastKind.Info, "已恢复默认设置", "提示音、动效、置顶与热键均已还原。");
    }

    private void Save()
    {
        if (_persist) SettingsStore.Save(_settings);
    }

    private static ObservableCollection<HotkeyItemViewModel> BuildNavHotkeys(HotkeySettings h) => new()
    {
        Make("总览", "切换到总览页", h.Overview),
        Make("常规修改", "切换到常规修改页", h.General),
        Make("异星体", "切换到异星体页", h.Alien),
        Make("解锁", "切换到解锁页", h.Unlock),
        Make("设置", "切换到设置页", h.Settings),
    };

    private static ObservableCollection<HotkeyItemViewModel> BuildActionHotkeys(HotkeySettings h) => new()
    {
        Make("一键解锁全部", "同时开启三项 Steam 解锁", h.UnlockAll),
        Make("解药清零", "把解药进度直接写为 0%", h.ResetCure),
        Make("解除全部锁定", "释放所有正在保持的字段", h.ReleaseAllLocks),
    };

    private static HotkeyItemViewModel Make(string label, string hint, string gesture) => new()
    {
        Label = label,
        Hint = hint,
        Gesture = gesture,
        Keys = HotkeyParser.KeyCaps(gesture),
    };
}
