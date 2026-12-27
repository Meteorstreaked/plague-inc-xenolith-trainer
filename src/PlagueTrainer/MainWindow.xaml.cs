using System.Windows;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using PlagueTrainer.ViewModels;

namespace PlagueTrainer;

public partial class MainWindow : Window
{
    private MainViewModel? _vm;
    private HwndSource? _hotkeySource;
    private readonly Dictionary<int, (ModifierKeys Modifiers, Key Key)> _hotkeyMap = new();
    private int _nextHotkeyId = 0x5A00;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Closed += (_, _) => _vm?.Dispose();
        Closed += (_, _) => UnregisterGlobalHotkeys();
        SourceInitialized += (_, _) =>
        {
            _hotkeySource = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            _hotkeySource?.AddHook(WndProcHotkey);
            RegisterGlobalHotkeys();
        };
    }

    private void RegisterGlobalHotkeys()
    {
        UnregisterGlobalHotkeys();
        if (_vm == null || _hotkeySource == null) return;
        foreach (var (mods, key) in _vm.GetGlobalHotkeyBindings())
        {
            int vk = KeyInterop.VirtualKeyFromKey(key);
            if (vk == 0) continue;
            int id = _nextHotkeyId++;
            if (RegisterHotKey(_hotkeySource.Handle, id, (uint)mods, (uint)vk)) _hotkeyMap[id] = (mods, key);
        }
    }

    private void UnregisterGlobalHotkeys()
    {
        if (_hotkeySource == null) return;
        foreach (var id in _hotkeyMap.Keys.ToList()) UnregisterHotKey(_hotkeySource.Handle, id);
        _hotkeyMap.Clear();
    }

    private IntPtr WndProcHotkey(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == 0x0312 && _vm != null && _hotkeyMap.TryGetValue(wParam.ToInt32(), out var hk))
        {
            if (_vm.HandleHotkey(hk.Modifiers, hk.Key)) handled = true;
        }
        return IntPtr.Zero;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_vm is not null) _vm.PageChanged -= OnPageChanged;
        _vm = DataContext as MainViewModel;
        if (_vm is not null) _vm.PageChanged += OnPageChanged;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        // 初始页不做转场；PageHost 已按默认透明度 1 显示。
    }

    private void OnPageChanged(object? sender, EventArgs e)
    {
        if (_vm?.Settings.ReduceMotion == true)
        {
            PageHost.BeginAnimation(OpacityProperty, null);
            PageHost.Opacity = 1;
            PageTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            PageTranslate.Y = 0;
            return;
        }

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        PageHost.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(280)) { EasingFunction = ease });
        PageTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(11, 0, TimeSpan.FromMilliseconds(320)) { EasingFunction = ease });
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (_vm is null) return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (_vm.HandleHotkey(Keyboard.Modifiers, key)) e.Handled = true;
    }

    private void TitleArea_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (IsInsideButton(e.OriginalSource as DependencyObject)) return;
        try { DragMove(); } catch { /* 非左键释放时忽略 */ }
    }

    private static bool IsInsideButton(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is ButtonBase) return true;
            source = VisualTreeHelper.GetParent(source);
        }
        return false;
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
