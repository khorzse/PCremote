using System.Text.Json;
using PcRemote.Agent.Commands;

namespace PcRemote.Agent.Tests;

public class EditTests
{
    private readonly FakeInputInjector _input = new();
    private readonly Dispatcher _dispatcher;

    public EditTests() => _dispatcher = new Dispatcher(_input);

    private static ushort FakeScan(ushort vk) => (ushort)(vk + 0x100);

    private static string Code(string? line)
    {
        Assert.NotNull(line);
        return JsonDocument.Parse(line).RootElement.GetProperty("code").GetString()!;
    }

    [Theory]
    [InlineData("""{"type":"EDIT","seq":1,"del":0,"text":"Árvíz"}""", "Edit 0 Árvíz")]
    [InlineData("""{"type":"EDIT","seq":2,"del":12,"text":"tükörfúrógép "}""", "Edit 12 tükörfúrógép ")]
    [InlineData("""{"type":"EDIT","seq":3,"del":1,"text":""}""", "Edit 1 ")]
    [InlineData("""{"type":"EDIT","seq":4,"del":0,"text":"\n"}""", "Edit 0 \n")]
    public void Edit_Valid_IsForwardedInOrder(string line, string expected)
    {
        var reply = _dispatcher.Handle(line);
        Assert.Equal(new Reply(null, false), reply);
        Assert.Equal([expected], _input.Calls);
    }

    [Fact]
    public void Edit_Empty_IsNoOp()
    {
        Assert.Equal(new Reply(null, false), _dispatcher.Handle("""{"type":"EDIT","seq":1,"del":0,"text":""}"""));
        Assert.Empty(_input.Calls);
    }

    [Fact]
    public void Edit_AtLimits_IsAccepted()
    {
        var reply = _dispatcher.Handle($$"""{"type":"EDIT","seq":1,"del":1000,"text":"{{new string('a', 1000)}}"}""");
        Assert.False(reply.Close);
        Assert.Single(_input.Calls);
    }

    [Theory]
    [InlineData("""{"type":"EDIT","seq":1,"del":-1,"text":"a"}""")]
    [InlineData("""{"type":"EDIT","seq":1,"del":1001,"text":"a"}""")]
    [InlineData("""{"type":"EDIT","seq":1,"text":"a"}""")]
    [InlineData("""{"type":"EDIT","seq":1,"del":0}""")]
    [InlineData("""{"type":"EDIT","seq":1,"del":"2","text":"a"}""")]
    [InlineData("""{"type":"EDIT","seq":1,"del":0,"text":5}""")]
    public void Edit_Invalid_IsBadMessageAndNotTyped(string line)
    {
        var reply = _dispatcher.Handle(line);
        Assert.True(reply.Close);
        Assert.Equal("BAD_MESSAGE", Code(reply.Line));
        Assert.Empty(_input.Calls);
    }

    [Fact]
    public void Edit_OverLimitText_IsBadMessage_WithoutContent()
    {
        var reply = _dispatcher.Handle($$"""{"type":"EDIT","seq":1,"del":0,"text":"{{new string('a', 1001)}}"}""");
        Assert.True(reply.Close);
        Assert.DoesNotContain("aaaa", reply.Line);
        Assert.Empty(_input.Calls);
    }

    [Fact]
    public void Edit_PasteTimeout_NotifiesWithoutContent()
    {
        var notified = new List<string>();
        _dispatcher.Notify = notified.Add;
        _input.TimeoutNext = true;
        _dispatcher.Handle("""{"type":"EDIT","seq":1,"del":0,"text":"titkos szöveg"}""");
        Assert.Equal("PASTE_TIMEOUT", Code(Assert.Single(notified)));
        Assert.DoesNotContain("titkos", notified[0]);
    }

    [Fact]
    public void BackspaceSteps_AreOneVkBackPressEach()
    {
        var steps = InputInjector.BuildBackspaceSteps(3, FakeScan);
        Assert.Equal(3, steps.Count);
        Assert.All(steps, s => Assert.Equal([new KeyEvent(0x08, 0x108, 0), new KeyEvent(0x08, 0x108, InputInjector.KeyUp)], s));
        Assert.Empty(InputInjector.BuildBackspaceSteps(0, FakeScan));
    }

    [Theory]
    [InlineData(EditStrategy.Unicode, "tükör", EditPath.Keys)]
    [InlineData(EditStrategy.Batch, "tükör", EditPath.Batch)]
    [InlineData(EditStrategy.Paste, "tükör", EditPath.Paste)]
    [InlineData(EditStrategy.Paste, "", EditPath.Keys)]
    [InlineData(EditStrategy.Batch, "", EditPath.Keys)]
    [InlineData(EditStrategy.Mixed, "tükörfúrógép ", EditPath.Keys)]
    [InlineData(EditStrategy.Mixed, "Árvíztűrő tükörfúrógép", EditPath.Paste)]
    [InlineData(EditStrategy.Mixed, "\n", EditPath.Keys)]
    [InlineData(EditStrategy.Mixed, "a\nb", EditPath.Paste)]
    public void ChooseEditPath_FollowsStrategy(EditStrategy strategy, string text, EditPath expected) =>
        Assert.Equal(expected, InputInjector.ChooseEditPath(strategy, text));
}
