namespace PcRemote.Agent.Pairing;

public static class QrLayout
{
    public const int DefaultModuleSize = 10;
    public const int MinModuleSize = 4;

    public static Point FitToWorkArea(Rectangle workArea, Size size) => new(
        workArea.Left + Math.Max(0, (workArea.Width - size.Width) / 2),
        workArea.Top + Math.Max(0, (workArea.Height - size.Height) / 2));

    public static int ModuleSize(int availableHeight, int modules) =>
        Math.Clamp(availableHeight / Math.Max(1, modules), MinModuleSize, DefaultModuleSize);
}
