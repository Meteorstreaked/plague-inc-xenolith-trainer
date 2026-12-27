using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PlagueTrainer.Services;

namespace PlagueTrainer.Controls;

/// <summary>
/// 会滚动递增的大数字 TextBlock：Number 变化时用 easeOutCubic 在 ~560ms 内从旧值滚到新值。
/// 「减少动效」开启时直接落到目标值。
/// </summary>
public sealed class AnimatedNumber : TextBlock
{
    public static readonly DependencyProperty NumberProperty = DependencyProperty.Register(
        nameof(Number), typeof(double), typeof(AnimatedNumber),
        new PropertyMetadata(0.0, OnNumberChanged));

    public static readonly DependencyProperty FormatProperty = DependencyProperty.Register(
        nameof(Format), typeof(string), typeof(AnimatedNumber),
        new PropertyMetadata("0", OnFormatChanged));

    private DispatcherTimer? _timer;
    private double _displayed;
    private double _from;
    private double _to;
    private double _elapsed;
    private bool _hasValue;

    public AnimatedNumber()
    {
        Text = "0";
    }

    public double Number
    {
        get => (double)GetValue(NumberProperty);
        set => SetValue(NumberProperty, value);
    }

    public string Format
    {
        get => (string)GetValue(FormatProperty);
        set => SetValue(FormatProperty, value);
    }

    private static void OnNumberChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => ((AnimatedNumber)d).AnimateTo((double)e.NewValue);

    private static void OnFormatChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => ((AnimatedNumber)d).UpdateText(((AnimatedNumber)d)._displayed);

    private void AnimateTo(double target)
    {
        if (double.IsNaN(target) || double.IsInfinity(target)) target = 0;
        _timer?.Stop();

        if (Motion.ReduceMotion || !_hasValue)
        {
            _hasValue = true;
            _from = _to = _displayed = target;
            UpdateText(target);
            return;
        }

        if (Math.Abs(target - _to) < 0.0001) return;
        _from = _displayed;
        _to = target;
        _elapsed = 0;
        _timer ??= new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
        _timer.Tick -= OnTick;
        _timer.Tick += OnTick;
        _timer.Start();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        _elapsed += 16;
        var progress = Math.Clamp(_elapsed / 560.0, 0, 1);
        var eased = 1 - Math.Pow(1 - progress, 3);
        _displayed = _from + (_to - _from) * eased;
        UpdateText(_displayed);
        if (progress >= 1)
        {
            _timer?.Stop();
            _displayed = _to;
            UpdateText(_to);
        }
    }

    private void UpdateText(double value)
    {
        try
        {
            Text = value.ToString(string.IsNullOrEmpty(Format) ? "0" : Format, CultureInfo.InvariantCulture);
        }
        catch (FormatException)
        {
            Text = value.ToString("0", CultureInfo.InvariantCulture);
        }
    }
}
