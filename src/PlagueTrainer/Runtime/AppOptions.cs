using System.IO;

namespace PlagueTrainer.Runtime;

/// <summary>命令行开关：--capture &lt;dir&gt; / --selftest / --selftest-report &lt;file&gt; / --no-persist。</summary>
public sealed class AppOptions
{
    public bool Capture { get; private set; }
    public string CaptureDirectory { get; private set; } = "";
    public bool SelfTest { get; private set; }
    public string? SelfTestReportPath { get; private set; }
    public bool NoPersist { get; private set; }
    public bool Perf { get; private set; }
    public string PerfReportPath { get; private set; } = "";

    public bool Ephemeral => Capture || SelfTest || NoPersist || Perf;

    public static AppOptions Parse(string[] args)
    {
        var o = new AppOptions();
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--capture":
                    o.Capture = true;
                    if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                        o.CaptureDirectory = Path.GetFullPath(args[++i]);
                    break;
                case "--selftest":
                    o.SelfTest = true;
                    break;
                case "--selftest-report":
                    if (i + 1 < args.Length) o.SelfTestReportPath = Path.GetFullPath(args[++i]);
                    break;
                case "--no-persist":
                    o.NoPersist = true;
                    break;
                case "--perf":
                    o.Perf = true;
                    if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                        o.PerfReportPath = Path.GetFullPath(args[++i]);
                    break;
            }
        }
        if (string.IsNullOrEmpty(o.CaptureDirectory))
            o.CaptureDirectory = Path.Combine(AppContext.BaseDirectory, "ui_preview");
        return o;
    }
}