using System.Windows.Media;

namespace PlagueTrainer.ViewModels;

public sealed class NavItem : ObservableObject
{
    private bool _isSelected;

    public string Key { get; init; } = "";
    public string Title { get; init; } = "";
    public string English { get; init; } = "";
    public int Index { get; init; }
    public Geometry Icon { get; init; } = Geometry.Empty;
    public PageViewModel Page { get; init; } = null!;

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}
