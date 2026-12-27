using System.IO;
using System.Windows;
using PlagueTrainer.Models;
using PlagueTrainer.Runtime;
using PlagueTrainer.Services;
using PlagueTrainer.ViewModels;

namespace PlagueTrainer;

public partial class App : Application
{
    public static AppOptions Options { get; private set; } = new();

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) =>
        {
            try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "plaguetrainer-unhandled.txt"), args.Exception.ToString()); } catch { }
        };
        try
        {
            Options = AppOptions.Parse(e.Args);
            var ephemeral = Options.Ephemeral;

            // 正常启动时读取本机设置；截图 / 自测模式使用干净默认值，不读写用户设置文件。
            var settings = ephemeral ? new AppSettings() : SettingsStore.Load();
            Motion.ReduceMotion = settings.ReduceMotion;

            // ★ 真实后端注入点：BackendFactory.Create 返回 lead 的 RealTrainerBackend。
            // --capture / --selftest 固定使用 SampleTrainerBackend（离线、确定性样例数据），不受是否开着游戏影响；
            // 正常运行（无参数）走 BackendFactory → RealTrainerBackend。
            var useSampleBackend = (Options.Capture || Options.SelfTest || Options.Perf) && Environment.GetEnvironmentVariable("PLAGUETRAINER_REAL_CAPTURE") != "1";
            var backend = useSampleBackend
                ? new SampleTrainerBackend(simulateDrift: false)
                : BackendFactory.Create(simulateDrift: !ephemeral);
            var sound = new SoundService { Enabled = settings.SoundEnabled, Volume = settings.SoundVolume / 100.0 };
            var viewModel = new MainViewModel(backend, sound, settings, persistSettings: !ephemeral);

            var window = new MainWindow { DataContext = viewModel };
            MainWindow = window;
            window.Show();
            await viewModel.StartAsync();

            if (Options.Capture)
            {
                await CaptureRunner.RunAsync(window, viewModel, Options.CaptureDirectory);
                Shutdown(0);
                return;
            }

            if (Options.SelfTest)
            {
                var ok = await SelfTestRunner.RunAsync(window, viewModel, Options.SelfTestReportPath);
                Shutdown(ok ? 0 : 1);
                return;
            }

            if (Options.Perf)
            {
                var path = string.IsNullOrEmpty(Options.PerfReportPath) ? Path.Combine(Path.GetTempPath(), "plaguetrainer-perf.txt") : Options.PerfReportPath;
                await PerfRunner.RunAsync(window, viewModel, path);
                Shutdown(0);
                return;
            }
        }
        catch (Exception ex)
        {
            try
            {
                File.WriteAllText(Path.Combine(Path.GetTempPath(), "plaguetrainer-startup-error.txt"), ex.ToString());
            }
            catch
            {
                // ignore
            }
            Shutdown(1);
        }
    }
}