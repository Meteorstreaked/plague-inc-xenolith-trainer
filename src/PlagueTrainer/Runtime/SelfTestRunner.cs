using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using PlagueTrainer.Models;
using PlagueTrainer.Services;
using PlagueTrainer.ViewModels;

namespace PlagueTrainer.Runtime;

/// <summary>
/// --selftest：在真实窗口中通过 AutomationPeer 触发按钮 / 开关，再断言 ViewModel 与后端状态；
/// 同时覆盖滑块防抖、输入校验、热键、toast、提示音载入、设置与后端锁定语义。
/// </summary>
public static class SelfTestRunner
{
    private static readonly List<string> Lines = new();
    private static int _pass;
    private static int _fail;

    public static async Task<bool> RunAsync(MainWindow window, MainViewModel vm, string? reportPath)
    {
        Lines.Clear();
        _pass = 0; _fail = 0;
        Lines.Add($"selftest at {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        try
        {
            await Settle(900);

            // ---------- 1. 启动 / 示例快照 ----------
            Check("startup: connected", vm.IsConnected);
            Check("startup: page = overview", ReferenceEquals(vm.CurrentPage, vm.Overview));
            Check("startup: DNA = 12450", Math.Abs(vm.General.Dna.Value - 12450) < 0.01);
            Check("startup: enabled 7 / 13", vm.Overview.EnabledCount == 7 && vm.Overview.TotalCount == 13,
                $"enabled={vm.Overview.EnabledCount}, total={vm.Overview.TotalCount}");
            Check("startup: unlocks 2 / 3", vm.Unlock.UnlockedCount == 2);
            Check("startup: cure locked @ 32", vm.General.Cure.IsLocked && Math.Abs(vm.General.Cure.Value - 32) < 0.01);
            Check("startup: active items = 7", vm.Overview.ActiveItems.Count == 7, $"active={vm.Overview.ActiveItems.Count}");

            // ---------- 2. 用真实导航按钮（AutomationPeer.Invoke）切到异星体 ----------
            var navAlien = Find<Button>(window, "异星体");
            Check("nav: find button 异星体", navAlien is not null);
            if (navAlien is not null)
            {
                Invoke(navAlien);
                await Settle(650);
            }
            Check("nav: button click → alien page", ReferenceEquals(vm.CurrentPage, vm.Alien));

            vm.NavigateTo("general");
            await Settle(750);
            Check("nav: NavigateTo(general)", ReferenceEquals(vm.CurrentPage, vm.General));

            // ---------- 3. 开关（ToggleSwitch）通过 AutomationPeer 切换 ----------
            var infToggle = Find<CheckBox>(window, "传染性锁定开关");
            Check("toggle: find 传染性锁定开关", infToggle is not null);
            if (infToggle is not null)
            {
                Toggle(infToggle);
                await Settle(650);
                Check("toggle: infectivity lock off", !vm.General.Infectivity.IsLocked);
                Check("toggle: enabled count → 6", vm.Overview.EnabledCount == 6, $"enabled={vm.Overview.EnabledCount}");
                Toggle(infToggle);
                await Settle(650);
                Check("toggle: infectivity lock back on", vm.General.Infectivity.IsLocked);
                Check("toggle: enabled count → 7", vm.Overview.EnabledCount == 7, $"enabled={vm.Overview.EnabledCount}");
            }

            // ---------- 4. 输入框 + 应用按钮 ----------
            var dnaBox = Find<TextBox>(window, "DNA 数值输入");
            var applyDna = Find<Button>(window, "应用 DNA 数值");
            Check("input: find DNA textbox + apply button", dnaBox is not null && applyDna is not null);
            if (dnaBox is not null && applyDna is not null)
            {
                dnaBox.SetCurrentValue(TextBox.TextProperty, "13000");
                await Settle(200);
                Check("input: textbox → VM InputText = 13000", vm.General.Dna.InputText == "13000", $"got {vm.General.Dna.InputText}");
                Invoke(applyDna);
                await Settle(750);
                Check("input: apply button → DNA = 13000", Math.Abs(vm.General.Dna.Value - 13000) < 0.01, $"value={vm.General.Dna.Value}");
                Check("input: overview DNA tile follows", Math.Abs(vm.Overview.Dna.Value - 13000) < 0.01);
            }

            // ---------- 5. 滑块：拖动 → 240ms 防抖 → 后端；已锁定字段同时更新锁定目标 ----------
            var sevSlider = Find<Slider>(window, "严重性滑块");
            Check("slider: find 严重性滑块", sevSlider is not null);
            if (sevSlider is not null)
            {
                sevSlider.SetCurrentValue(RangeBase.ValueProperty, 77.0);
                await Settle(300);
                Check("slider: VM immediately reflects 77", Math.Abs(vm.General.Severity.Value - 77) < 0.01, $"value={vm.General.Severity.Value}");
                await Settle(800);
                Check("slider: backend commit keeps 77 while locked", Math.Abs(vm.General.Severity.Value - 77) < 0.01 && vm.General.Severity.IsLocked, $"value={vm.General.Severity.Value}");
            }

            // ---------- 6. 解锁页开关（AutomationPeer + 绑定） ----------
            vm.NavigateTo("unlock");
            await Settle(750);
            var sceneSwitch = Find<CheckBox>(window, "全部官方场景");
            Check("unlock: find 全部官方场景 switch", sceneSwitch is not null);
            if (sceneSwitch is not null)
            {
                Toggle(sceneSwitch);
                await Settle(700);
                Check("unlock: switch → 3 / 3", vm.Unlock.UnlockedCount == 3, $"unlocked={vm.Unlock.UnlockedCount}");
                Check("unlock: toast stack has item", vm.ToastItems.Count > 0);
                Check("unlock: overview enabled count → 8", vm.Overview.EnabledCount == 8, $"enabled={vm.Overview.EnabledCount}");
            }

            // ---------- 7. 热键：导航 + 还原 + 一键解锁 ----------
            Check("hotkey: Ctrl+3 → alien", vm.HandleHotkey(ModifierKeys.Control, Key.D3) && ReferenceEquals(vm.CurrentPage, vm.Alien));
            await Settle(400);
            Check("hotkey: Ctrl+5 → settings", vm.HandleHotkey(ModifierKeys.Control, Key.D5) && ReferenceEquals(vm.CurrentPage, vm.Settings));
            await Settle(400);
            Check("hotkey: Ctrl+4 → unlock", vm.HandleHotkey(ModifierKeys.Control, Key.D4) && ReferenceEquals(vm.CurrentPage, vm.Unlock));
            await Settle(400);
            Check("hotkey: Ctrl+1 → overview", vm.HandleHotkey(ModifierKeys.Control, Key.D1) && ReferenceEquals(vm.CurrentPage, vm.Overview));
            await Settle(400);

            vm.Unlock.RestoreAllCommand.Execute(null);
            await Settle(900);
            Check("unlock: restore defaults → 0 / 3", vm.Unlock.UnlockedCount == 0, $"unlocked={vm.Unlock.UnlockedCount}");
            Check("hotkey: Ctrl+Shift+U accepted", vm.HandleHotkey(ModifierKeys.Control | ModifierKeys.Shift, Key.U));
            await Settle(950);
            Check("hotkey: Ctrl+Shift+U → all unlocked", vm.Unlock.UnlockedCount == 3, $"unlocked={vm.Unlock.UnlockedCount}");

            Check("hotkey: Ctrl+Shift+R accepted", vm.HandleHotkey(ModifierKeys.Control | ModifierKeys.Shift, Key.R));
            await Settle(750);
            Check("hotkey: Ctrl+Shift+R → cure = 0", Math.Abs(vm.General.Cure.Value) < 0.01, $"cure={vm.General.Cure.Value}");

            Check("hotkey: Ctrl+Shift+X accepted", vm.HandleHotkey(ModifierKeys.Control | ModifierKeys.Shift, Key.X));
            await Settle(1300);
            Check("hotkey: release all locks", vm.AllFields.All(f => !f.IsLocked), $"still locked={vm.AllFields.Count(f => f.IsLocked)}");
            Check("after release: enabled = 3 (unlock items only)", vm.Overview.EnabledCount == 3, $"enabled={vm.Overview.EnabledCount}");

            // ---------- 8. 无效输入：不写入 + 错误 toast ----------
            vm.NavigateTo("general");
            await Settle(650);
            var dnaBefore = vm.General.Dna.Value;
            vm.General.Dna.InputText = "abc";
            vm.General.Dna.ApplyCommand.Execute(null);
            await Settle(300);
            Check("invalid input: value unchanged", Math.Abs(vm.General.Dna.Value - dnaBefore) < 0.01);
            Check("invalid input: error toast shown", vm.ToastItems.Any(t => t.Title == "输入无效"));

            // ---------- 9. 设置：提示音 / 置顶 / 减少动效 / 恢复默认 ----------
            var sound = new SoundService();
            Check("sound: 4 embedded wav clips loaded", sound.LoadedClipCount == 4, $"clips={sound.LoadedClipCount}");
            sound.Volume = 0.5; sound.Play(SoundCue.Tap); sound.Play(SoundCue.Success);
            Check("sound: Play does not throw", true);

            vm.Settings.SoundEnabled = false;
            Check("settings: sound off", !vm.Settings.SoundEnabled);
            vm.Settings.SoundEnabled = true;
            Check("settings: sound on", vm.Settings.SoundEnabled);
            vm.Settings.SoundVolume = 55;
            Check("settings: volume 55", Math.Abs(vm.Settings.SoundVolume - 55) < 0.01 && vm.Settings.VolumeText == "55%");
            vm.Settings.TopMost = true;
            await Settle(200);
            Check("settings: TopMost → window", window.Topmost);
            vm.Settings.TopMost = false;
            vm.Settings.ReduceMotion = true;
            Check("settings: ReduceMotion → Motion flag", Motion.ReduceMotion);
            vm.Settings.ReduceMotion = false;
            Check("settings: hotkey lists 5 + 3", vm.Settings.NavHotkeys.Count == 5 && vm.Settings.ActionHotkeys.Count == 3);
            vm.Settings.ResetDefaultsCommand.Execute(null);
            await Settle(400);
            Check("settings: reset defaults", Math.Abs(vm.Settings.SoundVolume - 70) < 0.01 && !vm.Settings.TopMost && !vm.Settings.ReduceMotion);

            // ---------- 10. 后端锁定语义（独立 SampleTrainerBackend，带漂移） ----------
            var backend = new SampleTrainerBackend(simulateDrift: true);
            await backend.ConnectAsync();
            var s0 = await backend.ReadStateAsync();
            Check("backend: locked cure stays 32", Math.Abs(s0.CureProgress - 32) < 0.01, $"cure={s0.CureProgress}");
            await backend.ExecuteAsync(new SetLockCommand(TrainerField.CureProgress, false, 32));
            var s1 = await backend.ReadStateAsync();
            var s2 = await backend.ReadStateAsync();
            Check("backend: unlocked cure drifts upward", s2.CureProgress > s1.CureProgress, $"{s1.CureProgress:0.0} → {s2.CureProgress:0.0}");
            await backend.ExecuteAsync(new SetLockCommand(TrainerField.CureProgress, true, 10));
            var s3 = await backend.ReadStateAsync();
            Check("backend: re-lock pulls cure back to 10", Math.Abs(s3.CureProgress - 10) < 0.01, $"cure={s3.CureProgress}");
            var unlockResult = await backend.ExecuteAsync(new SetUnlockCommand(UnlockKind.Scenarios, true));
            Check("backend: unlock command reflected in snapshot", unlockResult.Success && unlockResult.Snapshot?.AllScenariosUnlocked == true);
            await backend.DisposeAsync();

            // ---------- 11. 渲染健康检查：真实 WPF 可视树可被 RenderTargetBitmap 渲染 ----------
            window.UpdateLayout();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var root = (FrameworkElement)window.Content;
            var rtb = new RenderTargetBitmap(Math.Max(1, (int)Math.Round(root.ActualWidth)), Math.Max(1, (int)Math.Round(root.ActualHeight)), 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            var pixels = new byte[rtb.PixelWidth * rtb.PixelHeight * 4];
            rtb.CopyPixels(pixels, rtb.PixelWidth * 4, 0);
            var opaque = 0;
            for (var i = 3; i < pixels.Length; i += 4) if (pixels[i] > 200) opaque++;
            Check("render: WPF visual tree renders non-empty bitmap", rtb.PixelWidth > 1000 && opaque > 100000, $"{rtb.PixelWidth}x{rtb.PixelHeight}, opaque={opaque}");
        }
        catch (Exception ex)
        {
            Fail("unexpected exception", ex.ToString());
        }

        Lines.Add("");
        Lines.Add($"RESULT: {_pass} passed, {_fail} failed");
        var path = reportPath ?? Path.Combine(Path.GetTempPath(), "plaguetrainer-selftest.txt");
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllLines(path, Lines, new UTF8Encoding(false));
        }
        catch
        {
            // 报告写不出去时以退出码为准
        }
        return _fail == 0;
    }

    private static void Check(string name, bool ok, string? detail = null)
    {
        if (ok) _pass++; else _fail++;
        Lines.Add((ok ? "PASS " : "FAIL ") + name + (string.IsNullOrEmpty(detail) ? "" : "   [" + detail + "]"));
    }

    private static void Fail(string name, string detail) => Check(name, false, detail);

    private static async Task Settle(int ms)
    {
        await Task.Delay(ms);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
    }

    private static T? Find<T>(DependencyObject root, string automationName) where T : DependencyObject
    {
        if (root is T match && AutomationProperties.GetName(root) == automationName) return match;
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var r = Find<T>(VisualTreeHelper.GetChild(root, i), automationName);
            if (r is not null) return r;
        }
        return null;
    }

    private static void Invoke(Button button)
    {
        var peer = UIElementAutomationPeer.CreatePeerForElement(button);
        var invoke = peer.GetPattern(PatternInterface.Invoke) as IInvokeProvider;
        invoke?.Invoke();
    }

    private static void Toggle(CheckBox checkBox)
    {
        var peer = UIElementAutomationPeer.CreatePeerForElement(checkBox);
        Lines.Add($"   [diag] toggle {AutomationProperties.GetName(checkBox)}: peer={peer?.GetType().Name ?? "null"}, enabled={checkBox.IsEnabled}, before={checkBox.IsChecked}, cmd={checkBox.Command?.GetType().Name ?? "null"}");
        var toggle = peer?.GetPattern(PatternInterface.Toggle) as IToggleProvider;
        if (toggle is null) { Lines.Add("   [diag] no IToggleProvider"); return; }
        toggle.Toggle();
        Lines.Add($"   [diag] after toggle: check={checkBox.IsChecked}");
    }
}