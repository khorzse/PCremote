using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using PcRemote.Agent.Commands;
using PcRemote.Agent.Net;
using PcRemote.Agent.Protocol;

namespace PcRemote.Agent.Tests;

public sealed class SessionTimeoutTests : IAsyncLifetime
{
    private static readonly TimeSpan First = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan Idle = TimeSpan.FromMilliseconds(600);

    private TcpClient _client = null!, _server = null!;
    private NetworkStream _clientStream = null!;
    private LineReader _reader = null!;
    private Task _session = null!;
    private readonly Stopwatch _clock = new();
    private readonly FakeInputInjector _input = new();
    private readonly TestAuth _auth = new();
    private Session _sessionObj = null!;

    public async Task InitializeAsync()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        _client = new TcpClient();
        await _client.ConnectAsync(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port);
        _server = await listener.AcceptTcpClientAsync();
        listener.Stop();

        _clientStream = _client.GetStream();
        _reader = new LineReader(_clientStream, Messages.MaxLineBytes);
        _sessionObj = new Session(_server.GetStream(), "teszt", _auth.Authenticator, new Dispatcher(_input), First, Idle);
        _clock.Start();
        _session = _sessionObj.RunAsync(CancellationToken.None);
    }

    public Task DisposeAsync()
    {
        _client.Dispose();
        _server.Dispose();
        _auth.Dispose();
        return Task.CompletedTask;
    }

    private Task SendAsync(string line) => _clientStream.WriteAsync(Encoding.UTF8.GetBytes(line + "\n")).AsTask();

    private async Task<string?> ReadAsync()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        return await _reader.ReadLineAsync(cts.Token);
    }

    private async Task HelloAsync()
    {
        await SendAsync(_auth.HelloLine);
        Assert.Contains("HELLO_OK", await ReadAsync());
    }

    private async Task<TimeSpan> SessionEndsAsync()
    {
        await _session.WaitAsync(TimeSpan.FromSeconds(5));
        return _clock.Elapsed;
    }

    [Fact]
    public async Task NoFirstMessage_ClosesAfterFirstTimeout()
    {
        var elapsed = await SessionEndsAsync();
        Assert.InRange(elapsed, First * 0.9, Idle);
    }

    [Fact]
    public async Task Silence_AfterFirstMessage_ClosesAfterIdleTimeout()
    {
        await HelloAsync();
        _clock.Restart();

        var elapsed = await SessionEndsAsync();
        Assert.InRange(elapsed, Idle * 0.9, Idle * 3);
    }

    [Fact]
    public async Task RegularMessages_KeepSessionAlive()
    {
        await HelloAsync();
        for (int i = 0; i < 6; i++)
        {
            await SendAsync($$"""{"type":"PING","seq":{{i}},"ts":0}""");
            Assert.NotNull(await ReadAsync());
            await Task.Delay(200);
        }
        Assert.False(_session.IsCompleted);
    }

    [Fact]
    public async Task TooLongLine_SendsBadMessageAndCloses()
    {
        await SendAsync(new string('x', Messages.MaxLineBytes + 1));
        Assert.Contains("BAD_MESSAGE", await ReadAsync());
        await SessionEndsAsync();
    }

    [Fact]
    public async Task DelayedNotify_ReachesClient()
    {
        await HelloAsync();
        _input.TimeoutNext = true;
        await SendAsync("""{"type":"TEXT","seq":1,"text":"x"}""");
        Assert.Contains("PASTE_TIMEOUT", await ReadAsync());
    }

    [Fact]
    public async Task CommandBeforeAuth_IsNotAuthenticated_AndNothingRuns()
    {
        await SendAsync("""{"type":"MOVE","seq":1,"dx":5,"dy":5}""");
        Assert.Contains("NOT_AUTHENTICATED", await ReadAsync());
        await SessionEndsAsync();
        Assert.True(_session.IsCompleted);
        Assert.Empty(_input.Calls);
    }

    [Fact]
    public async Task WrongSecret_IsAuthFailed_AndNothingRuns()
    {
        await SendAsync($$"""{"type":"HELLO","deviceId":"{{_auth.DeviceId}}","secret":"rossz","proto":1}""");
        Assert.Contains("AUTH_FAILED", await ReadAsync());
        await SessionEndsAsync();
        Assert.True(_session.IsCompleted);
        Assert.Empty(_input.Calls);
    }

    [Fact]
    public async Task AfterHello_CommandsRun()
    {
        await HelloAsync();
        await SendAsync("""{"type":"MOVE","seq":1,"dx":5,"dy":-2}""");
        await SendAsync("""{"type":"PING","seq":2,"ts":3}""");
        Assert.Contains("PONG", await ReadAsync());
        Assert.Equal(["Move 5,-2"], _input.Calls);
        Assert.Equal(_auth.DeviceId, _sessionObj.Device?.DeviceId);
    }

    [Fact]
    public async Task Close_EndsSession()
    {
        await HelloAsync();
        _sessionObj.Close();
        await SessionEndsAsync();
        Assert.True(_session.IsCompleted);
    }

    [Fact]
    public async Task Bye_EndsSession()
    {
        await SendAsync("""{"type":"BYE"}""");
        var elapsed = await SessionEndsAsync();
        Assert.True(elapsed < First, $"A BYE után azonnal le kell állnia ({elapsed}).");
    }
}
