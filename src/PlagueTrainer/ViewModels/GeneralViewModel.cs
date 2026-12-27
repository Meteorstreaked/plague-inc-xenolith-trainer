using System.Globalization;
using PlagueTrainer.Models;
using PlagueTrainer.Services;

namespace PlagueTrainer.ViewModels;

/// <summary>常规修改页：DNA、三围属性、解药进度。</summary>
public sealed class GeneralViewModel : PageViewModel
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public GeneralViewModel(ITrainerBackend backend, ISoundService sound, ToastCenter toasts)
        : base(backend, sound, toasts)
    {
        Dna = new NumericFieldViewModel(backend, sound, toasts, TrainerField.DnaPoints,
            "DNA / 进化点数", "EVOLUTION POINTS", "DNApoints · 改写当前对局可支配的进化点数", "点", false,
            v => v.ToString("N0", Inv), "DNA");

        Infectivity = new NumericFieldViewModel(backend, sound, toasts, TrainerField.Infectivity,
            "传染性", "INFECTIVITY", "Infectivity · 影响病原体传播速度", "点", true,
            v => v.ToString("0", Inv));

        Severity = new NumericFieldViewModel(backend, sound, toasts, TrainerField.Severity,
            "严重性", "SEVERITY", "Severity · 影响疫情严重程度", "点", true,
            v => v.ToString("0", Inv));

        Lethality = new NumericFieldViewModel(backend, sound, toasts, TrainerField.Lethality,
            "致死性", "LETHALITY", "Lethality · 影响感染致死概率", "点", true,
            v => v.ToString("0", Inv));

        Cure = new NumericFieldViewModel(backend, sound, toasts, TrainerField.CureProgress,
            "解药进度", "CURE PROGRESS", "CureProgress · 解药研发完成度（0–100%）", "%", true,
            v => $"{v:0}%", "解药进度");

        Fields = new NumericFieldViewModel[] { Dna, Infectivity, Severity, Lethality, Cure };
    }

    public override string Key => "general";
    public override string Title => "常规修改";
    public override string Kicker => "GENERAL TWEAKS · 02";
    public override string Subtitle => "资源、三围属性与解药进度，改完即写入当前对局。";
    public override string IndexText => "02 / 05";

    public NumericFieldViewModel Dna { get; }
    public NumericFieldViewModel Infectivity { get; }
    public NumericFieldViewModel Severity { get; }
    public NumericFieldViewModel Lethality { get; }
    public NumericFieldViewModel Cure { get; }
    public IReadOnlyList<NumericFieldViewModel> Fields { get; }

    public override void ApplySnapshot(TrainerSnapshot snapshot)
    {
        foreach (var field in Fields) field.ApplySnapshot(snapshot);
    }
}
