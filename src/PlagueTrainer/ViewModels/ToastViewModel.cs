using PlagueTrainer.Services;

namespace PlagueTrainer.ViewModels;

public sealed class ToastViewModel : ObservableObject
{
    public ToastKind Kind { get; init; }
    public string Title { get; init; } = "";
    public string Message { get; init; } = "";

    public string Glyph => Kind switch
    {
        ToastKind.Success => "✓",
        ToastKind.Info => "i",
        ToastKind.Warning => "!",
        _ => "×",
    };

    public string KindName => Kind.ToString();
}
