using System.Buffers.Text;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace PcRemote.Agent.Pairing;

public sealed record NetInterfaceInfo(string Name, string Description, NetworkInterfaceType Type, bool IsUp,
    IReadOnlyList<IPAddress> Addresses);

public sealed class PairingService(Func<DateTimeOffset> now)
{
    public static readonly TimeSpan TokenLifetime = TimeSpan.FromSeconds(120);

    public const int MaxAddresses = 3;

    private readonly object _lock = new();
    private byte[]? _token;
    private DateTimeOffset _expiresAt;

    public event Action<string>? Paired;

    public PairingService() : this(() => DateTimeOffset.UtcNow) { }

    public (string Token, DateTimeOffset ExpiresAt) NewToken()
    {
        lock (_lock)
        {
            _token = RandomNumberGenerator.GetBytes(16);
            _expiresAt = now() + TokenLifetime;
            return (Base64Url.EncodeToString(_token), _expiresAt);
        }
    }

    public void Cancel()
    {
        lock (_lock) _token = null;
    }

    // A párosító token 16 véletlen bájt, 120 másodpercig él és csak egyszer használható. Sikeres ellenőrzés után
    // azonnal érvénytelenné válik.
    public bool TryConsume(string token)
    {
        byte[] given;
        try { given = Base64Url.DecodeFromChars(token); }
        catch (FormatException) { return false; }
        lock (_lock)
        {
            if (_token is null || now() >= _expiresAt) return false;
            if (!CryptographicOperations.FixedTimeEquals(given, _token)) return false;
            _token = null;
            return true;
        }
    }

    public void NotifyPaired(string deviceName) => Paired?.Invoke(deviceName);

    public static string QrContent(IReadOnlyList<string> hosts, int port, string fingerprint, string token, string agentName) =>
        $"pcremote://pair?v=1&h={string.Join(",", hosts)}&p={port}&fp={fingerprint}&t={token}&n={Uri.EscapeDataString(agentName)}";

    public static List<string> SelectAddresses(IEnumerable<NetInterfaceInfo> interfaces)
    {
        return interfaces
            .Where(IsCandidate)
            .OrderBy(i => i.Type switch
            {
                NetworkInterfaceType.Wireless80211 => 0,
                NetworkInterfaceType.Ethernet => 1,
                _ => 2
            })
            .SelectMany(i => i.Addresses)
            .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
            .Select(a => a.ToString())
            .Distinct()
            .Take(MaxAddresses)
            .ToList();
    }

    // A QR-kódba működő, nem loopback és nem ismert virtuális adapterhez tartozó IPv4-címek kerülnek. A Wi-Fi-címek
    // előnyt élveznek, és legfeljebb három címet adunk át.
    public static bool IsCandidate(NetInterfaceInfo i)
    {
        string[] skip = ["vEthernet", "VirtualBox", "VMware", "Hyper-V", "Bluetooth"];
        return i.IsUp && i.Type != NetworkInterfaceType.Loopback
            && !skip.Any(s => i.Name.Contains(s, StringComparison.OrdinalIgnoreCase)
                           || i.Description.Contains(s, StringComparison.OrdinalIgnoreCase));
    }

    public static List<string> CurrentAddresses() => SelectAddresses(
        NetworkInterface.GetAllNetworkInterfaces().Select(n => new NetInterfaceInfo(
            n.Name, n.Description, n.NetworkInterfaceType, n.OperationalStatus == OperationalStatus.Up,
            n.GetIPProperties().UnicastAddresses.Select(u => u.Address).ToList())));
}
