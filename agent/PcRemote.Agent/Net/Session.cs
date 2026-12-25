using System.Text;
using PcRemote.Agent.Commands;
using PcRemote.Agent.Logging;
using PcRemote.Agent.Pairing;
using PcRemote.Agent.Protocol;
using PcRemote.Agent.Storage;

namespace PcRemote.Agent.Net;

public sealed class Session(Stream stream, string remote, Authenticator authenticator, Dispatcher dispatcher,
    TimeSpan? firstMessageTimeout = null, TimeSpan? idleTimeout = null)
{
    public static readonly TimeSpan FirstMessageTimeout = TimeSpan.FromSeconds(5);

    public static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(10);

    // A válaszok és a később keletkező üzenetek ugyanarra a TLS-folyamra írnak, ezért egy közös aszinkron zár tartja
    // össze a sorokat. Bontott kapcsolatnál a késleltetett értesítés elmarad.
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly CancellationTokenSource _closeRequested = new();
    private volatile bool _closed;

    public PairedDevice? Device { get; private set; }

    public Action<Session>? Authenticated { get; set; }

    public void Close() => _closeRequested.Cancel();

    public async Task RunAsync(CancellationToken ct)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _closeRequested.Token);
        dispatcher.Notify = Notify;
        try
        {
            await ReadLoopAsync(linked.Token);
        }
        catch (OperationCanceledException) when (_closeRequested.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            FileLog.Info($"{remote}: lezárva, mert egy újabb munkamenet hitelesítette magát");
        }
        finally
        {
            _closed = true;
            dispatcher.Notify = null;
        }
    }

    // Az első hitelesítési üzenetnek 5 másodpercen belül, utána minden következő sornak 10 másodpercen belül meg kell
    // érkeznie. Hitelesítés előtt a sorok az Authenticatorhoz, utána a Dispatcherhez kerülnek.
    private async Task ReadLoopAsync(CancellationToken ct)
    {
        var reader = new LineReader(stream, Messages.MaxLineBytes);
        var timeout = firstMessageTimeout ?? FirstMessageTimeout;
        while (true)
        {
            string? line;
            using (var timer = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                timer.CancelAfter(timeout);
                try
                {
                    line = await reader.ReadLineAsync(timer.Token);
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    FileLog.Info($"{remote}: időtúllépés, bontás");
                    return;
                }
                catch (LineTooLongException)
                {
                    FileLog.Warn($"{remote}: túl hosszú sor, bontás");
                    await SendAsync(Messages.Error(ErrorCodes.BadMessage, "Túl hosszú sor."), ct);
                    return;
                }
            }

            if (line is null) return;
            timeout = idleTimeout ?? IdleTimeout;

            string? replyLine;
            bool close;
            if (Device is null)
            {
                var auth = authenticator.Handle(line);
                (replyLine, close) = (auth.Line, auth.Close);
                if (auth.Device is not null)
                {
                    Device = auth.Device;
                    FileLog.Info($"{remote}: hitelesítve: {Device.Name}");
                    Authenticated?.Invoke(this);
                }
            }
            else
            {
                var reply = dispatcher.Handle(line);
                (replyLine, close) = (reply.Line, reply.Close);
            }
            if (replyLine is not null) await SendAsync(replyLine, ct);
            if (close) return;
        }
    }

    private void Notify(string line)
    {
        if (_closed) return;
        _ = Task.Run(async () =>
        {
            try { await SendAsync(line, CancellationToken.None); }
            catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException) { }
        });
    }

    private async Task SendAsync(string line, CancellationToken ct)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            await stream.WriteAsync(Encoding.UTF8.GetBytes(line + "\n"), ct);
            await stream.FlushAsync(ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }
}
