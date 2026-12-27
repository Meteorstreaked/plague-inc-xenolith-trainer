using System.Windows.Input;

namespace PlagueTrainer.Services;

/// <summary>把 HotkeySettings 里的字符串（如 "Ctrl+Shift+U"）解析成 WPF 的 ModifierKeys + Key。</summary>
public static class HotkeyParser
{
    public static (ModifierKeys Modifiers, Key Key)? Parse(string? gesture)
    {
        if (string.IsNullOrWhiteSpace(gesture)) return null;
        var parts = gesture.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return null;

        var modifiers = ModifierKeys.None;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            switch (parts[i].ToLowerInvariant())
            {
                case "ctrl":
                case "control":
                    modifiers |= ModifierKeys.Control;
                    break;
                case "shift":
                    modifiers |= ModifierKeys.Shift;
                    break;
                case "alt":
                    modifiers |= ModifierKeys.Alt;
                    break;
                case "win":
                case "windows":
                    modifiers |= ModifierKeys.Windows;
                    break;
                default:
                    return null;
            }
        }

        var key = ParseKey(parts[^1]);
        return key is null ? null : (modifiers, key.Value);
    }

    public static bool Matches(string? gesture, ModifierKeys modifiers, Key key)
    {
        var parsed = Parse(gesture);
        if (parsed is null) return false;
        if (parsed.Value.Modifiers != modifiers) return false;
        if (parsed.Value.Key == key) return true;

        // 主键盘数字与小键盘数字等价（Ctrl+1 也可用小键盘 1）
        var want = (int)parsed.Value.Key;
        var got = (int)key;
        if (want >= (int)Key.D0 && want <= (int)Key.D9 && got >= (int)Key.NumPad0 && got <= (int)Key.NumPad9)
            return want - (int)Key.D0 == got - (int)Key.NumPad0;
        return false;
    }

    /// <summary>给设置页的键帽用："Ctrl+Shift+U" → ["Ctrl", "Shift", "U"]。</summary>
    public static IReadOnlyList<string> KeyCaps(string? gesture) =>
        string.IsNullOrWhiteSpace(gesture)
            ? Array.Empty<string>()
            : gesture.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static Key? ParseKey(string token)
    {
        if (token.Length == 1)
        {
            if (char.IsDigit(token[0])) return (Key)((int)Key.D0 + (token[0] - '0'));
            if (char.IsLetter(token[0])) return (Key)((int)Key.A + (char.ToUpperInvariant(token[0]) - 'A'));
        }
        if (token.Length >= 2 && (token[0] == 'F' || token[0] == 'f') && int.TryParse(token[1..], out var n) && n is >= 1 and <= 24)
            return (Key)((int)Key.F1 + (n - 1));
        return Enum.TryParse<Key>(token, ignoreCase: true, out var key) ? key : null;
    }
}
