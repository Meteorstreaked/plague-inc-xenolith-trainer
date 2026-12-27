using PlagueTrainer.Models;

namespace PlagueTrainer.Services;

/// <summary>
/// 修改器后端契约：UI 只通过该接口读取快照 / 下发命令，不包含任何 P/Invoke 或进程内存操作。
/// 接入真实后端：在 <see cref="BackendFactory.Create"/> 中返回你的实现即可，ViewModel 与 XAML 均无需改动。
/// </summary>
public interface ITrainerBackend : IAsyncDisposable
{
    /// <summary>显示在「设置 · 关于」中的后端名称，例如 "Sample · 演示数据"。</summary>
    string DisplayName { get; }

    /// <summary>最近一次连接/读取后是否已附着到游戏进程。</summary>
    bool IsConnected { get; }

    /// <summary>尝试附着游戏进程并完成必要的定位。真实实现应幂等。</summary>
    Task<BackendResult> ConnectAsync(CancellationToken ct = default);

    /// <summary>
    /// 读取一次完整快照（UI 每 500ms 调用一次）。
    /// 读不到游戏时不要抛异常：返回 <see cref="TrainerSnapshot.Disconnected"/> 或 IsConnected=false 的快照即可。
    /// 若字段暂时无法定位，可返回原值/0，并在 ErrorMessage 中说明。
    /// </summary>
    Task<TrainerSnapshot> ReadStateAsync(CancellationToken ct = default);

    /// <summary>
    /// 执行写值 / 锁定 / 解锁补丁命令。若该字段被锁定，SetValueCommand 应同时更新锁定目标；
    /// SetLockCommand(true) 后后端需保持该字段为 Value（例如 200–500ms 回写一次）。
    /// 成功时建议在 Snapshot 里带回最新状态，UI 会立即回显。
    /// </summary>
    Task<BackendResult> ExecuteAsync(TrainerCommand command, CancellationToken ct = default);
}
