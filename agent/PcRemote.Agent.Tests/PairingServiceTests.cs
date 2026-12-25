using System.Net;
using System.Net.NetworkInformation;
using PcRemote.Agent.Pairing;

namespace PcRemote.Agent.Tests;

public class PairingServiceTests
{
    private DateTimeOffset _now = new(2026, 10, 25, 12, 0, 0, TimeSpan.Zero);
    private PairingService Service() => new(() => _now);

    [Fact]
    public void Token_IsValidOnce()
    {
        var s = Service();
        var (token, _) = s.NewToken();
        Assert.True(s.TryConsume(token));
        Assert.False(s.TryConsume(token));
    }

    [Fact]
    public void Token_ExpiresAfter120Seconds()
    {
        var s = Service();
        var (token, expires) = s.NewToken();
        Assert.Equal(_now.AddSeconds(120), expires);
        _now = _now.AddSeconds(119);
        Assert.True(s.TryConsume(token));

        var (late, _) = s.NewToken();
        _now = _now.AddSeconds(120);
        Assert.False(s.TryConsume(late));
    }

    [Fact]
    public void NewToken_InvalidatesPrevious_AndCancelInvalidatesCurrent()
    {
        var s = Service();
        var (first, _) = s.NewToken();
        var (second, _) = s.NewToken();
        Assert.False(s.TryConsume(first));
        s.Cancel();
        Assert.False(s.TryConsume(second));
    }

    [Theory]
    [InlineData("")]
    [InlineData("nem base64url!")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAA")]
    public void WrongToken_IsRejected(string token)
    {
        var s = Service();
        s.NewToken();
        Assert.False(s.TryConsume(token));
    }

    [Fact]
    public void Token_Is16RandomBytes_Base64Url()
    {
        var (token, _) = Service().NewToken();
        Assert.Equal(22, token.Length);
        Assert.DoesNotContain('+', token);
        Assert.DoesNotContain('/', token);
        Assert.NotEqual(token, Service().NewToken().Token);
    }

    [Fact]
    public void QrContent_MatchesSpec_AndEncodesName()
    {
        var content = PairingService.QrContent(["192.168.1.10", "10.0.0.5"], 47800, "ab12", "q9X", "DESKTOP-KH Ház");
        Assert.Equal("pcremote://pair?v=1&h=192.168.1.10,10.0.0.5&p=47800&fp=ab12&t=q9X&n=DESKTOP-KH%20H%C3%A1z", content);
    }

    private static NetInterfaceInfo If(string name, NetworkInterfaceType type, string ip, bool up = true, string? desc = null) =>
        new(name, desc ?? name, type, up, [IPAddress.Parse(ip)]);

    [Fact]
    public void SelectAddresses_SkipsVirtualAndDown_OrdersWifiEthernetOther_MaxThree()
    {
        var list = PairingService.SelectAddresses([
            If("Ethernet", NetworkInterfaceType.Ethernet, "192.168.1.20"),
            If("vEthernet (WSL)", NetworkInterfaceType.Ethernet, "172.20.0.1"),
            If("Wi-Fi", NetworkInterfaceType.Wireless80211, "192.168.1.10"),
            If("Bluetooth hálózati kapcsolat", NetworkInterfaceType.Ethernet, "10.1.1.1"),
            If("Ethernet 2", NetworkInterfaceType.Ethernet, "10.0.0.9", up: false),
            If("Mobil", NetworkInterfaceType.Ppp, "10.64.0.2"),
            If("Ethernet 3", NetworkInterfaceType.Ethernet, "192.168.56.1", desc: "VirtualBox Host-Only Ethernet Adapter"),
            If("Loopback", NetworkInterfaceType.Loopback, "127.0.0.1"),
            If("Ethernet 4", NetworkInterfaceType.Ethernet, "10.10.10.10"),
        ]);
        Assert.Equal(["192.168.1.10", "192.168.1.20", "10.10.10.10"], list);
    }

    [Fact]
    public void SelectAddresses_IgnoresIpv6()
    {
        var list = PairingService.SelectAddresses([
            new NetInterfaceInfo("Wi-Fi", "Wi-Fi", NetworkInterfaceType.Wireless80211, true,
                [IPAddress.Parse("fe80::1"), IPAddress.Parse("192.168.0.7")])
        ]);
        Assert.Equal(["192.168.0.7"], list);
    }
}
