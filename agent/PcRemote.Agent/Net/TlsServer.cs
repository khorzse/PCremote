using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using PcRemote.Agent.Commands;
using PcRemote.Agent.Logging;
using PcRemote.Agent.Pairing;

namespace PcRemote.Agent.Net;

// Egy új, sikeresen hitelesített kapcsolat átveszi az irányítást és bezárja a korábbi munkamenetet. Ismeretlen vagy
// hibás titkú kliens nem tudja kiszorítani az aktív telefont.
public sealed class TlsServer(X509Certificate2 certificate, IPAddress address, int port, IInputInjector input,
    Authenticator authenticator)
{
    public static readonly TimeSpan HandshakeTimeout = TimeSpan.FromSeconds(5);

    private readonly TcpListener _listener = new(address, port);
    private readonly CancellationTokenSource _cts = new();
    private readonly object _sessionLock = new();
    private Session? _current;

    public event Action<string?>? ConnectionChanged;

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public void Start()
    {
        _listener.Start();
        _ = AcceptLoopAsync(_cts.Token);
        FileLog.Info($"TLS-szerver figyel: {address}:{Port}");
    }

    public void Stop()
    {
        _cts.Cancel();
        _listener.Stop();
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient tcp;
            try
            {
                tcp = await _listener.AcceptTcpClientAsync(ct);
            }
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException)
            {
                return;
            }
            catch (SocketException e)
            {
                FileLog.Warn($"Kapcsolatfogadási hiba: {e.SocketErrorCode}");
                continue;
            }
            _ = Task.Run(() => HandleClientAsync(tcp, ct), CancellationToken.None);
        }
    }

    private void Activate(Session session)
    {
        Session? old;
        lock (_sessionLock) { old = _current; _current = session; }
        old?.Close();
        ConnectionChanged?.Invoke(session.Device?.Name);
    }

    public void CloseDevice(string deviceId)
    {
        Session? current;
        lock (_sessionLock) current = _current;
        if (current?.Device?.DeviceId == deviceId) current.Close();
    }

    private void Deactivate(Session session)
    {
        bool wasCurrent;
        lock (_sessionLock)
        {
            wasCurrent = ReferenceEquals(_current, session);
            if (wasCurrent) _current = null;
        }
        if (wasCurrent) ConnectionChanged?.Invoke(null);
    }

    // A TLS 1.3 kézfogásnak 5 másodpercen belül be kell fejeződnie. A kis üzenetek miatt a szerveroldalon is
    // kikapcsoljuk a Nagle-algoritmust.
    private async Task HandleClientAsync(TcpClient tcp, CancellationToken ct)
    {
        var remote = tcp.Client.RemoteEndPoint?.ToString() ?? "ismeretlen";
        using (tcp)
        {
            tcp.NoDelay = true;
            await using var ssl = new SslStream(tcp.GetStream(), leaveInnerStreamOpen: false);
            try
            {
                using (var handshake = CancellationTokenSource.CreateLinkedTokenSource(ct))
                {
                    handshake.CancelAfter(HandshakeTimeout);
                    await ssl.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
                    {
                        ServerCertificate = certificate,
                        EnabledSslProtocols = SslProtocols.Tls13,
                        ClientCertificateRequired = false
                    }, handshake.Token);
                }
                FileLog.Info($"{remote}: kapcsolódott");
                var session = new Session(ssl, remote, authenticator, new Dispatcher(input)) { Authenticated = Activate };
                try
                {
                    await session.RunAsync(ct);
                }
                finally
                {
                    Deactivate(session);
                }
                FileLog.Info($"{remote}: bontva");
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                FileLog.Warn($"{remote}: a TLS-kézfogás nem fejeződött be időben");
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e) when (e is AuthenticationException or IOException)
            {
                FileLog.Warn($"{remote}: {e.GetType().Name}: {e.Message}");
            }
            catch (Exception e)
            {
                FileLog.Error($"{remote}: váratlan hiba: {e}");
            }
        }
    }
}
