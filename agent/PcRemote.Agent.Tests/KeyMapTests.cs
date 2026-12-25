using PcRemote.Agent.Commands;

namespace PcRemote.Agent.Tests;

public class KeyMapTests
{
    [Theory]
    [InlineData("ENTER", 0x0D, false)]
    [InlineData("ESC", 0x1B, false)]
    [InlineData("TAB", 0x09, false)]
    [InlineData("BACKSPACE", 0x08, false)]
    [InlineData("SPACE", 0x20, false)]
    [InlineData("LEFT", 0x25, true)]
    [InlineData("UP", 0x26, true)]
    [InlineData("RIGHT", 0x27, true)]
    [InlineData("DOWN", 0x28, true)]
    [InlineData("HOME", 0x24, true)]
    [InlineData("END", 0x23, true)]
    [InlineData("PAGE_UP", 0x21, true)]
    [InlineData("PAGE_DOWN", 0x22, true)]
    [InlineData("DELETE", 0x2E, true)]
    [InlineData("WIN", 0x5B, true)]
    [InlineData("A", 0x41, false)]
    [InlineData("Z", 0x5A, false)]
    [InlineData("0", 0x30, false)]
    [InlineData("9", 0x39, false)]
    [InlineData("F1", 0x70, false)]
    [InlineData("F12", 0x7B, false)]
    public void Key_MapsToSpecTable(string name, int code, bool extended)
    {
        Assert.True(KeyMap.TryGetKey(name, out var key));
        Assert.Equal(new VirtualKey((ushort)code, extended), key);
    }

    [Fact]
    public void AllSpecKeys_ArePresent()
    {
        string[] named = ["ENTER", "ESC", "TAB", "BACKSPACE", "DELETE", "SPACE", "LEFT", "RIGHT", "UP", "DOWN",
                          "HOME", "END", "PAGE_UP", "PAGE_DOWN", "WIN"];
        var all = named
            .Concat(Enumerable.Range('A', 26).Select(c => ((char)c).ToString()))
            .Concat(Enumerable.Range('0', 10).Select(c => ((char)c).ToString()))
            .Concat(Enumerable.Range(1, 12).Select(i => $"F{i}"));
        Assert.All(all, name => Assert.True(KeyMap.TryGetKey(name, out _), name));
    }

    [Theory]
    [InlineData("CTRL", 0x11, false)]
    [InlineData("SHIFT", 0x10, false)]
    [InlineData("ALT", 0x12, false)]
    [InlineData("WIN", 0x5B, true)]
    public void Modifier_MapsToSpecTable(string name, int code, bool extended)
    {
        Assert.True(KeyMap.TryGetModifier(name, out var key));
        Assert.Equal(new VirtualKey((ushort)code, extended), key);
    }

    [Theory]
    [InlineData("PLAY_PAUSE", 0xB3)]
    [InlineData("NEXT", 0xB0)]
    [InlineData("PREV", 0xB1)]
    [InlineData("STOP", 0xB2)]
    [InlineData("VOL_UP", 0xAF)]
    [InlineData("VOL_DOWN", 0xAE)]
    [InlineData("MUTE", 0xAD)]
    public void Media_MapsToExtendedMediaKeys(string action, int code)
    {
        Assert.True(KeyMap.TryGetMedia(action, out var key));
        Assert.Equal(new VirtualKey((ushort)code, true), key);
    }

    [Theory]
    [InlineData("NEXT", 0x22, true)]
    [InlineData("PREV", 0x21, true)]
    [InlineData("BLACK", 0x42, false)]
    [InlineData("START", 0x74, false)]
    [InlineData("END", 0x1B, false)]
    public void Slide_MapsToSpecTable(string action, int code, bool extended)
    {
        Assert.True(KeyMap.TryGetSlide(action, out var key));
        Assert.Equal(new VirtualKey((ushort)code, extended), key);
    }

    [Theory]
    [InlineData("PLAY")]
    [InlineData("next")]
    [InlineData("BLACK")]
    public void UnknownMediaAction_IsRejected(string action)
    {
        Assert.False(KeyMap.TryGetMedia(action, out _));
    }

    [Theory]
    [InlineData("MUTE")]
    [InlineData("WHITE")]
    public void UnknownSlideAction_IsRejected(string action)
    {
        Assert.False(KeyMap.TryGetSlide(action, out _));
    }

    [Theory]
    [InlineData("a")]
    [InlineData("F13")]
    [InlineData("NUMLOCK")]
    [InlineData("")]
    public void UnknownKey_IsRejected(string name)
    {
        Assert.False(KeyMap.TryGetKey(name, out _));
    }

    [Theory]
    [InlineData("ENTER")]
    [InlineData("ctrl")]
    public void UnknownModifier_IsRejected(string name)
    {
        Assert.False(KeyMap.TryGetModifier(name, out _));
    }
}
