#nullable enable
using System.Diagnostics;
using PlagueTrainer.Memory;
using PlagueTrainer.Models;

namespace PlagueTrainer.Services;

/// <summary>
/// Real backend for Plague Inc Evolved 1.24.0.9 (Unity/Mono, x64).
/// One process only: owns one game handle, a handful of offsets, and the optional unlock patches.
/// No hooks, no driver, no background child process. Dispose closes the handle and restores patches.
/// </summary>
public sealed class RealTrainerBackend : ITrainerBackend
{
    private readonly object _gate = new();
    private ProcessMemory? _mem;
    private GameBinding? _binding;
    private UnlockManager? _unlock;
    private readonly Dictionary<TrainerField, double> _locks = new();
    private DateTimeOffset _sessionStart;
    private DateTimeOffset _lastAttempt = DateTimeOffset.MinValue;
    private DateTimeOffset _lastMenuResolveAttempt = DateTimeOffset.MinValue;
    private ulong _cachedPlayerInfo;
    private long _startTicks;
    private bool _disposed;

    public string DisplayName => "真实后端 · Unity/Mono 内存引擎";
    public bool IsConnected { get { lock (_gate) return _mem != null; } }

    private const int CacheVersion = 1;
    private static string CachePath => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PlagueTrainer", "address-cache.txt");

