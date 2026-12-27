namespace PlagueTrainer.Models;

/// <summary>当前对局的游戏模式。</summary>
public enum GameMode
{
    /// <summary>普通病原体。</summary>
    Normal,
    /// <summary>异星晶（Xenolith）。</summary>
    Xenolith,
}

/// <summary>可由修改器读写的数值字段。后端负责把枚举映射到真实内存地址。</summary>
public enum TrainerField
{
    DnaPoints,
    Infectivity,
    Severity,
    Lethality,
    CureProgress,
    XnaPoints,
    XenolithInvestigating,
    ResearchStage,
    XenolithDeployment,
    CrystalTerrainWeightedAvg,
}

/// <summary>Steam 解锁补丁对应的三类内容。</summary>
public enum UnlockKind
{
    Diseases,
    Scenarios,
    Genes,
}

/// <summary>
/// 后端一次读取得到的完整快照。UI 只读取该模型，不接触任何进程内存。
/// 字段命名与 analysis/MEMORY_MAP.md 中的游戏字段对应（见各字段注释）。
/// </summary>
public sealed record TrainerSnapshot
{
    public bool IsConnected { get; init; }
    public string ProcessName { get; init; } = "PlagueIncEvolved.exe";
    public int ProcessId { get; init; }
    public string GameVersion { get; init; } = "1.24.0.9";
    public GameMode Mode { get; init; } = GameMode.Xenolith;
    /// <summary>场景名，例如「异星晶 · 标准模式」。</summary>
    public string ScenarioName { get; init; } = "异星晶 · 标准模式";
    /// <summary>对局阶段，例如「对局进行中」。</summary>
    public string MatchState { get; init; } = "对局进行中";
    public DateTimeOffset SessionStartedAt { get; init; }
    /// <summary>DNA / 进化点数（DNApoints）。</summary>
    public double DnaPoints { get; init; }
    /// <summary>传染性（Infectivity）。</summary>
    public double Infectivity { get; init; }
    /// <summary>严重性（Severity）。</summary>
    public double Severity { get; init; }
    /// <summary>致死性（Lethality）。</summary>
    public double Lethality { get; init; }
    /// <summary>解药进度（0–100，cureCompletePerc / 解药条）。</summary>
    public double CureProgress { get; init; }
    /// <summary>XNA 点数（XNA / evoPoints）。</summary>
    public double XnaPoints { get; init; }
    /// <summary>异星调查进度（xenolithInvestigating，0–100）。</summary>
    public double XenolithInvestigating { get; init; }
    /// <summary>研究阶段（ResearchStage，0–ResearchStageMax）。</summary>
    public double ResearchStage { get; init; }
    public double ResearchStageMax { get; init; } = 5;
    /// <summary>扰乱部署进度（xenolithDeployment，0–100）。</summary>
    public double XenolithDeployment { get; init; }
    /// <summary>异星化进度（crystalTerrainWeightedAvg，0–100）。</summary>
    public double CrystalTerrainWeightedAvg { get; init; }
    /// <summary>Steam 解锁补丁：全部病原体。</summary>
    public bool AllDiseasesUnlocked { get; init; }
    /// <summary>Steam 解锁补丁：全部官方场景。</summary>
    public bool AllScenariosUnlocked { get; init; }
    /// <summary>Steam 解锁补丁：全部基因 / 任务部队。</summary>
    public bool AllGenesUnlocked { get; init; }
    /// <summary>
    /// 当前已锁定的字段（可选）。UI 仅在首次拿到快照时用它来初始化锁状态；
    /// 之后锁状态以 UI 操作为准（SetLockCommand）。不实现该字段的后端也不会影响锁功能。
    /// </summary>
    public IReadOnlyList<TrainerField> LockedFields { get; init; } = Array.Empty<TrainerField>();
    /// <summary>后端给出的可读错误（读取失败、进程退出等）。</summary>
    public string? ErrorMessage { get; init; }

    public static TrainerSnapshot Disconnected(string? error = null) => new()
    {
        IsConnected = false,
        ErrorMessage = error ?? "未检测到瘟疫公司进程",
    };
}

/// <summary>UI → 后端的命令（访问者：后端实现 switch）。</summary>
public abstract record TrainerCommand;

/// <summary>写入一个字段；若该字段已锁定，后端应同时更新锁定目标为 Value。</summary>
public sealed record SetValueCommand(TrainerField Field, double Value) : TrainerCommand;

/// <summary>开启/关闭某个字段的锁定。Locked=true 时 Value 即锁定目标；后端应周期性回写该值。</summary>
public sealed record SetLockCommand(TrainerField Field, bool Locked, double Value) : TrainerCommand;

/// <summary>切换一项 Steam 解锁补丁。</summary>
public sealed record SetUnlockCommand(UnlockKind Kind, bool Unlocked) : TrainerCommand;

/// <summary>后端执行结果。成功时建议同时带回最新快照，UI 可立即回显。</summary>
public sealed record BackendResult(bool Success, string Message, TrainerSnapshot? Snapshot = null)
{
    public static BackendResult Ok(string message, TrainerSnapshot? snapshot = null) => new(true, message, snapshot);
    public static BackendResult Fail(string message) => new(false, message);
}