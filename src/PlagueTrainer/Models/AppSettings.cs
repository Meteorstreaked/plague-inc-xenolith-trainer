namespace PlagueTrainer.Models;

/// <summary>热键一览（显示的单一来源）。当前在修改器窗口聚焦时由 MainWindow 匹配生效。</summary>
public sealed class HotkeySettings
{
    public string Overview { get; set; } = "Ctrl+1";
    public string General { get; set; } = "Ctrl+2";
    public string Alien { get; set; } = "Ctrl+3";
    public string Unlock { get; set; } = "Ctrl+4";
    public string Settings { get; set; } = "Ctrl+5";
    public string UnlockAll { get; set; } = "Ctrl+Shift+U";
    public string ResetCure { get; set; } = "Ctrl+Shift+R";
    public string ReleaseAllLocks { get; set; } = "Ctrl+Shift+X";
}

/// <summary>本机持久化设置（%LOCALAPPDATA%\PlagueTrainer\settings.json）。</summary>
public sealed class AppSettings
{
    public bool SoundEnabled { get; set; } = true;
    public int SoundVolume { get; set; } = 70;
    public bool ReduceMotion { get; set; }
    public bool TopMost { get; set; }
    public HotkeySettings Hotkeys { get; set; } = new();
}
