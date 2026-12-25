using System.Collections.Concurrent;
using PcRemote.Agent.Logging;

namespace PcRemote.Agent.Commands;

// A lassabb szöveg- és billentyűműveletek külön, sorrendtartó szálon futnak. Így nem állítják meg a munkamenet
// olvasását, és az életjelre továbbra is időben érkezik válasz.
public sealed class KeyboardWorker : IDisposable
{
    public const int Capacity = 64;

    private readonly BlockingCollection<Action> _queue = new(Capacity);
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _idle = new(true);
    private readonly object _lock = new();
    private int _pending;

    public KeyboardWorker()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "PcRemote billentyűzet" };
        _thread.Start();
    }

    // Egy közös számláló tartja nyilván a sorban várakozó és az éppen futó billentyűparancsokat. Sorba állításkor nő, a
    // parancs befejezésekor vagy elutasításakor csökken. Ha a 64 elemű kapacitás betelik, az új parancs elvész, de a
    // hálózati szál nem blokkol.
    public bool Enqueue(Action command)
    {
        lock (_lock) { _pending++; _idle.Reset(); }
        bool added;
        try { added = _queue.TryAdd(command); }
        catch (InvalidOperationException) { added = false; }
        if (!added)
        {
            Done();
            FileLog.Warn("A billentyűzetsor tele van, a parancs elveszett.");
        }
        return added;
    }

    public bool WaitUntilIdle(TimeSpan timeout) => _idle.Wait(timeout);

    public void Dispose()
    {
        _queue.CompleteAdding();
        _thread.Join(TimeSpan.FromSeconds(5));
    }

    private void Run()
    {
        foreach (var command in _queue.GetConsumingEnumerable())
        {
            try { command(); }
            catch (Exception e) { FileLog.Error($"Billentyűzetszál: {e.GetType().Name}"); }
            finally { Done(); }
        }
    }

    private void Done()
    {
        lock (_lock) { if (--_pending == 0) _idle.Set(); }
    }
}
