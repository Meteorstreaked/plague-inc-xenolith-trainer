namespace PlagueTrainer.Services;

/// <summary>
/// ★ 真实后端注入点 ★
/// lead 的后端（内存读写 / getter 补丁）就绪后，只需把这里替换为对应 ITrainerBackend 实现，
/// 或把 new SampleTrainerBackend(...) 换成自己的构造（也可在此接入 DI / 配置）。
/// UI 层（Views / ViewModels）不依赖任何具体后端类型或内存地址。
/// </summary>
public static class BackendFactory
{
    public static ITrainerBackend Create(bool simulateDrift = true)
    {
        // 真实后端：Unity/Mono 内存读写 + 解锁 AOB 补丁。SampleTrainerBackend 仍保留供自测/离线演示。
        return new RealTrainerBackend();
    }
}
