using System.Globalization;
using System.Windows.Input;
using PlagueTrainer.Models;
using PlagueTrainer.Services;

namespace PlagueTrainer.ViewModels;

/// <summary>异星体页：XNA 点数 + 调查 / 研究 / 扰乱部署 / 异星化四条进度。</summary>
public sealed class AlienViewModel : PageViewModel
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public AlienViewModel(ITrainerBackend backend, ISoundService sound, ToastCenter toasts)
        : base(backend, sound, toasts)
    {
        Xna = new NumericFieldViewModel(backend, sound, toasts, TrainerField.XnaPoints,
            "XNA 点数", "XENOLITH POINTS", "XnaPoints · 异星晶专属资源", "点", false,
            v => v.ToString("N0", Inv), "XNA 点数");

        Investigating = new NumericFieldViewModel(backend, sound, toasts, TrainerField.XenolithInvestigating,
            "调查进度", "INVESTIGATION", "xenolithInvestigating · 异星调查完成度", "%", true,
            v => $"{v:0}%", "调查进度");

        Research = new NumericFieldViewModel(backend, sound, toasts, TrainerField.ResearchStage,
            "研究阶段", "RESEARCH STAGE", "ResearchStage · 0 调查 / 1 研究 / 2 部署 / 3 完成", "阶段", true,
            v => $"阶段 {v:0} / 3", "研究阶段");

        Deployment = new NumericFieldViewModel(backend, sound, toasts, TrainerField.XenolithDeployment,
            "扰乱部署", "DISRUPTION DEPLOYMENT", "xenolithDeployment · 扰乱部署完成度", "%", true,
            v => $"{v:0}%", "扰乱部署");

        Crystal = new NumericFieldViewModel(backend, sound, toasts, TrainerField.CrystalTerrainWeightedAvg,
            "异星化进度", "XENOLITHIZATION", "crystalTerrainWeightedAvg · 全球异星化加权进度", "%", true,
            v => $"{v:0}%", "异星化进度");

        Fields = new NumericFieldViewModel[] { Xna, Investigating, Research, Deployment, Crystal };
        ProgressFields = new NumericFieldViewModel[] { Investigating, Research, Deployment, Crystal };

        MaxAllCommand = new AsyncRelayCommand(_ => MaxAllAsync());
    }

    public override string Key => "alien";
    public override string Title => "异星体";
    public override string Kicker => "XENOLITH · 03";
    public override string Subtitle => "XNA 点数与四条异星进度，拖动滑块或直接输入数值。";
    public override string IndexText => "03 / 05";

    public NumericFieldViewModel Xna { get; }
    public NumericFieldViewModel Investigating { get; }
    public NumericFieldViewModel Research { get; }
    public NumericFieldViewModel Deployment { get; }
    public NumericFieldViewModel Crystal { get; }
    public IReadOnlyList<NumericFieldViewModel> Fields { get; }
    public IReadOnlyList<NumericFieldViewModel> ProgressFields { get; }

    public ICommand MaxAllCommand { get; }

    /// <summary>把四条异星进度一次性写到上限（快捷操作 / 热键 / 按钮共用）。</summary>
    public async Task MaxAllAsync()
    {
        foreach (var field in ProgressFields)
            await field.SetToAsync(field.Max, announce: false, playSound: false);

        Sound.Play(SoundCue.Success);
        Toasts.Show(ToastKind.Success, "异星进度已拉满", "调查 / 研究 / 扰乱部署 / 异星化 已写到上限。");
    }

    public override void ApplySnapshot(TrainerSnapshot snapshot)
    {
        foreach (var field in Fields) field.ApplySnapshot(snapshot);
    }
}
