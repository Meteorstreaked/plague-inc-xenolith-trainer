namespace PlagueTrainer.Services;

/// <summary>全局动效开关：设置页「减少动效」会写入这里，页面转场与数字滚动会读取它。</summary>
public static class Motion
{
    public static bool ReduceMotion { get; set; }
}
