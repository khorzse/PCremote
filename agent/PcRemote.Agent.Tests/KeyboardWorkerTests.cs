using PcRemote.Agent.Commands;

namespace PcRemote.Agent.Tests;

public sealed class KeyboardWorkerTests : IDisposable
{
    private readonly List<string> _log = [];
    private readonly ManualResetEventSlim _gate = new(true);
    private readonly KeyboardWorker _worker = new();

    public void Dispose() => _worker.Dispose();

    private Action Command(string name) => () => { _gate.Wait(); lock (_log) _log.Add(name); };

    [Fact]
    public void Commands_RunInOrder()
    {
        Assert.True(_worker.Enqueue(Command("a")));
        Assert.True(_worker.Enqueue(Command("b")));
        Assert.True(_worker.Enqueue(Command("c")));
        Assert.True(_worker.WaitUntilIdle(TimeSpan.FromSeconds(5)));
        Assert.Equal(["a", "b", "c"], _log);
    }

    [Fact]
    public void Enqueue_DoesNotBlock_WhenCommandIsSlow()
    {
        _gate.Reset();
        var started = DateTime.UtcNow;
        Assert.True(_worker.Enqueue(Command("a")));
        Assert.True(_worker.Enqueue(Command("b")));
        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(1));
        Assert.False(_worker.WaitUntilIdle(TimeSpan.FromMilliseconds(100)));
        _gate.Set();
        Assert.True(_worker.WaitUntilIdle(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void FullQueue_RejectsNewCommand_AndRecovers()
    {
        _gate.Reset();
        // Az első parancs az ütemezéstől függően már futhat vagy még a sorban lehet. Emiatt további 63 vagy 64 parancs
        // fér el, és a teszt mindkét helyes esetet elfogadja.
        Assert.True(_worker.Enqueue(Command("x")));
        int accepted = 0;
        for (int i = 0; i < KeyboardWorker.Capacity + 5; i++)
            if (_worker.Enqueue(Command("y"))) accepted++;
        Assert.InRange(accepted, KeyboardWorker.Capacity - 1, KeyboardWorker.Capacity);
        _gate.Set();
        Assert.True(_worker.WaitUntilIdle(TimeSpan.FromSeconds(5)));
        Assert.True(_worker.Enqueue(Command("z")));
        Assert.True(_worker.WaitUntilIdle(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void ExceptionInCommand_DoesNotStopWorker()
    {
        Assert.True(_worker.Enqueue(() => throw new InvalidOperationException()));
        Assert.True(_worker.Enqueue(Command("a")));
        Assert.True(_worker.WaitUntilIdle(TimeSpan.FromSeconds(5)));
        Assert.Equal(["a"], _log);
    }
}
