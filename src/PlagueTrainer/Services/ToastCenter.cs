using System.Collections.ObjectModel;
using System.Windows.Threading;
using PlagueTrainer.ViewModels;

namespace PlagueTrainer.Services;

public enum ToastKind
{
    Success,
    Info,
    Warning,
    Error,
}

/// <summary>右上角叠层 toast：自动消失、最多保留 4 条，叠层由 ItemsControl 渲染 + Loaded 动效。</summary>
public sealed class ToastCenter
{
    public ObservableCollection<ToastViewModel> Items { get; } = new();

    public ToastViewModel Show(ToastKind kind, string title, string message, int durationMs = 3400)
    {
        var toast = new ToastViewModel { Kind = kind, Title = title, Message = message };
        Items.Add(toast);
        while (Items.Count > 4) Items.RemoveAt(0);

        var timer = new DispatcherTimer(DispatcherPriority.Normal)
        {
            Interval = TimeSpan.FromMilliseconds(durationMs),
        };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            Items.Remove(toast);
        };
        timer.Start();
        return toast;
    }

    public void Clear() => Items.Clear();
}
