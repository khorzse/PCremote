using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PcRemote.Agent.Logging;

namespace PcRemote.Agent.Storage;

public sealed record PairedDevice(string DeviceId, string Name, string SecretHash, DateTimeOffset PairedAt, DateTimeOffset? LastSeen);

public sealed class DeviceStore
{
    public const int MaxNameLength = 64;

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly string _path;
    private readonly Func<DateTimeOffset> _now;
    private readonly object _lock = new();
    private List<PairedDevice> _devices;

    public event Action? Changed;

    public DeviceStore(string path, Func<DateTimeOffset>? now = null)
    {
        _path = path;
        _now = now ?? (() => DateTimeOffset.UtcNow);
        _devices = Load(path);
    }

    public IReadOnlyList<PairedDevice> Devices
    {
        get { lock (_lock) return _devices.ToList(); }
    }

    // Minden párosítás új, 32 bájtos titkot kap. A PC csak a SHA-256 kivonatát menti, maga a titok csak egyszer kerül
    // vissza a telefonnak.
    public string Register(string deviceId, string name)
    {
        var secret = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var clean = name.Trim();
        if (clean.Length > MaxNameLength) clean = clean[..MaxNameLength];
        lock (_lock)
        {
            _devices.RemoveAll(d => d.DeviceId == deviceId);
            _devices.Add(new PairedDevice(deviceId, clean, Hash(secret), _now(), null));
            Save();
        }
        return secret;
    }

    // A HELLO titkának kivonatát állandó időben vetjük össze a tárolt értékkel. Ismeretlen eszköz és hibás titok
    // ugyanazt a hibát adja.
    public PairedDevice? Verify(string deviceId, string secret)
    {
        var given = SHA256.HashData(Encoding.UTF8.GetBytes(secret));
        lock (_lock)
        {
            var index = _devices.FindIndex(d => d.DeviceId == deviceId);
            if (index < 0) return null;
            byte[] stored;
            try { stored = Base64Url.DecodeFromChars(_devices[index].SecretHash); }
            catch (FormatException) { return null; }
            if (!CryptographicOperations.FixedTimeEquals(given, stored)) return null;
            _devices[index] = _devices[index] with { LastSeen = _now() };
            Save();
            return _devices[index];
        }
    }

    public bool Remove(string deviceId)
    {
        lock (_lock)
        {
            if (_devices.RemoveAll(d => d.DeviceId == deviceId) == 0) return false;
            Save();
            return true;
        }
    }

    public static string Hash(string secret) => Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    // A párosítási lista először ideiglenes fájlba íródik, és csak sikeres írás után cseréli le a régit. Egy
    // félbeszakadt mentés így nem rontja el a működő fájlt.
    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var tmp = _path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(_devices, Json));
        File.Move(tmp, _path, overwrite: true);
        Changed?.Invoke();
    }

    private static List<PairedDevice> Load(string path)
    {
        if (!File.Exists(path)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<PairedDevice>>(File.ReadAllText(path), Json) ?? [];
        }
        catch (JsonException)
        {
            var bad = path + ".bad";
            File.Copy(path, bad, overwrite: true);
            FileLog.Warn($"A devices.json sérült, félretéve: {Path.GetFileName(bad)}; üres eszközlistával indul.");
            return [];
        }
    }
}
