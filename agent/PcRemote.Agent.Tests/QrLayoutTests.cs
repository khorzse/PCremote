using System.Drawing;
using PcRemote.Agent.Pairing;

namespace PcRemote.Agent.Tests;

public sealed class QrLayoutTests
{
    private static readonly Rectangle FullHd = new(0, 0, 1920, 1032);

    [Fact]
    public void Fits_IsCentered()
    {
        Assert.Equal(new Point(660, 116), QrLayout.FitToWorkArea(FullHd, new Size(600, 800)));
    }

    [Fact]
    public void TallerThanWorkArea_TopAlignedNotNegative()
    {
        Assert.Equal(new Point(660, 0), QrLayout.FitToWorkArea(FullHd, new Size(600, 1200)));
    }

    [Fact]
    public void SecondMonitorOffset_IsRespected()
    {
        var left = new Rectangle(-1366, 40, 1366, 728);
        Assert.Equal(new Point(-1366 + 383, 40 + 14), QrLayout.FitToWorkArea(left, new Size(600, 700)));
    }

    [Fact]
    public void ModuleSize_DefaultWhenItFits()
    {
        Assert.Equal(QrLayout.DefaultModuleSize, QrLayout.ModuleSize(availableHeight: 900, modules: 61));
    }

    [Fact]
    public void ModuleSize_ShrinksToFit()
    {
        Assert.Equal(8, QrLayout.ModuleSize(availableHeight: 500, modules: 61));
    }

    [Fact]
    public void ModuleSize_NeverBelowMinimum()
    {
        Assert.Equal(QrLayout.MinModuleSize, QrLayout.ModuleSize(availableHeight: 100, modules: 61));
        Assert.Equal(QrLayout.MinModuleSize, QrLayout.ModuleSize(availableHeight: -50, modules: 61));
    }
}
