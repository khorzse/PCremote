using System.Text.Json;
using PcRemote.Agent.Logging;
using PcRemote.Agent.Protocol;
using PcRemote.Agent.Storage;

namespace PcRemote.Agent.Pairing;

public readonly record struct AuthResult(string? Line, bool Close, PairedDevice? Device);

// Hitelesítés előtt csak PAIR, HELLO vagy BYE fogadható el. Minden más üzenet elutasításra kerül, a token és a titok
// pedig soha nem kerül naplóba.
public sealed class Authenticator(PairingService pairing, DeviceStore devices, string agentName)
{
    private const int MaxDeviceIdLength = 64;

    public AuthResult Handle(string line)
    {
        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("type", out var type)
                || type.ValueKind != JsonValueKind.String)
                return Fail(ErrorCodes.BadMessage, "Hiányzó type mező.");

            switch (type.GetString())
            {
                case "PAIR": return Pair(root);
                case "HELLO": return Hello(root);
                case "BYE": return new AuthResult(null, true, null);
                default: return Fail(ErrorCodes.NotAuthenticated, "Előbb PAIR vagy HELLO kell.");
            }
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return Fail(ErrorCodes.BadMessage, "Érvénytelen üzenet.");
        }
    }

    private AuthResult Pair(JsonElement root)
    {
        if (root.GetProperty("proto").GetInt32() != Messages.ProtocolVersion) return Fail(ErrorCodes.ProtoMismatch, "Nem támogatott protokollverzió.");
        var token = root.GetProperty("token").GetString() ?? throw new FormatException();
        var deviceId = DeviceId(root);
        var name = root.GetProperty("deviceName").GetString() ?? throw new FormatException();
        if (string.IsNullOrWhiteSpace(name)) name = "Ismeretlen eszköz";
        if (!pairing.TryConsume(token))
        {
            FileLog.Warn("Párosítás: érvénytelen, lejárt vagy már felhasznált token.");
            return Fail(ErrorCodes.TokenInvalid, "A párosító kód érvénytelen vagy lejárt.");
        }
        var secret = devices.Register(deviceId, name);
        var device = devices.Devices.First(d => d.DeviceId == deviceId);
        FileLog.Info($"Párosítva: {device.Name}");
        pairing.NotifyPaired(device.Name);
        return new AuthResult(Messages.PairOk(secret, agentName), false, device);
    }

    private AuthResult Hello(JsonElement root)
    {
        if (root.GetProperty("proto").GetInt32() != Messages.ProtocolVersion) return Fail(ErrorCodes.ProtoMismatch, "Nem támogatott protokollverzió.");
        var deviceId = DeviceId(root);
        var secret = root.GetProperty("secret").GetString() ?? throw new FormatException();
        var device = devices.Verify(deviceId, secret);
        if (device is null)
        {
            FileLog.Warn("Hitelesítés sikertelen: ismeretlen eszköz vagy hibás titok.");
            return Fail(ErrorCodes.AuthFailed, "Ismeretlen eszköz vagy hibás titok.");
        }
        return new AuthResult(Messages.HelloOk(agentName), false, device);
    }

    private static string DeviceId(JsonElement root)
    {
        var id = root.GetProperty("deviceId").GetString();
        if (string.IsNullOrWhiteSpace(id) || id.Length > MaxDeviceIdLength) throw new FormatException();
        return id;
    }

    private static AuthResult Fail(string code, string message) => new(Messages.Error(code, message), true, null);
}
