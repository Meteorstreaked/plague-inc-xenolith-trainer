namespace PlagueTrainer.Models;

/// <summary>字段的范围、整数性与读写工具（UI 与示例后端共用，真实后端可复用）。</summary>
public static class TrainerFieldMeta
{
    public static (double Min, double Max) Range(TrainerField field) => field switch
    {
        TrainerField.DnaPoints => (0, 9_999_999),
        TrainerField.Infectivity => (0, 100),
        TrainerField.Severity => (0, 100),
        TrainerField.Lethality => (0, 100),
        TrainerField.CureProgress => (0, 100),
        TrainerField.XnaPoints => (0, 999_999),
        TrainerField.XenolithInvestigating => (0, 100),
        TrainerField.ResearchStage => (0, 3),
        TrainerField.XenolithDeployment => (0, 100),
        TrainerField.CrystalTerrainWeightedAvg => (0, 100),
        _ => (0, 100),
    };

    public static bool IsInteger(TrainerField field) => field is not TrainerField.CureProgress;

    public static string DisplayName(TrainerField field) => field switch
    {
        TrainerField.DnaPoints => "DNA / 进化点数",
        TrainerField.Infectivity => "传染性",
        TrainerField.Severity => "严重性",
        TrainerField.Lethality => "致死性",
        TrainerField.CureProgress => "解药进度",
        TrainerField.XnaPoints => "XNA 点数",
        TrainerField.XenolithInvestigating => "调查进度",
        TrainerField.ResearchStage => "研究阶段",
        TrainerField.XenolithDeployment => "扰乱部署",
        TrainerField.CrystalTerrainWeightedAvg => "异星化进度",
        _ => field.ToString(),
    };

    public static double Clamp(TrainerField field, double value)
    {
        var (min, max) = Range(field);
        if (double.IsNaN(value) || double.IsInfinity(value)) return min;
        value = Math.Clamp(value, min, max);
        return IsInteger(field) ? Math.Round(value, MidpointRounding.AwayFromZero) : Math.Round(value, 1);
    }

    public static double Read(TrainerSnapshot snapshot, TrainerField field) => field switch
    {
        TrainerField.DnaPoints => snapshot.DnaPoints,
        TrainerField.Infectivity => snapshot.Infectivity,
        TrainerField.Severity => snapshot.Severity,
        TrainerField.Lethality => snapshot.Lethality,
        TrainerField.CureProgress => snapshot.CureProgress,
        TrainerField.XnaPoints => snapshot.XnaPoints,
        TrainerField.XenolithInvestigating => snapshot.XenolithInvestigating,
        TrainerField.ResearchStage => snapshot.ResearchStage,
        TrainerField.XenolithDeployment => snapshot.XenolithDeployment,
        TrainerField.CrystalTerrainWeightedAvg => snapshot.CrystalTerrainWeightedAvg,
        _ => 0,
    };

    public static TrainerSnapshot Write(TrainerSnapshot snapshot, TrainerField field, double value) => field switch
    {
        TrainerField.DnaPoints => snapshot with { DnaPoints = value },
        TrainerField.Infectivity => snapshot with { Infectivity = value },
        TrainerField.Severity => snapshot with { Severity = value },
        TrainerField.Lethality => snapshot with { Lethality = value },
        TrainerField.CureProgress => snapshot with { CureProgress = value },
        TrainerField.XnaPoints => snapshot with { XnaPoints = value },
        TrainerField.XenolithInvestigating => snapshot with { XenolithInvestigating = value },
        TrainerField.ResearchStage => snapshot with { ResearchStage = value },
        TrainerField.XenolithDeployment => snapshot with { XenolithDeployment = value },
        TrainerField.CrystalTerrainWeightedAvg => snapshot with { CrystalTerrainWeightedAvg = value },
        _ => snapshot,
    };
}
