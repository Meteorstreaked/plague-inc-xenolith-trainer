using System.Windows.Media;

namespace PlagueTrainer.Controls;

/// <summary>24×24 线性图标（Stroke 使用，圆头圆角）；Logo / 星芒为填充路径。</summary>
public static class IconGeometries
{
    public static readonly Geometry Overview = Geometry.Parse("M4,4 H10 V10 H4 Z M14,4 H20 V10 H14 Z M4,14 H10 V20 H4 Z M14,14 H20 V20 H14 Z");
    public static readonly Geometry Sliders = Geometry.Parse("M4,7 H6 M10,7 H20 M4,12 H13 M17,12 H20 M4,17 H8 M12,17 H20 M8,5 A2,2 0 1 0 8,9 A2,2 0 1 0 8,5 Z M15,10 A2,2 0 1 0 15,14 A2,2 0 1 0 15,10 Z M10,15 A2,2 0 1 0 10,19 A2,2 0 1 0 10,15 Z");
    public static readonly Geometry Crystal = Geometry.Parse("M12,2.5 L20,9 L12,21.5 L4,9 Z M4,9 H20 M9,2.5 L8,9 L12,21.5 M15,2.5 L16,9 L12,21.5");
    public static readonly Geometry LockOpen = Geometry.Parse("M7,11 V8 A5,5 0 0 1 17,8 V11 M5,11 H19 V21 H5 Z M12,15 V17.5");
    public static readonly Geometry Gear = Geometry.Parse("M12,8.5 A3.5,3.5 0 1 0 12,15.5 A3.5,3.5 0 1 0 12,8.5 Z M12,2.5 V5 M12,19 V21.5 M2.5,12 H5 M19,12 H21.5 M5.3,5.3 L7,7 M17,17 L18.7,18.7 M18.7,5.3 L17,7 M7,17 L5.3,18.7");
    public static readonly Geometry Sparkle = Geometry.Parse("M12,1.8 L14.5,9.5 L22.2,12 L14.5,14.5 L12,22.2 L9.5,14.5 L1.8,12 L9.5,9.5 Z");
    public static readonly Geometry SparkleSmall = Geometry.Parse("M10,2 L11.7,8.3 L18,10 L11.7,11.7 L10,18 L8.3,11.7 L2,10 L8.3,8.3 Z M18.5,14.5 L19.4,17.1 L22,18 L19.4,18.9 L18.5,21.5 L17.6,18.9 L15,18 L17.6,17.1 Z");
    public static readonly Geometry Bolt = Geometry.Parse("M13,2 L4,14 H11 L10,22 L20,10 H13 Z");
    public static readonly Geometry Shield = Geometry.Parse("M12,2.5 L20,6 V12 C20,17 16.5,20.5 12,22 C7.5,20.5 4,17 4,12 V6 Z M9,12 L11.2,14.2 L15.5,9.8");
    public static readonly Geometry Plus = Geometry.Parse("M12,5 V19 M5,12 H19");
    public static readonly Geometry Minus = Geometry.Parse("M5,12 H19");
    public static readonly Geometry Close = Geometry.Parse("M6,6 L18,18 M18,6 L6,18");
    public static readonly Geometry Minimize = Geometry.Parse("M6,12 H18");
    public static readonly Geometry Check = Geometry.Parse("M5,12.5 L10,17.5 L19,7.5");
    public static readonly Geometry ChevronRight = Geometry.Parse("M9,6 L15,12 L9,18");
    public static readonly Geometry Clock = Geometry.Parse("M12,3 A9,9 0 1 0 12,21 A9,9 0 1 0 12,3 Z M12,7 V12 L15.5,14");
    public static readonly Geometry Volume = Geometry.Parse("M4,9 H8 L13,5 V19 L8,15 H4 Z M16,9 C17.5,10.5 17.5,13.5 16,15 M18.5,6.5 C21.5,9.5 21.5,14.5 18.5,17.5");
    public static readonly Geometry Motion = Geometry.Parse("M11,3 L12.8,8.2 L18,10 L12.8,11.8 L11,17 L9.2,11.8 L4,10 L9.2,8.2 Z M18,15 L18.9,17.1 L21,18 L18.9,18.9 L18,21 L17.1,18.9 L15,18 L17.1,17.1 Z");
    public static readonly Geometry Info = Geometry.Parse("M12,3 A9,9 0 1 0 12,21 A9,9 0 1 0 12,3 Z M12,11 V16 M12,7.6 V7.8");
    public static readonly Geometry Alert = Geometry.Parse("M12,3 L22,20 H2 Z M12,10 V14 M12,16.6 V16.8");
    public static readonly Geometry ArrowRight = Geometry.Parse("M5,12 H19 M13,6 L19,12 L13,18");
    public static readonly Geometry Stack = Geometry.Parse("M12,3 L21,8 L12,13 L3,8 Z M3,12 L12,17 L21,12 M3,16 L12,21 L21,16");
    public static readonly Geometry Pin = Geometry.Parse("M12,21 C12,21 19,14.5 19,9 A7,7 0 1 0 5,9 C5,14.5 12,21 12,21 Z M12,9.5 A2,2 0 1 0 12,9.51 Z");
    public static readonly Geometry ShieldCheck = Geometry.Parse("M12,2.5 L20,6 V12 C20,17 16.5,20.5 12,22 C7.5,20.5 4,17 4,12 V6 Z M9,12 L11.2,14.2 L15.5,9.8");
    public static readonly Geometry Virus = Geometry.Parse("M12,8 A4,4 0 1 0 12,16 A4,4 0 1 0 12,8 Z M12,4 V7 M12,17 V20 M4,12 H7 M17,12 H20 M6.3,6.3 L8.4,8.4 M15.6,15.6 L17.7,17.7 M17.7,6.3 L15.6,8.4 M8.4,15.6 L6.3,17.7");
    public static readonly Geometry Globe = Geometry.Parse("M3,12 A9,9 0 1 0 21,12 A9,9 0 1 0 3,12 Z M3,12 H21 M12,3 C15,6 15,18 12,21 M12,3 C9,6 9,18 12,21");
    public static readonly Geometry Dna = Geometry.Parse("M7,3 C7,8 17,8 17,12 C17,16 7,16 7,21 M17,3 C17,8 7,8 7,12 C7,16 17,16 17,21 M8,6 H16 M8,18 H16 M9.5,9 H14.5 M9.5,15 H14.5");
}
