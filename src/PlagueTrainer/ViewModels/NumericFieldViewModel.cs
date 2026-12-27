using System.Globalization;
using System.Windows.Input;
using PlagueTrainer.Models;
using PlagueTrainer.Services;

namespace PlagueTrainer.ViewModels;

/// <summary>
/// 一个可写数值字段的完整交互单元：数值回显（带滚动动画）、输入框、应用按钮、
/// 可拖动滑块、锁定开关、快捷数值按钮与对应 toast / 提示音。
/// </summary>
public sealed class NumericFieldViewModel : ObservableObject
{
    private readonly ITrainerBackend _backend;
    private readonly ISoundService _sound;
    private readonly ToastCenter _toasts;
    private readonly Func<double, string> _displayFormat;

    private double _value;
    private string _inputText = "0";
    private bool _isLocked;
    private bool _isDirty;
    private bool _settingInput;
    private bool _applying;
    private bool _suppressSnapshot;
    private int _editVersion;
    private CancellationTokenSource? _sliderCts;

    public NumericFieldViewModel(
        ITrainerBackend backend,
        ISoundService sound,
        ToastCenter toasts,
        TrainerField field,
        string title,
        string english,
        string hint,
        string unit,
        bool hasSlider,
        Func<double, string> displayFormat,
        string? toastName = null)
    {
        _backend = backend;
        _sound = sound;
        _toasts = toasts;
        _displayFormat = displayFormat;
        Field = field;
        Title = title;
        English = english;
        Hint = hint;
        Unit = unit;
        HasSlider = hasSlider;
        ToastName = toastName ?? title;

        ApplyCommand = new AsyncRelayCommand(_ => ApplyInputAsync());
        ToggleLockCommand = new AsyncRelayCommand(_ => SetLockAsync(!IsLocked));
        SetToCommand = new AsyncRelayCommand(p => SetToAsync(ToDouble(p)));
        AddCommand = new AsyncRelayCommand(p => AddAsync(ToDouble(p)));
    }

    public TrainerField Field { get; }
    public string Title { get; }
    public string English { get; }
    public string Hint { get; }
    public string Unit { get; }
    public bool HasSlider { get; }
    public string ToastName { get; }

    public double Min => TrainerFieldMeta.Range(Field).Min;
    public double Max => TrainerFieldMeta.Range(Field).Max;
    public bool IsInteger => TrainerFieldMeta.IsInteger(Field);
    public double TickFrequency => 1;

    public double Value => _value;
    public string DisplayValue => _displayFormat(_value);

    /// <summary>滑块专用双向入口；拖动时先本地回显，再 240ms 防抖写入后端。</summary>
    public double SliderValue
    {
        get => _value;
        set
        {
            var v = TrainerFieldMeta.Clamp(Field, value);
            if (Math.Abs(v - _value) < 0.0001) return;
            _editVersion++;
            SetValue(v);
            _isDirty = false;
            SetInputText(FormatInput(v));
            _suppressSnapshot = true;
            ScheduleSliderApply();
        }
    }

    public string InputText
    {
        get => _inputText;
        set
        {
            value ??= "";
            if (_inputText == value) return;
            _inputText = value;
            OnPropertyChanged();
            if (!_settingInput) _isDirty = true;
        }
    }

    public bool IsLocked => _isLocked;
    public string LockStateText => _isLocked ? "已锁定" : "未锁定";
    public string LockDetailText => _isLocked ? $"后端保持 {DisplayValue}" : "跟随游戏数值";
    public string LockActionText => _isLocked ? "解除锁定" : "锁定";

    public ICommand ApplyCommand { get; }
    public ICommand ToggleLockCommand { get; }
    public ICommand SetToCommand { get; }
    public ICommand AddCommand { get; }

    /// <summary>仅用于首次快照：把后端报告的初始锁状态同步到 UI（不触发后端命令 / toast）。</summary>
    public void SetLockedFromSnapshot(bool locked)
    {
        if (_isLocked == locked) return;
        _isLocked = locked;
        OnPropertiesChanged(nameof(IsLocked), nameof(LockStateText), nameof(LockDetailText), nameof(LockActionText));
    }

    /// <summary>主循环每 500ms 调用；除正在写入/拖动时外均接受后端快照。</summary>
    public void ApplySnapshot(TrainerSnapshot snapshot, bool force = false)
    {
        if (!force && (_applying || _suppressSnapshot)) return;
        var v = TrainerFieldMeta.Clamp(Field, TrainerFieldMeta.Read(snapshot, Field));
        SetValue(v);
        if (!_isDirty) SetInputText(FormatInput(v));
        OnPropertyChanged(nameof(LockDetailText));
    }

    /// <summary>应用输入框里的数字。无效输入 → 警告 toast + 提示音，不写入。</summary>
    private async Task ApplyInputAsync()
    {
        var raw = (_inputText ?? "").Trim();
        raw = raw.Replace(",", "").Replace("，", "").Replace("%", "").Replace("阶段", "").Replace("第", "").Replace(" ", "");
        var ok = double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
                 || double.TryParse(raw, NumberStyles.Float, CultureInfo.CurrentCulture, out parsed);
        if (!ok || double.IsNaN(parsed) || double.IsInfinity(parsed))
        {
            _toasts.Show(ToastKind.Error, "输入无效", $"{ToastName} 需要一个数字，例如 {FormatInput(_value)}。");
            _sound.Play(SoundCue.Warn);
            return;
        }

        _editVersion++;
        _sliderCts?.Cancel();
        await WriteAsync(parsed, announce: true, sound: true);
    }

