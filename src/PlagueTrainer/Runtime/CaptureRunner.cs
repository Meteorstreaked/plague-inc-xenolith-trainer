using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using PlagueTrainer.ViewModels;

namespace PlagueTrainer.Runtime;

/// <summary>
/// 截图模式（--capture &lt;dir&gt;）：把真实 WPF 窗口渲染成 2× DPI 的 PNG。
/// 用 RenderTargetBitmap 直接渲染 Window.Content，不依赖屏幕截图，也不使用任何 cua / 键鼠输入。
/// </summary>
public static class CaptureRunner
{
    private const double Scale = 2.0;
    private static readonly List<string> Report = new();

    public static async Task RunAsync(MainWindow window, MainViewModel vm, string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        Report.Clear();
        Report.Add($"capture at {DateTime.Now:yyyy-MM-dd HH:mm:ss}; window client {window.ActualWidth:0}x{window.ActualHeight:0} DIP; scale {Scale:0.#}x");

        await SettleAsync(900);

        vm.NavigateTo("overview");
        await SettleAsync(900);
        LayoutProbe(window, "overview");
        Save(window, Path.Combine(outputDirectory, "01-overview.png"), "overview · 总览（初始状态 7/13 项生效）");

        vm.NavigateTo("general");
        await SettleAsync(950);
        LayoutProbe(window, "general");
        Save(window, Path.Combine(outputDirectory, "02-general.png"), "general · 常规修改");

        vm.NavigateTo("alien");
        await SettleAsync(950);
        LayoutProbe(window, "alien");
        Save(window, Path.Combine(outputDirectory, "03-alien.png"), "alien · 异星体");

        vm.NavigateTo("unlock");
        await SettleAsync(950);
        Save(window, Path.Combine(outputDirectory, "04-unlock.png"), "unlock · 解锁（2/3 已解锁）");

        // 实际执行「一键解锁全部」，捕获状态变化 + 右上角 toast 叠层
        await vm.Unlock.SetAllAsync(true);
        await SettleAsync(650);
        Save(window, Path.Combine(outputDirectory, "05-unlock-all-toast.png"), "unlock · 一键解锁全部后（3/3 + toast）");

        vm.Toasts.Clear();
        vm.NavigateTo("settings");
        await SettleAsync(950);
        LayoutProbe(window, "settings");
        Save(window, Path.Combine(outputDirectory, "06-settings.png"), "settings · 设置");

        Report.Add("state after capture: unlocked=" + vm.Unlock.UnlockedCount + "/3, enabled=" + vm.Overview.EnabledCount + "/" + vm.Overview.TotalCount);
        File.WriteAllLines(Path.Combine(outputDirectory, "capture-report.txt"), Report);
    }

    private static void LayoutProbe(MainWindow window, string label)
    {
        var root = (FrameworkElement)window.Content;
        var frame = window.FindName("WindowFrame") as FrameworkElement;
        var pageHost = window.FindName("PageHost") as FrameworkElement;
        Report.Add($"[layout {label}] window={window.ActualWidth:0.#}x{window.ActualHeight:0.#} root={root.ActualWidth:0.#}x{root.ActualHeight:0.#} rootDesired={root.DesiredSize.Width:0.#}x{root.DesiredSize.Height:0.#} frame={frame?.ActualWidth:0.#}x{frame?.ActualHeight:0.#} frameDesired={frame?.DesiredSize.Width:0.#} pageHost={pageHost?.ActualWidth:0.#}x{pageHost?.ActualHeight:0.#} pageHostDesired={pageHost?.DesiredSize.Width:0.#}x{pageHost?.DesiredSize.Height:0.#}");
        Report.Add($"  geom: rootMargin={root.Margin} rootRender={root.RenderSize.Width:0.#}x{root.RenderSize.Height:0.#} frameMargin={frame?.Margin} frameRender={(frame is null ? "" : frame.RenderSize.Width.ToString("0.#") + "x" + frame.RenderSize.Height.ToString("0.#"))}");
        if (frame is not null)
        {
            var o = frame.TransformToAncestor(window).Transform(new Point(0, 0));
            var ro = root.TransformToAncestor(window).Transform(new Point(0, 0));
            Report.Add($"  origin: root=({ro.X:0.#},{ro.Y:0.#}) frame=({o.X:0.#},{o.Y:0.#}) windowClient={window.ActualWidth:0.#}x{window.ActualHeight:0.#}");
        }
        if (pageHost is not null)
        {
            var view = FindView(pageHost);
            if (view is not null)
            {
                Report.Add($"        view={view.GetType().Name} actual={view.ActualWidth:0.#}x{view.ActualHeight:0.#} desired={view.DesiredSize.Width:0.#}x{view.DesiredSize.Height:0.#}");
                if (view.Content is Panel p)
                    foreach (FrameworkElement child in p.Children)
                        Report.Add($"          child {child.GetType().Name} actual={child.ActualWidth:0.#}x{child.ActualHeight:0.#} desired={child.DesiredSize.Width:0.#}x{child.DesiredSize.Height:0.#}");
            }
        }
    }

    private static UserControl? FindView(DependencyObject root)
    {
        if (root is UserControl uc) return uc;
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var found = FindView(VisualTreeHelper.GetChild(root, i));
            if (found is not null) return found;
        }
        return null;
    }

    private static async Task SettleAsync(int milliseconds)
    {
        await Task.Delay(milliseconds);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        await Dispatcher.Yield(DispatcherPriority.Render);
    }

    private static void Save(MainWindow window, string filePath, string note)
    {
        // 直接渲染 Window 的整个客户区（1280×820）：root 的 Margin=20 阴影留白也包含在内，
        // 这样 RenderTargetBitmap 的 0,0 与窗口客户区对齐，不会被裁掉右侧/底部。
        window.UpdateLayout();

        var width = window.ActualWidth;
        var height = window.ActualHeight;
        if (width <= 0 || height <= 0) throw new InvalidOperationException($"invalid render size {width}x{height}");

        var pixelWidth = (int)Math.Round(width * Scale);
        var pixelHeight = (int)Math.Round(height * Scale);
        var dpi = 96.0 * Scale;
        var bitmap = new RenderTargetBitmap(pixelWidth, pixelHeight, dpi, dpi, PixelFormats.Pbgra32);
        bitmap.Render(window);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using (var stream = File.Create(filePath))
            encoder.Save(stream);

        Report.Add(string.Format(CultureInfo.InvariantCulture, "{0} · {1}x{2}px · {3} bytes · {4}",
            Path.GetFileName(filePath), pixelWidth, pixelHeight, new FileInfo(filePath).Length, note));
    }
}