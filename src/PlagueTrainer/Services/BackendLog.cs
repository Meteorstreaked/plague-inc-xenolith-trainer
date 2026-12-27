#nullable enable
namespace PlagueTrainer.Services;

/// <summary>Small local diagnostic log in %LOCALAPPDATA%\PlagueTrainer\backend.log (never leaves the PC).</summary>
internal static class BackendLog
{
    private static readonly object Gate = new();
    public static string PathFile => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PlagueTrainer", "backend.log");
    public static void Write(string message)
    {
        try
        {
            lock (Gate)
            {
                var p = PathFile;
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(p)!);
                System.IO.File.AppendAllText(p, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + message + Environment.NewLine);
            }
        }
        catch { }
    }
}
