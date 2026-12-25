using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using PcRemote.Agent.Net;
using PcRemote.Agent.Pairing;
using PcRemote.Agent.Protocol;

namespace PcRemote.Agent.Tests;

public sealed class TlsServerTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly X509Certificate2 _cert;
    private readonly TlsServer _server;
    private readonly TestAuth _auth = new();

    public TlsServerTests()
    {
        _cert = CertificateStore.LoadOrCreate(_dir.Path);
        _server = new TlsServer(_cert, IPAddress.Loopback, 0, new FakeInputInjector(), _auth.Authenticator);
        _server.Start();
    }

    public void Dispose()
    {
        _server.Stop();
        _cert.Dispose();
        _dir.Dispose();
        _auth.Dispose();
    }

    private async Task<SslStream> ConnectAsync(TcpClient tcp, SslProtocols protocols)
    {
        var expected = CertificateStore.Fingerprint(_cert);
        await tcp.ConnectAsync(IPAddress.Loopback, _server.Port);
        var ssl = new SslStream(tcp.GetStream(), leaveInnerStreamOpen: false);
        await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
        {
            TargetHost = "pcremote",
            EnabledSslProtocols = protocols,
            RemoteCertificateValidationCallback = (_, cert, _, _) =>
                cert is not null && Convert.ToHexStringLower(SHA256.HashData(cert.GetRawCertData())) == expected
        });
        return ssl;
    }

    private static Task SendAsync(SslStream ssl, string line) => ssl.WriteAsync(Encoding.UTF8.GetBytes(line + "\n")).AsTask();

    private static async Task<string?> ReadAsync(LineReader reader)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try { return await reader.ReadLineAsync(timeout.Token); }
        catch (IOException) { return null; }
    }

    private async Task<LineReader> HelloAsync(SslStream ssl)
    {
        await SendAsync(ssl, _auth.HelloLine);
        var reader = new LineReader(ssl, Messages.MaxLineBytes);
        Assert.Contains("HELLO_OK", await ReadAsync(reader));
        return reader;
    }

    [Fact]
    public async Task PingOverTls13_AfterHello_ReturnsPong()
    {
        using var tcp = new TcpClient();
        await using var ssl = await ConnectAsync(tcp, SslProtocols.Tls13);
        Assert.Equal(SslProtocols.Tls13, ssl.SslProtocol);

        var reader = await HelloAsync(ssl);
        await SendAsync(ssl, """{"type":"PING","seq":7,"ts":123456789}""");
        Assert.Equal("""{"type":"PONG","seq":7,"ts":123456789}""", await ReadAsync(reader));
    }

    [Fact]
    public async Task Pair_WithValidToken_ReturnsSecretThatWorksForHello()
    {
        var (token, _) = _auth.Pairing.NewToken();
        using var tcp = new TcpClient();
        await using var ssl = await ConnectAsync(tcp, SslProtocols.Tls13);
        await SendAsync(ssl, $$"""{"type":"PAIR","token":"{{token}}","deviceId":"uj-telefon","deviceName":"Új telefon","proto":1}""");
        var reader = new LineReader(ssl, Messages.MaxLineBytes);
        var reply = System.Text.Json.JsonDocument.Parse(await ReadAsync(reader) ?? "{}").RootElement;
        Assert.Equal("PAIR_OK", reply.GetProperty("type").GetString());
        Assert.Equal("TESZT-PC", reply.GetProperty("agentName").GetString());
        var secret = reply.GetProperty("secret").GetString()!;

        using var tcp2 = new TcpClient();
        await using var ssl2 = await ConnectAsync(tcp2, SslProtocols.Tls13);
        await SendAsync(ssl2, $$"""{"type":"HELLO","deviceId":"uj-telefon","secret":"{{secret}}","proto":1}""");
        Assert.Contains("HELLO_OK", await ReadAsync(new LineReader(ssl2, Messages.MaxLineBytes)));
    }

    [Fact]
    public async Task SecondAuthenticatedSession_ClosesFirst()
    {
        using var tcp1 = new TcpClient();
        await using var ssl1 = await ConnectAsync(tcp1, SslProtocols.Tls13);
        var reader1 = await HelloAsync(ssl1);
        string? changed = null;
        _server.ConnectionChanged += name => changed = name;

        using var tcp2 = new TcpClient();
        await using var ssl2 = await ConnectAsync(tcp2, SslProtocols.Tls13);
        var reader2 = await HelloAsync(ssl2);

        Assert.Null(await ReadAsync(reader1));
        await SendAsync(ssl2, """{"type":"PING","seq":1,"ts":2}""");
        Assert.Contains("PONG", await ReadAsync(reader2));
        Assert.Equal("Teszttelefon", changed);
    }

    [Fact]
    public async Task ForgottenDevice_SessionIsClosed_AndHelloFails()
    {
        using var tcp = new TcpClient();
        await using var ssl = await ConnectAsync(tcp, SslProtocols.Tls13);
        var reader = await HelloAsync(ssl);

        _auth.Devices.Remove(_auth.DeviceId);
        _server.CloseDevice(_auth.DeviceId);
        Assert.Null(await ReadAsync(reader));

        using var tcp2 = new TcpClient();
        await using var ssl2 = await ConnectAsync(tcp2, SslProtocols.Tls13);
        await SendAsync(ssl2, _auth.HelloLine);
        Assert.Contains("AUTH_FAILED", await ReadAsync(new LineReader(ssl2, Messages.MaxLineBytes)));
    }

    [Fact]
    public async Task Tls12Client_IsRejected()
    {
        using var tcp = new TcpClient();
        await Assert.ThrowsAnyAsync<Exception>(() => ConnectAsync(tcp, SslProtocols.Tls12));
    }
}
