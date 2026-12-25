using System.Drawing;
using PcRemote.Agent.Commands;

namespace PcRemote.Agent.Tests;

public class InputInjectorTests
{
    private static readonly Rectangle FullHd = new(0, 0, 1920, 1080);

    private static int Back(int n, int origin, int size) => (int)((long)n * size / 65536) + origin;

    [Fact]
    public void TopLeftCorner_IsZero()
    {
        Assert.Equal((0, 0), InputInjector.ToAbsolute(0, 0, 0, 0, FullHd));
    }

    [Fact]
    public void Move_IsClampedToDesktop()
    {
        var far = InputInjector.ToAbsolute(1900, 1000, 500, 500, FullHd);
        var corner = InputInjector.ToAbsolute(1919, 1079, 0, 0, FullHd);
        Assert.Equal(corner, far);
        Assert.Equal((0, 0), InputInjector.ToAbsolute(10, 10, -500, -500, FullHd));
    }

    [Fact]
    public void HugeDelta_DoesNotOverflow()
    {
        var (x, y) = InputInjector.ToAbsolute(1000, 500, int.MaxValue, int.MinValue, FullHd);
        Assert.Equal(1919, Back(x, 0, 1920));
        Assert.Equal(0, Back(y, 0, 1080));
    }

    [Theory]
    [InlineData(0, 1920)]
    [InlineData(-1920, 3840)]
    [InlineData(0, 2560)]
    [InlineData(0, 1366)]
    public void EveryPixel_MapsBackExactly(int left, int width)
    {
        var vs = new Rectangle(left, 0, width, 1080);
        for (int x = left; x < left + width; x++)
        {
            var (nx, _) = InputInjector.ToAbsolute(x, 0, 0, 0, vs);
            Assert.InRange(nx, 0, 65535);
            Assert.Equal(x, Back(nx, left, width));
        }
    }

    [Theory]
    [InlineData(1, 120u)]
    [InlineData(3, 360u)]
    [InlineData(-1, 0xFFFFFF88u)]
    [InlineData(500, 12000u)]
    [InlineData(int.MinValue, 0xFFFFD120u)]
    public void WheelData_ScalesClampsAndKeepsSign(int notches, uint expected)
    {
        Assert.Equal(expected, InputInjector.WheelData(notches));
    }

    private static ushort FakeScan(ushort vk) => (ushort)(vk + 0x100);

    private const uint Up = InputInjector.KeyUp, Ext = InputInjector.KeyExtended, Uni = InputInjector.KeyUnicode;

    [Fact]
    public void Text_IsOneStepPerCodeUnit_UnicodeDownUp()
    {
        var steps = InputInjector.BuildTextSteps("Áő", FakeScan);
        Assert.Equal(2, steps.Count);
        Assert.Equal([new(0, 'Á', Uni), new(0, 'Á', Uni | Up)], steps[0]);
        Assert.Equal([new(0, 'ő', Uni), new(0, 'ő', Uni | Up)], steps[1]);
    }

    [Fact]
    public void Text_Emoji_IsTwoSteps()
    {
        var steps = InputInjector.BuildTextSteps("😀", FakeScan);
        Assert.Equal(2, steps.Count);
        Assert.Equal(0xD83D, steps[0][0].Scan);
        Assert.Equal(0xDE00, steps[1][0].Scan);
    }

    [Fact]
    public void Text_NewlineIsEnter_TabIsTab_CrIsSkipped()
    {
        var steps = InputInjector.BuildTextSteps("a\r\n\tb", FakeScan);
        Assert.Equal(4, steps.Count);
        Assert.Equal([new(0, 'a', Uni), new(0, 'a', Uni | Up)], steps[0]);
        Assert.Equal([new(0x0D, 0x10D, 0), new(0x0D, 0x10D, Up)], steps[1]);
        Assert.Equal([new(0x09, 0x109, 0), new(0x09, 0x109, Up)], steps[2]);
        Assert.Equal([new(0, 'b', Uni), new(0, 'b', Uni | Up)], steps[3]);
    }

    [Fact]
    public void KeyCombo_ModsDown_KeyDownUp_ModsUpInReverse()
    {
        var ctrl = new VirtualKey(0x11, false);
        var shift = new VirtualKey(0x10, false);
        var events = InputInjector.BuildKeyCombo(new VirtualKey(0x53, false), [ctrl, shift], FakeScan);
        Assert.Equal(
        [
            new(0x11, 0x111, 0), new(0x10, 0x110, 0),
            new(0x53, 0x153, 0), new(0x53, 0x153, Up),
            new(0x10, 0x110, Up), new(0x11, 0x111, Up),
        ], events);
    }

    [Fact]
    public void KeyCombo_ExtendedKeysGetExtendedFlag_AndDuplicateModsAreIgnored()
    {
        var win = new VirtualKey(0x5B, true);
        var events = InputInjector.BuildKeyCombo(new VirtualKey(0x25, true), [win, win], FakeScan);
        Assert.Equal(
        [
            new(0x5B, 0x15B, Ext),
            new(0x25, 0x125, Ext), new(0x25, 0x125, Ext | Up),
            new(0x5B, 0x15B, Ext | Up),
        ], events);
    }
}
