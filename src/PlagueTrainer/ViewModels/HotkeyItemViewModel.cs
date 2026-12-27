namespace PlagueTrainer.ViewModels;

public sealed class HotkeyItemViewModel
{
    public string Label { get; init; } = "";
    public string Hint { get; init; } = "";
    public string Gesture { get; init; } = "";
    public IReadOnlyList<string> Keys { get; init; } = Array.Empty<string>();
}
