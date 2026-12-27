using PlagueTrainer.Models;

namespace PlagueTrainer.Services;

/// <summary>
/// 演示用内存后端：维护一份样例状态并模拟 500ms 的缓慢漂移（解药进度）。
/// 用于在没有游戏进程时开发 / 截图 / 自测；真实后端可完全替换它。
/// </summary>
public sealed class SampleTrainerBackend : ITrainerBackend
{
    private TrainerSnapshot _state;
    private readonly Dictionary<TrainerField, double> _locks = new();
    private readonly bool _simulateDrift;
    private bool _connected = true;

    public string DisplayName => "SampleTrainerBackend · 演示数据";
    public bool IsConnected => _connected;
    public bool SimulateDrift => _simulateDrift;

    public SampleTrainerBackend(bool simulateDrift = true)
    {
        _simulateDrift = simulateDrift;
        var started = DateTimeOffset.Now.AddMinutes(-42).AddSeconds(-17);
        _state = new TrainerSnapshot
        {
            IsConnected = true,
            ProcessName = "PlagueIncEvolved.exe",
            ProcessId = 4820,
            GameVersion = "1.24.0.9",
            Mode = GameMode.Xenolith,
            ScenarioName = "异星晶 · 标准模式",
            MatchState = "对局进行中",
            SessionStartedAt = started,
            DnaPoints = 12450,
            Infectivity = 92,
            Severity = 48,
            Lethality = 17,
            CureProgress = 32,
            XnaPoints = 3280,
            XenolithInvestigating = 68,
            ResearchStage = 3,
            ResearchStageMax = 5,
            XenolithDeployment = 40,
            CrystalTerrainWeightedAvg = 55,
            AllDiseasesUnlocked = true,
            AllScenariosUnlocked = false,
            AllGenesUnlocked = true,
        };

        // 样例初始锁定：传染性 / 严重性 / 解药进度 / 调查进度 / 异星化进度（共 5 项）
        _locks[TrainerField.Infectivity] = _state.Infectivity;
        _locks[TrainerField.Severity] = _state.Severity;
        _locks[TrainerField.CureProgress] = _state.CureProgress;
        _locks[TrainerField.XenolithInvestigating] = _state.XenolithInvestigating;
        _locks[TrainerField.CrystalTerrainWeightedAvg] = _state.CrystalTerrainWeightedAvg;
    }

    public async Task<BackendResult> ConnectAsync(CancellationToken ct = default)
    {
        await Task.Delay(60, ct).ConfigureAwait(true);
        _connected = true;
        _state = _state with { IsConnected = true, ErrorMessage = null };
        return BackendResult.Ok($"已连接 · {_state.ProcessName} (PID {_state.ProcessId})", Snapshot());
    }

    public async Task<TrainerSnapshot> ReadStateAsync(CancellationToken ct = default)
    {
        await Task.Delay(6, ct).ConfigureAwait(true);
        if (!_connected) return _state with { IsConnected = false, ErrorMessage = "未检测到瘟疫公司进程" };

        if (_simulateDrift)
        {
            // 解药进度缓慢上涨（约 0.5%/秒）；锁定后会被后端持续压回目标值。
            if (!_locks.ContainsKey(TrainerField.CureProgress) && _state.CureProgress < 100)
                _state = _state with { CureProgress = Math.Round(Math.Min(100, _state.CureProgress + 0.25), 1) };
        }

        foreach (var (field, target) in _locks)
            _state = TrainerFieldMeta.Write(_state, field, target);

        return Snapshot() with { ErrorMessage = null };
    }

    private TrainerSnapshot Snapshot() => _state with { IsConnected = _connected, LockedFields = _locks.Keys.ToArray() };

    public async Task<BackendResult> ExecuteAsync(TrainerCommand command, CancellationToken ct = default)
    {
        await Task.Delay(24, ct).ConfigureAwait(true);
        if (!_connected) return BackendResult.Fail("未连接到游戏进程，无法写入");

        switch (command)
        {
            case SetValueCommand setValue:
            {
                var value = TrainerFieldMeta.Clamp(setValue.Field, setValue.Value);
                _state = TrainerFieldMeta.Write(_state, setValue.Field, value);
                if (_locks.ContainsKey(setValue.Field)) _locks[setValue.Field] = value;
                return BackendResult.Ok($"已写入 {TrainerFieldMeta.DisplayName(setValue.Field)} = {value:0.#}", Snapshot());
            }
            case SetLockCommand setLock:
            {
                var value = TrainerFieldMeta.Clamp(setLock.Field, setLock.Value);
                if (setLock.Locked)
                {
                    _state = TrainerFieldMeta.Write(_state, setLock.Field, value);
                    _locks[setLock.Field] = value;
                    return BackendResult.Ok($"已锁定 {TrainerFieldMeta.DisplayName(setLock.Field)} = {value:0.#}", Snapshot());
                }
                _locks.Remove(setLock.Field);
                return BackendResult.Ok($"已解除锁定 {TrainerFieldMeta.DisplayName(setLock.Field)}", Snapshot());
            }
            case SetUnlockCommand setUnlock:
            {
                _state = setUnlock.Kind switch
                {
                    UnlockKind.Diseases => _state with { AllDiseasesUnlocked = setUnlock.Unlocked },
                    UnlockKind.Scenarios => _state with { AllScenariosUnlocked = setUnlock.Unlocked },
                    UnlockKind.Genes => _state with { AllGenesUnlocked = setUnlock.Unlocked },
                    _ => _state,
                };
                return BackendResult.Ok(setUnlock.Unlocked ? "解锁补丁已开启" : "已恢复默认解锁状态", Snapshot());
            }
            default:
                return BackendResult.Fail("未知命令");
        }
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}