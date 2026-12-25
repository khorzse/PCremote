using System.Text.Json;
using PcRemote.Agent.Commands;

namespace PcRemote.Agent.Tests;

public class DispatcherTests
{
    private readonly FakeInputInjector _input = new();
    private readonly Dispatcher _dispatcher;

    public DispatcherTests() => _dispatcher = new Dispatcher(_input);

    private static JsonElement Parse(string? line)
    {
        Assert.NotNull(line);
        return JsonDocument.Parse(line).RootElement;
    }

    [Fact]
    public void Ping_ReturnsPongWithSameSeqAndTs()
    {
        var reply = _dispatcher.Handle("""{"type":"PING","seq":50,"ts":81234567890}""");
        Assert.False(reply.Close);
        var pong = Parse(reply.Line);
        Assert.Equal("PONG", pong.GetProperty("type").GetString());
        Assert.Equal(50, pong.GetProperty("seq").GetInt64());
        Assert.Equal(81234567890, pong.GetProperty("ts").GetInt64());
    }

    [Fact]
    public void UnknownField_IsIgnored()
    {
        var reply = _dispatcher.Handle("""{"type":"PING","seq":1,"ts":2,"extra":true}""");
        Assert.Equal("PONG", Parse(reply.Line).GetProperty("type").GetString());
    }

    [Fact]
    public void Move_CallsInjectorWithoutReply()
    {
        var reply = _dispatcher.Handle("""{"type":"MOVE","seq":42,"dx":12,"dy":-3}""");
        Assert.Equal(new Reply(null, false), reply);
        Assert.Equal(["Move 12,-3"], _input.Calls);
    }

    [Theory]
    [InlineData("left", "click", "Button Left Click")]
    [InlineData("right", "click", "Button Right Click")]
    [InlineData("middle", "double", "Button Middle Double")]
    [InlineData("left", "down", "Button Left Down")]
    [InlineData("left", "up", "Button Left Up")]
    public void Click_CallsInjectorWithButtonAndAction(string button, string action, string expected)
    {
        var reply = _dispatcher.Handle($$"""{"type":"CLICK","seq":43,"button":"{{button}}","action":"{{action}}"}""");
        Assert.Equal(new Reply(null, false), reply);
        Assert.Equal([expected], _input.Calls);
    }

    [Fact]
    public void Scroll_CallsInjectorWithDyAndDx()
    {
        var reply = _dispatcher.Handle("""{"type":"SCROLL","seq":44,"dy":-1,"dx":2}""");
        Assert.Equal(new Reply(null, false), reply);
        Assert.Equal(["Scroll -1,2"], _input.Calls);
    }

    [Theory]
    [InlineData("""{"type":"TEXT","seq":1,"text":"jelszó","mode":"type"}""", "TypeKeys jelszó")]
    [InlineData("""{"type":"TEXT","seq":1,"text":"szöveg","mode":"paste"}""", "Type szöveg")]
    [InlineData("""{"type":"TEXT","seq":1,"text":"régi kliens"}""", "Type régi kliens")]
    public void Text_Mode_SelectsPasteOrTyping(string line, string expected)
    {
        Assert.Equal(new Reply(null, false), _dispatcher.Handle(line));
        Assert.Equal([expected], _input.Calls);
    }

    [Fact]
    public void Text_UnknownMode_IsUnsupported_AndNotTyped()
    {
        var reply = _dispatcher.Handle("""{"type":"TEXT","seq":1,"text":"x","mode":"morse"}""");
        Assert.False(reply.Close);
        Assert.Equal("UNSUPPORTED", Parse(reply.Line).GetProperty("code").GetString());
        Assert.Empty(_input.Calls);
    }

    [Fact]
    public void Text_TypesWithAccents()
    {
        var reply = _dispatcher.Handle("""{"type":"TEXT","seq":45,"text":"Árvíztűrő tükörfúrógép"}""");
        Assert.Equal(new Reply(null, false), reply);
        Assert.Equal(["Type Árvíztűrő tükörfúrógép"], _input.Calls);
    }

    [Fact]
    public void Text_PasteTimeout_NotifiesClientWithError()
    {
        var notified = new List<string>();
        _dispatcher.Notify = notified.Add;
        _input.TimeoutNext = true;
        var reply = _dispatcher.Handle("""{"type":"TEXT","seq":45,"text":"titok"}""");
        Assert.Equal(new Reply(null, false), reply);
        var error = Parse(Assert.Single(notified));
        Assert.Equal("PASTE_TIMEOUT", error.GetProperty("code").GetString());
        Assert.DoesNotContain("titok", notified[0]);
    }

    [Fact]
    public void Text_AtLimit_IsAccepted()
    {
        var reply = _dispatcher.Handle($$"""{"type":"TEXT","seq":1,"text":"{{new string('a', 1000)}}"}""");
        Assert.False(reply.Close);
        Assert.Single(_input.Calls);
    }

