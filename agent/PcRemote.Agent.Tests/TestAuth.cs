using PcRemote.Agent.Pairing;
using PcRemote.Agent.Storage;

namespace PcRemote.Agent.Tests;

public sealed class TestAuth : IDisposable
{
    private readonly TempDirectory _dir = new();

    public PairingService Pairing { get; } = new();

    public DeviceStore Devices { get; }

    public Authenticator Authenticator { get; }

    public string DeviceId { get; } = "teszt-eszkoz-1";
    public string Secret { get; }

    public TestAuth()
    {
        Devices = new DeviceStore(Path.Combine(_dir.Path, "devices.json"));
        Authenticator = new Authenticator(Pairing, Devices, "TESZT-PC");
        Secret = Devices.Register(DeviceId, "Teszttelefon");
    }

    public string HelloLine => $$"""{"type":"HELLO","deviceId":"{{DeviceId}}","secret":"{{Secret}}","proto":1}""";

    public void Dispose() => _dir.Dispose();
}
