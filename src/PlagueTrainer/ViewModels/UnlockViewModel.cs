using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using PlagueTrainer.Controls;
using PlagueTrainer.Models;
using PlagueTrainer.Services;

namespace PlagueTrainer.ViewModels;

/// <summary>解锁页：三类 Steam 解锁补丁（全部病原体 / 全部官方场景 / 全部基因与任务部队）。</summary>
public sealed class UnlockViewModel : PageViewModel
{
    public UnlockViewModel(ITrainerBackend backend, ISoundService sound, ToastCenter toasts)
        : base(backend, sound, toasts)
    {
        Items = new ObservableCollection<UnlockItemViewModel>
        {
            new()
            {
                Kind = UnlockKind.Diseases,
                Title = "全部病原体",
                English = "ALL PATHOGENS",
                Description = "解锁所有病原体与特殊病原体，自由选择开局。",
                Flavor = "DISEASE UNLOCK",
                Icon = IconGeometries.Virus,
            },
            new()
            {
                Kind = UnlockKind.Scenarios,
                Title = "全部官方场景",
                English = "ALL OFFICIAL SCENARIOS",
                Description = "打开官方场景选择，不再受进度与成就限制。",
                Flavor = "SCENARIO UNLOCK",
                Icon = IconGeometries.Globe,
            },
            new()
            {
                Kind = UnlockKind.Genes,
                Title = "全部基因 / 任务部队",
                English = "ALL GENES & TASK FORCES",
                Description = "解锁全部基因与任务部队配置，随意搭配。",
                Flavor = "GENE UNLOCK",
                Icon = IconGeometries.Dna,
            },
        };

        foreach (var item in Items) item.PropertyChanged += OnItemChanged;

        ToggleItemCommand = new AsyncRelayCommand(p => ToggleItemAsync(p as UnlockItemViewModel));
        UnlockAllCommand = new AsyncRelayCommand(_ => SetAllAsync(true));
        RestoreAllCommand = new AsyncRelayCommand(_ => SetAllAsync(false));
    }

    public override string Key => "unlock";
    public override string Title => "解锁";
    public override string Kicker => "UNLOCKS · 04";
    public override string Subtitle => "三项 Steam 解锁补丁，一键打开全部官方内容。";
    public override string IndexText => "04 / 05";

    public ObservableCollection<UnlockItemViewModel> Items { get; }

    public int UnlockedCount => Items.Count(i => i.IsUnlocked);
    public string SummaryText => $"{UnlockedCount} / {Items.Count} 已解锁";
    public string SummaryTitle => UnlockedCount == Items.Count
        ? "全部内容已解锁"
        : UnlockedCount == 0 ? "尚未解锁任何内容" : "部分解锁已生效";
    public bool AllUnlocked => UnlockedCount == Items.Count;
    public double UnlockedRatio => Items.Count == 0 ? 0 : UnlockedCount * 100.0 / Items.Count;

    public ICommand ToggleItemCommand { get; }
    public ICommand UnlockAllCommand { get; }
    public ICommand RestoreAllCommand { get; }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UnlockItemViewModel.IsUnlocked)) RaiseSummary();
    }

    private void RaiseSummary() => OnPropertiesChanged(
        nameof(UnlockedCount), nameof(SummaryText), nameof(SummaryTitle), nameof(AllUnlocked), nameof(UnlockedRatio));

    private async Task ToggleItemAsync(UnlockItemViewModel? item)
    {
        if (item is null) return;
        var desired = !item.IsUnlocked;
        try
        {
            var result = await Backend.ExecuteAsync(new SetUnlockCommand(item.Kind, desired));
            if (!result.Success)
            {
                Toasts.Show(ToastKind.Error, $"解锁失败 · {item.Title}", result.Message);
                Sound.Play(SoundCue.Warn);
                return;
            }

            item.IsUnlocked = desired;
            Sound.Play(desired ? SoundCue.Success : SoundCue.Tap);
            Toasts.Show(desired ? ToastKind.Success : ToastKind.Info,
                desired ? $"已解锁 · {item.Title}" : $"已还原 · {item.Title}",
                desired ? $"{item.Title} 解锁补丁已写入当前对局。" : $"{item.Title} 已恢复默认状态。");
        }
        catch (Exception ex)
        {
            Toasts.Show(ToastKind.Error, $"解锁失败 · {item.Title}", ex.Message);
            Sound.Play(SoundCue.Warn);
        }
    }

    /// <summary>一键解锁 / 一键还原。逐项下发 SetUnlockCommand，最后统一提示。</summary>
    public async Task SetAllAsync(bool value)
    {
        var changedAny = false;
        string? error = null;
        foreach (var item in Items)
        {
            if (item.IsUnlocked == value) continue;
            try
            {
                var result = await Backend.ExecuteAsync(new SetUnlockCommand(item.Kind, value));
                if (!result.Success)
                {
                    error = result.Message;
                    break;
                }
                item.IsUnlocked = value;
                changedAny = true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                break;
            }
        }

        if (error is not null)
        {
            Sound.Play(SoundCue.Warn);
            Toasts.Show(ToastKind.Error, "解锁失败", error);
            return;
        }

        if (!changedAny)
        {
            Toasts.Show(ToastKind.Info, value ? "已经是全部解锁" : "已经是默认状态", "没有需要更改的解锁项。");
            return;
        }

        if (value)
        {
            Sound.Play(SoundCue.Success);
            Toasts.Show(ToastKind.Success, "全部解锁已开启", "3 项 Steam 解锁补丁已写入当前对局。");
        }
        else
        {
            Sound.Play(SoundCue.Tap);
            Toasts.Show(ToastKind.Info, "解锁已恢复默认", "三项解锁补丁均已关闭。");
        }
    }

    public override void ApplySnapshot(TrainerSnapshot snapshot)
    {
        foreach (var item in Items)
        {
            item.IsUnlocked = item.Kind switch
            {
                UnlockKind.Diseases => snapshot.AllDiseasesUnlocked,
                UnlockKind.Scenarios => snapshot.AllScenariosUnlocked,
                UnlockKind.Genes => snapshot.AllGenesUnlocked,
                _ => false,
            };
        }
    }
}