    [Fact]
    public void Text_OverLimit_IsBadMessageAndNotTyped()
    {
        var reply = _dispatcher.Handle($$"""{"type":"TEXT","seq":1,"text":"{{new string('a', 1001)}}"}""");
        Assert.True(reply.Close);
        Assert.Equal("BAD_MESSAGE", Parse(reply.Line).GetProperty("code").GetString());
        Assert.DoesNotContain("aaaa", reply.Line);
        Assert.Empty(_input.Calls);
    }

    [Theory]
    [InlineData("""{"type":"KEY","seq":46,"key":"C","mods":["CTRL"]}""", "Key 43+11")]
    [InlineData("""{"type":"KEY","seq":46,"key":"TAB","mods":["ALT"]}""", "Key 09+12")]
    [InlineData("""{"type":"KEY","seq":46,"key":"LEFT","mods":[]}""", "Key 25")]
    [InlineData("""{"type":"KEY","seq":46,"key":"ENTER"}""", "Key 0D")]
    [InlineData("""{"type":"KEY","seq":46,"key":"S","mods":["CTRL","SHIFT"]}""", "Key 53+11+10")]
    public void Key_ResolvesNamesAndCallsInjector(string line, string expected)
    {
        var reply = _dispatcher.Handle(line);
        Assert.Equal(new Reply(null, false), reply);
        Assert.Equal([expected], _input.Calls);
    }

    [Theory]
    [InlineData("""{"type":"MEDIA","seq":47,"action":"VOL_UP"}""", "Key AF")]
    [InlineData("""{"type":"MEDIA","seq":47,"action":"PLAY_PAUSE"}""", "Key B3")]
    [InlineData("""{"type":"SLIDE","seq":48,"action":"NEXT"}""", "Key 22")]
    [InlineData("""{"type":"SLIDE","seq":48,"action":"BLACK"}""", "Key 42")]
    public void MediaAndSlide_PressMappedKey(string line, string expected)
    {
        var reply = _dispatcher.Handle(line);
        Assert.Equal(new Reply(null, false), reply);
        Assert.Equal([expected], _input.Calls);
    }

    [Theory]
    [InlineData("""{"type":"FOO"}""")]
    [InlineData("""{"type":"KEY","seq":1,"key":"NUMLOCK","mods":[]}""")]
    [InlineData("""{"type":"KEY","seq":1,"key":"c","mods":[]}""")]
    [InlineData("""{"type":"KEY","seq":1,"key":"C","mods":["HYPER"]}""")]
    [InlineData("""{"type":"MEDIA","seq":1,"action":"EJECT"}""")]
    [InlineData("""{"type":"SLIDE","seq":1,"action":"WHITE"}""")]
    [InlineData("""{"type":"CLICK","seq":1,"button":"back","action":"click"}""")]
    [InlineData("""{"type":"CLICK","seq":1,"button":"left","action":"triple"}""")]
    public void Unsupported_KeepsConnectionAndDoesNothing(string line)
    {
        var reply = _dispatcher.Handle(line);
        Assert.False(reply.Close);
        Assert.Equal("UNSUPPORTED", Parse(reply.Line).GetProperty("code").GetString());
        Assert.Empty(_input.Calls);
    }

    [Theory]
    [InlineData("nem json")]
    [InlineData("[1,2]")]
    [InlineData("""{"seq":1}""")]
    [InlineData("""{"type":"PING","ts":2}""")]
    [InlineData("""{"type":"PING","seq":"x","ts":2}""")]
    [InlineData("""{"type":"MOVE","seq":1,"dy":1}""")]
    [InlineData("""{"type":"MOVE","seq":1,"dx":1.5,"dy":1}""")]
    [InlineData("""{"type":"CLICK","seq":1,"button":1,"action":"click"}""")]
    [InlineData("""{"type":"SCROLL","seq":1,"dy":1}""")]
    [InlineData("""{"type":"SCROLL","seq":1,"dy":"fel","dx":0}""")]
    [InlineData("""{"type":"TEXT","seq":1}""")]
    [InlineData("""{"type":"TEXT","seq":1,"text":5}""")]
    [InlineData("""{"type":"KEY","seq":1,"mods":[]}""")]
    [InlineData("""{"type":"KEY","seq":1,"key":"C","mods":"CTRL"}""")]
    [InlineData("""{"type":"KEY","seq":1,"key":"C","mods":[1]}""")]
    [InlineData("""{"type":"MEDIA","seq":1}""")]
    [InlineData("""{"type":"SLIDE","seq":1,"action":3}""")]
    public void InvalidMessage_ReturnsBadMessageAndCloses(string line)
    {
        var reply = _dispatcher.Handle(line);
        Assert.True(reply.Close);
        Assert.Equal("BAD_MESSAGE", Parse(reply.Line).GetProperty("code").GetString());
        Assert.Empty(_input.Calls);
    }

    [Fact]
    public void Bye_ClosesWithoutReply()
    {
        var reply = _dispatcher.Handle("""{"type":"BYE"}""");
        Assert.True(reply.Close);
        Assert.Null(reply.Line);
    }
}