    private static void SaveCache(int pid, long startTicks, GameBinding b)
    {
        try
        {
            if (b.PlayerInfo == 0) return;
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(CachePath)!);
            System.IO.File.WriteAllText(CachePath, $"v{CacheVersion} {pid} {startTicks} {b.SpDisease:x} {b.DiseaseData:x} {b.PlayerInfo:x}");
        }
        catch { }
    }

    /// <summary>
    /// Fast path from a previous successful resolve in this same game process.
    /// It follows CPlayerInfoSteam.disease (+0x20): when that field is null the game is in a menu
    /// (current match is NOT active), so we return "menu" immediately without any memory scan.
    /// </summary>
    private static bool TryCachedBinding(ProcessMemory mem, int pid, long startTicks, out GameBinding? binding, out bool menu, out ulong cachedPi)
    {
        binding = null; menu = false; cachedPi = 0;
        try
        {
            if (!System.IO.File.Exists(CachePath)) return false;
            var parts = System.IO.File.ReadAllText(CachePath).Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 6 || parts[0] != "v" + CacheVersion) return false;
            if (int.Parse(parts[1]) != pid) return false;
            if (long.Parse(parts[2]) != startTicks) return false;
            ulong csp = ulong.Parse(parts[3], System.Globalization.NumberStyles.HexNumber);
            ulong cdata = ulong.Parse(parts[4], System.Globalization.NumberStyles.HexNumber);
            ulong cpi = ulong.Parse(parts[5], System.Globalization.NumberStyles.HexNumber);
            if (cpi == 0) return false;
            cachedPi = cpi;

            ulong cur = mem.ReadU64(cpi + 0x20);
            if (cur == 0) { menu = true; return false; }
            if (cur != csp)
            {
                if (!TrainerLocator.TryBind(mem, cur, true, out var nb)) return false;
                binding = new GameBinding { SpDisease = cur, DiseaseData = nb.DiseaseData, PlayerInfo = cpi, IsXenolith = nb.IsXenolith };
                return true;
            }
            if (mem.ReadU64(csp + 0x7a8) != cdata) return false;
            if (!TrainerLocator.TryBind(mem, csp, true, out var sb)) return false;
            binding = new GameBinding { SpDisease = csp, DiseaseData = cdata, PlayerInfo = cpi, IsXenolith = sb.IsXenolith };
            return true;
        }
        catch { return false; }
    }

    private static long GetProcessStartTicks(int pid)
    {
        try { using var p = Process.GetProcessById(pid); return p.StartTime.ToUniversalTime().Ticks; }
        catch { return 0; }
    }

    private static int? FindGamePid()
    {
        try
        {
            var ps = Process.GetProcessesByName("PlagueIncEvolved");
            foreach (var p in ps)
            {
                try { if (!p.HasExited) return p.Id; } catch { }
                finally { p.Dispose(); }
            }
        }
        catch { }
        return null;
    }

    private static (ProcessMemory? mem, GameBinding? bind, string? error, ulong cachedPi) Attach(int pid, long startTicks)
    {
        ProcessMemory? mem = null;
        try
        {
            mem = new ProcessMemory(pid);
            if (TryCachedBinding(mem, pid, startTicks, out var cached, out var menu, out ulong cpi) && cached != null)
            {
                BackendLog.Write("cache hit pid=" + pid + " sp=0x" + cached.SpDisease.ToString("X"));
                SaveCache(pid, startTicks, cached);
                return (mem, cached, null, cpi);
            }
            if (menu)
            {
                BackendLog.Write("cache says menu (disease==null); attached in menu mode");
                return (mem, null, null, cpi);
            }
            if (TrainerLocator.TryResolve(mem, out var b, out var err) && b != null)
            {
                SaveCache(pid, startTicks, b);
                return (mem, b, null, 0);
            }
            // No active match (main menu / gene selection / loading): stay attached so that unlock patches work.
            BackendLog.Write("no active match; attached in menu/standby mode: " + (err ?? ""));
            return (mem, null, null, cpi);
        }
        catch (Exception ex)
        {
            try { mem?.Dispose(); } catch { }
            return (null, null, ex.Message, 0);
        }
    }

    public async Task<BackendResult> ConnectAsync(CancellationToken ct = default)
    {
        BackendLog.Write("ConnectAsync start");
        lock (_gate)
        {
            if (_mem != null)
                return BackendResult.Ok("已连接", BuildSnapshotLocked());
        }
        var pid = FindGamePid();
        BackendLog.Write("FindGamePid => " + (pid?.ToString() ?? "null"));
        if (pid is null) return BackendResult.Fail("未检测到瘟疫公司进程 PlagueIncEvolved.exe");
        lock (_gate) _lastAttempt = DateTimeOffset.UtcNow;
        long startTicks = GetProcessStartTicks(pid.Value);
        var attach = await Task.Run(() => Attach(pid.Value, startTicks), ct).ConfigureAwait(false);
        BackendLog.Write("Attach result: mem=" + (attach.mem != null) + " bind=" + (attach.bind != null) + " err=" + (attach.error ?? ""));
        if (attach.mem == null)
            return BackendResult.Fail(attach.error ?? "无法打开瘟疫公司进程");

        lock (_gate)
        {
            if (_disposed) { attach.mem.Dispose(); return BackendResult.Fail("修改器已关闭"); }
            if (_mem != null) { attach.mem.Dispose(); return BackendResult.Ok("已连接", BuildSnapshotLocked()); }
            _mem = attach.mem; _binding = attach.bind; _unlock = new UnlockManager(_mem);
            _sessionStart = DateTimeOffset.Now; _cachedPlayerInfo = attach.cachedPi; _startTicks = startTicks;
            if (_binding != null) { try { ApplyLocksLocked(); } catch { } }
            var snap = BuildSnapshotLocked();
            if (_binding != null)
                BackendLog.Write("Connected pid=" + pid + " sp=0x" + _binding.SpDisease.ToString("X") + " data=0x" + _binding.DiseaseData.ToString("X") + " playerinfo=0x" + _binding.PlayerInfo.ToString("X") + " xeno=" + _binding.IsXenolith + " evo=" + snap.XnaPoints + " stage=" + snap.ResearchStage);
            else
                BackendLog.Write("Connected-MENU pid=" + pid + " (unlock available, numeric fields wait for a match)");
            return BackendResult.Ok("已连接 · PID " + pid.Value + " · " + (_binding == null ? "主菜单 / 准备界面（解锁可用）" : _binding.IsXenolith ? "异星晶" : "普通病原体"), snap);
        }
    }

    public async Task<TrainerSnapshot> ReadStateAsync(CancellationToken ct = default)
    {
        if (_disposed) return TrainerSnapshot.Disconnected("修改器已关闭");
        bool tryConnect = false, menuResolve = false;
        TrainerSnapshot? snap = null;
        lock (_gate)
        {
            if (_mem != null)
            {
                if (_binding != null)
                {
                    bool movedToMenu = false;
                    try
                    {
                        if (_binding.PlayerInfo != 0 && _mem.ReadU64(_binding.PlayerInfo + 0x20) == 0)
                            movedToMenu = true;
                        if (movedToMenu)
                        {
                            _binding = null; // game returned to menu: stay attached, unlock remains available
                            snap = BuildSnapshotLocked();
                        }
                        else
                        {
                            var b = _binding;
                            if (TrainerLocator.RefreshBinding(_mem, ref b))
                            {
                                _binding = b;
                                ApplyLocksLocked();
                                snap = BuildSnapshotLocked();
                            }
                        }
                    }
                    catch { snap = null; }

                    if (snap == null && _binding != null)
                    {
                        BackendLog.Write("Binding invalidated -> disconnect");
                        try { _unlock?.RestoreAll(); } catch { }
                        try { _mem.Dispose(); } catch { }
                        _mem = null; _binding = null; _unlock = null; _cachedPlayerInfo = 0;
                        snap = TrainerSnapshot.Disconnected("游戏连接已断开，等待重新连接…");
                    }
                }
                else
                {
                    // Menu / preparation screen: numeric fields wait for a match, unlock patches are usable.
                    if (_cachedPlayerInfo != 0)
                    {
                        try
                        {
                            ulong cur = _mem.ReadU64(_cachedPlayerInfo + 0x20);
                            if (cur != 0 && TrainerLocator.TryBind(_mem, cur, true, out var nb))
                            {
                                _binding = new GameBinding { SpDisease = cur, DiseaseData = nb.DiseaseData, PlayerInfo = _cachedPlayerInfo, IsXenolith = nb.IsXenolith };
                                SaveCache(_mem.Pid, _startTicks, _binding);
                                BackendLog.Write("menu -> active via cached PlayerInfo: sp=0x" + cur.ToString("X"));
                            }
                        }
                        catch { }
                    }
                    if (_binding != null)
                    {
                        try { ApplyLocksLocked(); } catch { }
                        snap = BuildSnapshotLocked();
                    }
                    else
                    {
                        snap = BuildSnapshotLocked();
                        if (_cachedPlayerInfo == 0 && (DateTimeOffset.UtcNow - _lastMenuResolveAttempt).TotalSeconds >= 5)
                        {
                            menuResolve = true;
                            _lastMenuResolveAttempt = DateTimeOffset.UtcNow;
                        }
                    }
                }
            }
            else
            {
                var now = DateTimeOffset.UtcNow;
                if ((now - _lastAttempt).TotalSeconds >= 5 && FindGamePid() != null) tryConnect = true;
                if (!tryConnect) snap = TrainerSnapshot.Disconnected("等待瘟疫公司进程…");
            }
        }

        if (tryConnect)
        {
            var r = await ConnectAsync(ct).ConfigureAwait(false);
            if (r.Success && r.Snapshot != null) return r.Snapshot;
            return TrainerSnapshot.Disconnected(r.Message);
        }

        if (menuResolve)
        {
            GameBinding? found = null; string? err = null;
            await Task.Run(() =>
            {
                try
                {
                    var m = _mem; if (m == null) return;
                    if (TrainerLocator.TryResolve(m, out var b, out var e) && b != null) found = b; else err = e;
                }
                catch (Exception ex) { err = ex.Message; }
            }, ct).ConfigureAwait(false);
            if (found != null)
            {
                lock (_gate)
                {
                    if (!_disposed && _mem != null && _binding == null)
                    {
                        _binding = found;
                        if (found.PlayerInfo != 0) { _cachedPlayerInfo = found.PlayerInfo; SaveCache(_mem.Pid, _startTicks, found); }
                        BackendLog.Write("menu auto-resolve -> active sp=0x" + found.SpDisease.ToString("X"));
                        try { ApplyLocksLocked(); } catch { }
                        snap = BuildSnapshotLocked();
                    }
                }
            }
            else BackendLog.Write("menu auto-resolve found no active match: " + (err ?? ""));
        }
        return snap ?? TrainerSnapshot.Disconnected();
    }

    public Task<BackendResult> ExecuteAsync(TrainerCommand command, CancellationToken ct = default)
        => Task.Run(() => ExecuteCore(command), ct);

    private BackendResult ExecuteCore(TrainerCommand command)
    {
        lock (_gate)
        {
            if (_mem == null || _unlock == null)
                return BackendResult.Fail("未连接到游戏进程，无法写入");
            try
            {
                switch (command)
                {
                    case SetValueCommand sv:
                    {
                        if (_binding == null) return BackendResult.Fail("当前不在对局中，数值修改请先进入一局游戏；解锁补丁可随时使用");
                        var v = TrainerFieldMeta.Clamp(sv.Field, sv.Value);
                        ApplyFieldLocked(sv.Field, v);
                        if (_locks.ContainsKey(sv.Field)) _locks[sv.Field] = v;
                        return BackendResult.Ok("已写入 " + TrainerFieldMeta.DisplayName(sv.Field) + " = " + Format(v, sv.Field), BuildSnapshotLocked());
                    }
                    case SetLockCommand sl:
                    {
                        var v = TrainerFieldMeta.Clamp(sl.Field, sl.Value);
                        if (sl.Locked)
                        {
                            if (_binding == null) return BackendResult.Fail("当前不在对局中，无法锁定数值；解锁补丁可随时使用");
                            _locks[sl.Field] = v;
                            ApplyFieldLocked(sl.Field, v);
                            return BackendResult.Ok("已锁定 " + TrainerFieldMeta.DisplayName(sl.Field) + " = " + Format(v, sl.Field), BuildSnapshotLocked());
                        }
                        _locks.Remove(sl.Field);
                        return BackendResult.Ok("已解除锁定 " + TrainerFieldMeta.DisplayName(sl.Field), BuildSnapshotLocked());
                    }
                    case SetUnlockCommand su:
                    {
                        string msg = su.Unlocked ? _unlock.Enable(su.Kind) : _unlock.Disable(su.Kind);
                        return BackendResult.Ok(msg, BuildSnapshotLocked());
                    }
                    default:
                        return BackendResult.Fail("未知命令");
                }
            }
            catch (Exception ex)
            {
                BackendLog.Write("ExecuteCore error: " + ex.Message);
                return BackendResult.Fail(ex.Message);
            }
        }
    }

    private static string Format(double v, TrainerField f)
        => f is TrainerField.CureProgress or TrainerField.XenolithInvestigating or TrainerField.XenolithDeployment or TrainerField.CrystalTerrainWeightedAvg
            ? v.ToString("0.#") + "%"
            : Math.Abs(v - Math.Round(v)) < 0.01 ? v.ToString("0") : v.ToString("0.#");

    private void ApplyLocksLocked()
    {
        if (_locks.Count == 0) return;
        foreach (var kv in _locks) ApplyFieldLocked(kv.Key, kv.Value);
    }

    private void ApplyFieldLocked(TrainerField field, double value)
    {
        var m = _mem!; var b = _binding!;
        switch (field)
        {
            case TrainerField.DnaPoints:
            case TrainerField.XnaPoints:
                m.WriteI32(b.DiseaseData + TrainerLocator.DataEvoPoints, (int)Math.Round(value));
                break;
            case TrainerField.Infectivity:
                m.WriteF32(b.DiseaseData + TrainerLocator.DataInfectiousness, (float)value);
                m.WriteF32(b.DiseaseData + TrainerLocator.DataInfectiousnessMax, (float)value);
                break;
            case TrainerField.Severity:
                m.WriteF32(b.DiseaseData + TrainerLocator.DataSeverity, (float)value);
                m.WriteF32(b.DiseaseData + TrainerLocator.DataSeverityMax, (float)value);
                break;
            case TrainerField.Lethality:
                m.WriteF32(b.DiseaseData + TrainerLocator.DataLethality, (float)value);
                m.WriteF32(b.DiseaseData + TrainerLocator.DataLethalityMax, (float)value);
                break;
            case TrainerField.CureProgress:
            {
                float frac = (float)Math.Clamp(value / 100.0, 0.0, 1.0);
                float need = m.ReadF32(b.DiseaseData + TrainerLocator.DataCureRequirements);
                if (float.IsFinite(need) && need > 0)
                    m.WriteF32(b.DiseaseData + TrainerLocator.DataGlobalCureResearch, frac * need);
                m.WriteF32(b.DiseaseData + TrainerLocator.DataCureProgress, frac);
                break;
            }
            case TrainerField.XenolithInvestigating:
                m.WriteF32(b.SpDisease + TrainerLocator.SpXenolithInvestigating, (float)Math.Clamp(value / 100.0, 0.0, 1.0));
                break;
            case TrainerField.XenolithDeployment:
                m.WriteF32(b.SpDisease + TrainerLocator.SpXenolithDeployment, (float)Math.Clamp(value / 100.0, 0.0, 1.0));
                break;
            case TrainerField.ResearchStage:
                m.WriteI32(b.SpDisease + TrainerLocator.SpXenolithResearchStage, (int)Math.Clamp(Math.Round(value), 0, 3));
                break;
            case TrainerField.CrystalTerrainWeightedAvg:
                m.WriteF32(b.SpDisease + TrainerLocator.SpCrystalTerrainWeightedAvg, (float)Math.Clamp(value / 100.0, 0.0, 1.0));
                break;
        }
    }

    private TrainerSnapshot BuildSnapshotLocked()
    {
        var m = _mem!;
        if (_binding == null)
        {
            return new TrainerSnapshot
            {
                IsConnected = true,
                ProcessName = "PlagueIncEvolved.exe",
                ProcessId = m.Pid,
                GameVersion = "1.24.0.9",
                Mode = GameMode.Normal,
                ScenarioName = "主菜单 / 准备界面",
                MatchState = "等待进入对局 · 解锁可用",
                SessionStartedAt = _sessionStart,
                AllDiseasesUnlocked = _unlock?.IsApplied(UnlockKind.Diseases) ?? false,
                AllScenariosUnlocked = _unlock?.IsApplied(UnlockKind.Scenarios) ?? false,
                AllGenesUnlocked = _unlock?.IsApplied(UnlockKind.Genes) ?? false,
                ErrorMessage = null,
                LockedFields = _locks.Keys.ToArray()
            };
        }
        var b = _binding;
        try
        {
            int evo = m.ReadI32(b.DiseaseData + TrainerLocator.DataEvoPoints);
            double inf = m.ReadF32(b.DiseaseData + TrainerLocator.DataInfectiousness);
            double sev = m.ReadF32(b.DiseaseData + TrainerLocator.DataSeverity);
            double let = m.ReadF32(b.DiseaseData + TrainerLocator.DataLethality);
            double cure = Pct(m.ReadF32(b.DiseaseData + TrainerLocator.DataCureProgress));
            double inv = Pct(m.ReadF32(b.SpDisease + TrainerLocator.SpXenolithInvestigating));
            double cta = Pct(m.ReadF32(b.SpDisease + TrainerLocator.SpCrystalTerrainWeightedAvg));
            double dep = Pct(m.ReadF32(b.SpDisease + TrainerLocator.SpXenolithDeployment));
            int stage = m.ReadI32(b.SpDisease + TrainerLocator.SpXenolithResearchStage);
            return new TrainerSnapshot
            {
                IsConnected = true,
                ProcessName = "PlagueIncEvolved.exe",
                ProcessId = m.Pid,
                GameVersion = "1.24.0.9",
                Mode = b.IsXenolith ? GameMode.Xenolith : GameMode.Normal,
                ScenarioName = b.IsXenolith ? "异星晶 · 标准模式" : "经典模式 · 普通病原体",
                MatchState = "对局进行中",
                SessionStartedAt = _sessionStart,
                DnaPoints = evo,
                XnaPoints = evo,
                Infectivity = Math.Round(inf, 1),
                Severity = Math.Round(sev, 1),
                Lethality = Math.Round(let, 1),
                CureProgress = Math.Round(cure, 1),
                XenolithInvestigating = Math.Round(inv, 1),
                XenolithDeployment = Math.Round(dep, 1),
                CrystalTerrainWeightedAvg = Math.Round(cta, 1),
                ResearchStage = Math.Clamp(stage, 0, 3),
                ResearchStageMax = 3,
                AllDiseasesUnlocked = _unlock?.IsApplied(UnlockKind.Diseases) ?? false,
                AllScenariosUnlocked = _unlock?.IsApplied(UnlockKind.Scenarios) ?? false,
                AllGenesUnlocked = _unlock?.IsApplied(UnlockKind.Genes) ?? false,
                ErrorMessage = null,
                LockedFields = _locks.Keys.ToArray()
            };
        }
        catch (Exception ex)
        {
            return TrainerSnapshot.Disconnected("读取游戏内存失败: " + ex.Message);
        }
    }

    private static double Pct(float v01)
        => double.IsFinite(v01) ? Math.Clamp(v01 * 100.0, 0.0, 100.0) : 0.0;

    public ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            if (_disposed) return ValueTask.CompletedTask;
            _disposed = true;
            try { _unlock?.RestoreAll(); } catch { }
            try { _mem?.Dispose(); } catch { }
            _unlock = null; _mem = null; _binding = null; _locks.Clear();
        }
        return ValueTask.CompletedTask;
    }
}
