#nullable enable
using System.Diagnostics;
using System.Text;

namespace PlagueTrainer.Memory;

/// <summary>Current live binding. All addresses are valid only for this game process and this match.</summary>
internal sealed class GameBinding
{
    public ulong SpDisease { get; init; }
    public ulong DiseaseData { get; init; }
    public ulong PlayerInfo { get; init; }
    public bool IsXenolith { get; init; }
    public ulong SpDiseaseClass { get; init; }
}

/// <summary>
/// Version-specific locator for Plague Inc Evolved 1.24.0.9 (Unity/Mono, 64-bit).
/// Offsets are from analysis/MEMORY_MAP.md; addresses are always resolved fresh at runtime.
/// The first resolution scans resident heap pages (~10-15 s); later reads are fixed-offset O(1).
/// </summary>
internal static class TrainerLocator
{
    // SPDiseaseData fields (structure unchanged from the v1.18 layout; all verified on v1.24.0.9).
    public const int DataEvoPoints = 0x14;
    public const int DataInfectiousness = 0x20;
    public const int DataInfectiousnessMax = 0x24;
    public const int DataSeverity = 0x28;
    public const int DataSeverityMax = 0x2c;
    public const int DataLethality = 0x30;
    public const int DataLethalityMax = 0x34;
    public const int DataCureRequirements = 0x38;
    public const int DataGlobalCureResearch = 0x4c;
    public const int DataCureProgress = 0x54;
    public const int DataTurnNumber = 0x80;
    public const int DataDiseaseType = 0x2c8;

    // Disease (base class) auto-property backing fields.
    public const int SpDiseaseData = 0x7a8;
    public const int SpCrystalCountries = 0x41c;
    public const int SpCrystalTerrainWeightedAvg = 0x43c;
    public const int SpXenolithResearchStage = 0x438;
    public const int SpXenolithInvestigating = 0x440;
    public const int SpXenolithDeployment = 0x444;
    public const int SpNumInertCountries = 0x42c;

    public const int XenolithDiseaseType = 17; // Disease.EDiseaseType.XENOLITH_TYPE
    private const int PlayerInfoDiseaseOffset = 0x20; // CPlayerInfoSteam.disease (IPlayerInfo.disease)

    private static double Took(Stopwatch sw) => Math.Round(sw.Elapsed.TotalSeconds, 1);

    public static bool TryResolve(ProcessMemory mem, out GameBinding? binding, out string error)
    {
        binding = null; error = "";
        var sw = Stopwatch.StartNew();
        try
        {
            // 1) Find MonoClass "SPDisease" by its UTF-8 name string + validated name pointer.
            var nameHits = mem.FindBytes(Encoding.ASCII.GetBytes("SPDisease\0"));
            if (nameHits.Count == 0) { error = "未找到 SPDisease 类型（请先进入一局游戏）"; return false; }
            var nameSet = new HashSet<ulong>(nameHits.Take(64));
            var nameRefs = mem.FindQwords(nameSet);
            var klasses = new HashSet<ulong>();
            foreach (var (loc, _) in nameRefs)
            {
                if (loc < 0x48) continue;
                ulong k = loc - 0x48;
                try
                {
                    if (mem.ReadCString(mem.ReadU64(k + 0x48)) != "SPDisease") continue;
                    ulong fields = mem.ReadU64(k + 0x98);
                    ulong firstField = fields; // first MonoClassField (stride 0x20)
                    string? fn = mem.ReadCString(mem.ReadU64(firstField + 0x08));
                    int off = mem.ReadI32(firstField + 0x18);
                    if (fn == "diseaseData" && off == SpDiseaseData) klasses.Add(k);
                }
                catch { }
            }
            if (klasses.Count == 0) { error = "SPDisease 类校验失败（游戏版本/构建可能不同）"; return false; }

            // 2) MonoVTable candidates hold a pointer to the class; objects hold a pointer to the vtable.
            var vtHits = mem.FindQwords(klasses);
            var vtSet = new HashSet<ulong>();
            foreach (var h in vtHits) vtSet.Add(h.Location);
            if (vtSet.Count == 0) { error = "未找到 SPDisease 的 vtable 候选"; return false; }

            var objHits = mem.FindQwords(vtSet);
            var candidates = new List<GameBinding>();
            var seen = new HashSet<ulong>();
            foreach (var (objAddr, _) in objHits)
            {
                if (!seen.Add(objAddr)) continue;
                if (TryBind(mem, objAddr, true, out var b)) candidates.Add(b);
            }
            if (candidates.Count == 0) { error = "尚未找到当前对局的疾病数据（请进入一局游戏）"; return false; }

            // 3) The live player's disease is the one referenced from CPlayerInfoSteam.disease (+0x20).
            var candSet = new HashSet<ulong>();
            foreach (var c in candidates) candSet.Add(c.SpDisease);
            var refs = mem.FindQwords(candSet);
            var active = new Dictionary<ulong, ulong>();
            foreach (var (loc, val) in refs)
            {
                if (loc < PlayerInfoDiseaseOffset) continue;
                ulong start = loc - PlayerInfoDiseaseOffset;
                try
                {
                    ulong vt = mem.ReadU64(start);
                    ulong klass = mem.ReadU64(vt);
                    string? nm = mem.ReadCString(mem.ReadU64(klass + 0x48));
                    if (nm == "CPlayerInfoSteam" && mem.ReadU64(start + PlayerInfoDiseaseOffset) == val)
                        active[val] = start;
                }
                catch { }
            }

            GameBinding? pick = null;
            if (active.Count > 0)
            {
                foreach (var c in candidates)
                    if (active.ContainsKey(c.SpDisease)) { pick = WithPlayerInfo(c, active[c.SpDisease]); break; }
            }
            if (pick == null) { error = "当前不在对局中，进入一局游戏后会自动连接"; return false; }
            binding = pick;
            return true;
        }
        catch (Exception ex)
        {
            error = "内存定位异常: " + ex.Message;
            return false;
        }
    }

