using PlagueTrainer.Models;
using PlagueTrainer.Services;

namespace PlagueTrainer.ViewModels;

/// <summary>每个页面的公共基类：标题区文案 + 快照入口。</summary>
public abstract class PageViewModel : ObservableObject
{
    protected PageViewModel(ITrainerBackend backend, ISoundService sound, ToastCenter toasts)
    {
        Backend = backend;
        Sound = sound;
        Toasts = toasts;
    }

    protected ITrainerBackend Backend { get; }
    protected ISoundService Sound { get; }
    protected ToastCenter Toasts { get; }

    public abstract string Key { get; }
    public abstract string Title { get; }
    /// <summary>标题上方的小字，例如 "OVERVIEW · 01"。</summary>
    public abstract string Kicker { get; }
    public abstract string Subtitle { get; }
    /// <summary>标题右侧页码，例如 "01 / 05"。</summary>
    public abstract string IndexText { get; }

    public virtual void ApplySnapshot(TrainerSnapshot snapshot) { }
}
