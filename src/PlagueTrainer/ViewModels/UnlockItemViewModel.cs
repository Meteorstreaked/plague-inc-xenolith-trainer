using System.Windows.Media;

namespace PlagueTrainer.ViewModels;

public sealed class UnlockItemViewModel : ObservableObject
{
    private bool _isUnlocked;

    public Models.UnlockKind Kind { get; init; }
    public string Title { get; init; } = "";
    public string English { get; init; } = "";
    public string Description { get; init; } = "";
    public string Flavor { get; init; } = "";
    public Geometry Icon { get; init; } = Geometry.Empty;

    public bool IsUnlocked
    {
        get => _isUnlocked;
        set
        {
            if (!SetProperty(ref _isUnlocked, value)) return;
            OnPropertiesChanged(nameof(StatusText), nameof(ActionText));
        }
    }

    public string StatusText => _isUnlocked ? "已解锁" : "未解锁";
    public string ActionText => _isUnlocked ? "恢复默认" : "开启解锁补丁";
}