    private static GameBinding WithPlayerInfo(GameBinding c, ulong pi) => new()
    {
        SpDisease = c.SpDisease, DiseaseData = c.DiseaseData, PlayerInfo = pi,
        IsXenolith = c.IsXenolith, SpDiseaseClass = c.SpDiseaseClass
    };

    /// <summary>Bind a candidate/hot-updated SPDisease. plausible=true is used only during discovery, never after writes.</summary>
    public static bool TryBind(ProcessMemory mem, ulong sp, bool plausible, out GameBinding b)
    {
        b = null!;
        try
        {
            ulong data = mem.ReadU64(sp + SpDiseaseData);
            if (data < 0x10000 || data > 0x7fffffffffffUL) return false;
            if (mem.ReadI32(data + 0x10) != 0) return false;
            int type = mem.ReadI32(data + DataDiseaseType);
            if (type < 0 || type > XenolithDiseaseType) return false;
            if (plausible)
            {
                int evo = mem.ReadI32(data + DataEvoPoints);
                int turn = mem.ReadI32(data + DataTurnNumber);
                float cure = mem.ReadF32(data + DataCureProgress);
                int stage = mem.ReadI32(sp + SpXenolithResearchStage);
                float inv = mem.ReadF32(sp + SpXenolithInvestigating);
                float cta = mem.ReadF32(sp + SpCrystalTerrainWeightedAvg);
                float dep = mem.ReadF32(sp + SpXenolithDeployment);
                if (evo < 0 || evo > 10000000) return false;
                if (turn < 0 || turn > 50000) return false;
                if (!(cure >= -0.01f && cure < 3f)) return false;
                if (stage < 0 || stage > 3) return false;
                if (!(inv >= -0.001f && inv <= 1.001f)) return false;
                if (!(cta >= 0f && cta <= 1.001f)) return false;
                if (!(dep >= -0.001f && dep <= 1.001f)) return false;
            }
            b = new GameBinding { SpDisease = sp, DiseaseData = data, IsXenolith = type == XenolithDiseaseType };
            return true;
        }
        catch { return false; }
    }

    /// <summary>Cheap validation of a previously bound disease. Also follows CPlayerInfoSteam.disease to a new game.</summary>
    public static bool RefreshBinding(ProcessMemory mem, ref GameBinding binding)
    {
        try
        {
            if (binding.PlayerInfo != 0)
            {
                ulong cur = mem.ReadU64(binding.PlayerInfo + PlayerInfoDiseaseOffset);
                if (cur != 0 && cur != binding.SpDisease && TryBind(mem, cur, true, out var nb))
                {
                    binding = new GameBinding { SpDisease = nb.SpDisease, DiseaseData = nb.DiseaseData,
                        PlayerInfo = binding.PlayerInfo, IsXenolith = nb.IsXenolith, SpDiseaseClass = binding.SpDiseaseClass };
                }
            }
            if (mem.ReadU64(binding.SpDisease + SpDiseaseData) != binding.DiseaseData) return false;
            int type = mem.ReadI32(binding.DiseaseData + DataDiseaseType);
            if (type < 0 || type > XenolithDiseaseType) return false;
            int stage = mem.ReadI32(binding.SpDisease + SpXenolithResearchStage);
            if (stage < 0 || stage > 3) return false;
            if (binding.PlayerInfo != 0 && mem.ReadU64(binding.PlayerInfo + PlayerInfoDiseaseOffset) != binding.SpDisease) return false;
            return true;
        }
        catch { return false; }
    }
}