    /// <summary>把字段直接设为某个值（快捷按钮 / 拉满 / 清零 / 热键使用）。</summary>
    public async Task SetToAsync(double target, bool announce = true, bool playSound = true)
    {
        _editVersion++;
        _sliderCts?.Cancel();
        await WriteAsync(target, announce, playSound);
    }

    /// <summary>在当前值上增减（快捷 +1,000 / +10,000 使用）。</summary>
    public async Task AddAsync(double delta, bool announce = true, bool playSound = true)
    {
        _editVersion++;
        _sliderCts?.Cancel();
        await WriteAsync(_value + delta, announce, playSound, $"已增加 · {ToastName}");
    }

    /// <summary>切换锁定。返回是否成功写入后端。</summary>
    public async Task<bool> SetLockAsync(bool locked, bool announce = true)
    {
        if (_isLocked == locked) return true;
        if (locked) _sliderCts?.Cancel();

        try
        {
            var result = await _backend.ExecuteAsync(new SetLockCommand(Field, locked, _value));
            if (!result.Success)
            {
                _toasts.Show(ToastKind.Error, $"锁定失败 · {ToastName}", result.Message);
                _sound.Play(SoundCue.Warn);
                OnPropertyChanged(nameof(IsLocked)); // 让 ToggleSwitch 回弹
                return false;
            }

            _isLocked = locked;
            OnPropertiesChanged(nameof(IsLocked), nameof(LockStateText), nameof(LockDetailText), nameof(LockActionText));
            if (result.Snapshot is not null) ApplySnapshot(result.Snapshot, force: true);

            if (announce)
            {
                if (locked)
                {
                    _toasts.Show(ToastKind.Success, $"已锁定 · {ToastName}", $"后端将持续保持 {ToastName} = {DisplayValue}");
                    _sound.Play(SoundCue.Success);
                }
                else
                {
                    _toasts.Show(ToastKind.Info, $"已解除锁定 · {ToastName}", $"{ToastName} 将重新跟随游戏数值");
                    _sound.Play(SoundCue.Tap);
                }
            }
            return true;
        }
        catch (Exception ex)
        {
            _toasts.Show(ToastKind.Error, $"锁定失败 · {ToastName}", ex.Message);
            _sound.Play(SoundCue.Warn);
            OnPropertyChanged(nameof(IsLocked));
            return false;
        }
    }

    private async void ScheduleSliderApply()
    {
        _sliderCts?.Cancel();
        _sliderCts?.Dispose();
        var cts = new CancellationTokenSource();
        _sliderCts = cts;
        try
        {
            await Task.Delay(240, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (cts.IsCancellationRequested) return;
        await WriteAsync(_value, announce: false, sound: false);
    }

    private async Task<bool> WriteAsync(double target, bool announce, bool sound, string? announceTitle = null)
    {
        if (_applying) return false;
        _applying = true;
        _suppressSnapshot = true;
        var version = _editVersion;
        try
        {
            var clamped = TrainerFieldMeta.Clamp(Field, target);
            SetValue(clamped);
            _isDirty = false;
            SetInputText(FormatInput(clamped));

            var result = await _backend.ExecuteAsync(new SetValueCommand(Field, clamped));
            if (!result.Success)
            {
                _toasts.Show(ToastKind.Error, $"写入失败 · {ToastName}", result.Message);
                _sound.Play(SoundCue.Warn);
                return false;
            }

            // 若等待期间用户又拖动了滑块/输入新值，则不拿旧快照覆盖新值
            if (result.Snapshot is not null && _editVersion == version)
                ApplySnapshot(result.Snapshot, force: true);

            if (announce)
            {
                _toasts.Show(ToastKind.Success, announceTitle ?? $"已应用 · {ToastName}", $"{ToastName} → {DisplayValue}");
                if (sound) _sound.Play(SoundCue.Success);
            }
            return true;
        }
        catch (Exception ex)
        {
            _toasts.Show(ToastKind.Error, $"写入失败 · {ToastName}", ex.Message);
            _sound.Play(SoundCue.Warn);
            return false;
        }
        finally
        {
            _applying = false;
            _suppressSnapshot = false;
        }
    }

    private bool SetValue(double v)
    {
        var changed = Math.Abs(v - _value) > 0.0001;
        if (!changed) return false;
        _value = v;
        OnPropertiesChanged(nameof(Value), nameof(DisplayValue), nameof(SliderValue), nameof(LockDetailText));
        return true;
    }

    private void SetInputText(string text)
    {
        if (_inputText == text) return;
        _settingInput = true;
        try
        {
            InputText = text;
        }
        finally
        {
            _settingInput = false;
        }
    }

    private string FormatInput(double v) => IsInteger
        ? v.ToString("0", CultureInfo.InvariantCulture)
        : v.ToString("0.#", CultureInfo.InvariantCulture);

    private static double ToDouble(object? parameter) => parameter switch
    {
        double d => d,
        float f => f,
        int i => i,
        string s => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0,
        _ => 0,
    };
}