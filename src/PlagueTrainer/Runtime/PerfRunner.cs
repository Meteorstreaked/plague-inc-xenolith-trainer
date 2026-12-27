using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using PlagueTrainer.ViewModels;

namespace PlagueTrainer.Runtime;

/// <summary>--perf: drive real WPF pages/slider and record CompositionTarget.Rendering frame intervals.</summary>
public static class PerfRunner
{
    public static async Task RunAsync(MainWindow window, MainViewModel vm, string reportPath)
    {
        window.Activate();
        await Task.Delay(1000);

        var phases = new Dictionary<string, List<double>>();
        var sw = Stopwatch.StartNew();
        var last = 0.0;
        string? current = null;
        EventHandler onRendering = (_, _) =>
        {
            var t = sw.Elapsed.TotalMilliseconds;
            if (current != null && last > 0) phases[current].Add(t - last);
            last = t;
        };
        CompositionTarget.Rendering += onRendering;

        void Begin(string name) { phases[name] = new List<double>(); current = name; last = 0; }
        void End() { current = null; }

        // 1) Page switching (animation: opacity 280ms + translate 320ms)
        Begin("page_switch");
        for (var round = 0; round < 3; round++)
        {
            for (var i = 1; i <= 4; i++)
            {
                vm.NavigateToIndex(i);
                await Task.Delay(350);
            }
            vm.NavigateToIndex(0);
            await Task.Delay(350);
        }
        End();

        // 2) Slider drag on general page (60 updates over ~1s; 240ms debounce write at the end)
        vm.NavigateToIndex(1);
        await Task.Delay(700);
        Begin("slider_drag");
        var field = vm.General.Infectivity;
        for (var i = 0; i <= 60; i++)
        {
            field.SliderValue = 2 + i * (90.0 / 60.0);
            await Task.Delay(16);
        }
        await Task.Delay(500);
        End();

        // 3) Big number animation after setting DNA
        vm.NavigateToIndex(0);
        await Task.Delay(700);
        Begin("number_animation");
        vm.General.Dna.SliderValue = 43210;
        await Task.Delay(800);
        End();
        await Task.Delay(200);

        CompositionTarget.Rendering -= onRendering;

        var sb = new StringBuilder();
        sb.AppendLine("PlagueTrainer WPF frame timing (CompositionTarget.Rendering)");
        sb.AppendLine("time=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine();
        foreach (var kv in phases)
        {
            var d = kv.Value;
            if (d.Count == 0) { sb.AppendLine(kv.Key + ": no frames"); continue; }
            var sorted = d.OrderBy(x => x).ToArray();
            var mean = d.Average();
            sb.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0,-18} frames={1,4} mean={2,5:0.0}ms median={3,5:0.0}ms p95={4,5:0.0}ms max={5,5:0.0}ms fps={6,5:0.0} >25ms={7} >33ms={8}",
                kv.Key, d.Count, mean, sorted[sorted.Length / 2], sorted[(int)((sorted.Length - 1) * 0.95)], sorted[^1], 1000.0 / mean,
                d.Count(x => x > 25), d.Count(x => x > 33)));
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(reportPath))!);
        File.WriteAllText(reportPath, sb.ToString());
    }
}
