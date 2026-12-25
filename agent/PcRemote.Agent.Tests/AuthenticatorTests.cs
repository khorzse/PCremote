using System.Text.Json;
using PcRemote.Agent.Pairing;

namespace PcRemote.Agent.Tests;

public sealed class AuthenticatorTests : IDisposable
{
    private readonly TestAuth _auth = new();

    public void Dispose() => _auth.Dispose();

    private static string Code(AuthResult r) => JsonDocument.Parse(r.Line!).RootElement.GetProperty("code").GetString()!;

    private static string Pair(string token, string proto = "1", string deviceId = "uj") =>
        $$"""{"type":"PAIR","token":"{{token}}","deviceId":"{{deviceId}}","deviceName":"Xiaomi 2201123G","proto":{{proto}}}""";

    [Fact]
    public void Pair_WithValidToken_RegistersDevice_AndRaisesPaired()
    {
        var (token, _) = _auth.Pairing.NewToken();
        string? paired = null;
        _auth.Pairing.Paired += n => paired = n;

        var r = _auth.Authenticator.Handle(Pair(token));

        Assert.False(r.Close);
        Assert.Equal("uj", r.Device?.DeviceId);
        var reply = JsonDocument.Parse(r.Line!).RootElement;
        Assert.Equal("PAIR_OK", reply.GetProperty("type").GetString());
        Assert.NotNull(_auth.Devices.Verify("uj", reply.GetProperty("secret").GetString()!));
        Assert.Equal("Xiaomi 2201123G", paired);
    }

    [Fact]
    public void Pair_WithUsedOrWrongToken_IsTokenInvalid()
    {
        var (token, _) = _auth.Pairing.NewToken();
        _auth.Authenticator.Handle(Pair(token));
        var again = _auth.Authenticator.Handle(Pair(token, deviceId: "masik"));
        Assert.True(again.Close);
        Assert.Equal("TOKEN_INVALID", Code(again));
        Assert.Null(again.Device);
        Assert.DoesNotContain(_auth.Devices.Devices, d => d.DeviceId == "masik");
    }

    [Theory]
    [InlineData("""{"type":"HELLO","deviceId":"teszt-eszkoz-1","secret":"rossz","proto":1}""", "AUTH_FAILED")]
    [InlineData("""{"type":"HELLO","deviceId":"ismeretlen","secret":"x","proto":1}""", "AUTH_FAILED")]
    [InlineData("""{"type":"HELLO","deviceId":"teszt-eszkoz-1","secret":"x","proto":2}""", "PROTO_MISMATCH")]
    [InlineData("""{"type":"PAIR","token":"x","deviceId":"a","deviceName":"b","proto":2}""", "PROTO_MISMATCH")]
    [InlineData("""{"type":"MOVE","seq":1,"dx":1,"dy":1}""", "NOT_AUTHENTICATED")]
    [InlineData("""{"type":"PING","seq":1,"ts":1}""", "NOT_AUTHENTICATED")]
    [InlineData("""{"type":"FOO"}""", "NOT_AUTHENTICATED")]
    [InlineData("nem json", "BAD_MESSAGE")]
    [InlineData("""{"type":"HELLO","deviceId":"a"}""", "BAD_MESSAGE")]
    [InlineData("""{"type":"HELLO","deviceId":"","secret":"x","proto":1}""", "BAD_MESSAGE")]
    public void Failures_ReplyWithCode_AndClose(string line, string code)
    {
        var r = _auth.Authenticator.Handle(line);
        Assert.True(r.Close);
        Assert.Null(r.Device);
        Assert.Equal(code, Code(r));
    }

    [Fact]
    public void Hello_WithRightSecret_IsHelloOk()
    {
        var r = _auth.Authenticator.Handle(_auth.HelloLine);
        Assert.False(r.Close);
        Assert.Equal("teszt-eszkoz-1", r.Device?.DeviceId);
        var reply = JsonDocument.Parse(r.Line!).RootElement;
        Assert.Equal("HELLO_OK", reply.GetProperty("type").GetString());
        Assert.Equal("TESZT-PC", reply.GetProperty("agentName").GetString());
        Assert.Equal(1, reply.GetProperty("proto").GetInt32());
    }

    [Fact]
    public void ProtoMismatch_DoesNotConsumeToken()
    {
        var (token, _) = _auth.Pairing.NewToken();
        _auth.Authenticator.Handle(Pair(token, proto: "2"));
        Assert.False(_auth.Authenticator.Handle(Pair(token)).Close);
    }

    [Fact]
    public void Bye_ClosesWithoutReply()
    {
        var r = _auth.Authenticator.Handle("""{"type":"BYE"}""");
        Assert.True(r.Close);
        Assert.Null(r.Line);
    }
}
