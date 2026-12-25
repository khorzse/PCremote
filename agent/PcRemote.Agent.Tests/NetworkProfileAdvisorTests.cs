using PcRemote.Agent.Net;

namespace PcRemote.Agent.Tests;

public sealed class NetworkProfileAdvisorTests
{
    private static readonly Guid WifiAdapter = Guid.NewGuid();
    private static readonly Guid VirtualAdapter = Guid.NewGuid();
    private static readonly IReadOnlySet<Guid> Usable = new HashSet<Guid> { WifiAdapter };
    private static readonly Guid HomeId = Guid.NewGuid();

    private static ConnectedNetwork Home(NetworkCategory c) => new(HomeId, "Otthoni Wi-Fi", c, [WifiAdapter]);

    [Fact]
    public void PrivateNetwork_NoWarning()
    {
        var advice = new NetworkProfileAdvisor().Update([Home(NetworkCategory.Private)], Usable);
        Assert.Empty(advice.Blocking);
        Assert.Empty(advice.NewWarnings);
    }

    [Fact]
    public void PublicNetwork_WarnsOnce_ButStaysBlocking()
    {
        var advisor = new NetworkProfileAdvisor();
        var first = advisor.Update([Home(NetworkCategory.Public)], Usable);
        var second = advisor.Update([Home(NetworkCategory.Public)], Usable);
        Assert.Single(first.NewWarnings);
        Assert.Empty(second.NewWarnings);
        Assert.Single(second.Blocking);
    }

    [Fact]
    public void SwitchedToPrivate_ThenBackToPublic_WarnsAgain()
    {
        var advisor = new NetworkProfileAdvisor();
        advisor.Update([Home(NetworkCategory.Public)], Usable);
        var fixedUp = advisor.Update([Home(NetworkCategory.Private)], Usable);
        var again = advisor.Update([Home(NetworkCategory.Public)], Usable);
        Assert.Empty(fixedUp.Blocking);
        Assert.Single(again.NewWarnings);
    }

    [Fact]
    public void Disconnected_ThenReconnected_WarnsAgain()
    {
        var advisor = new NetworkProfileAdvisor();
        advisor.Update([Home(NetworkCategory.Public)], Usable);
        advisor.Update([], Usable);
        Assert.Single(advisor.Update([Home(NetworkCategory.Public)], Usable).NewWarnings);
    }

    [Fact]
    public void VirtualAdapterNetwork_Ignored()
    {
        var wsl = new ConnectedNetwork(Guid.NewGuid(), "Azonosítatlan hálózat", NetworkCategory.Public, [VirtualAdapter]);
        var advice = new NetworkProfileAdvisor().Update([wsl, Home(NetworkCategory.Private)], Usable);
        Assert.Empty(advice.Blocking);
    }

    [Fact]
    public void DomainNetwork_WarnsWithDomainText()
    {
        var advice = new NetworkProfileAdvisor().Update([Home(NetworkCategory.Domain)], Usable);
        var n = Assert.Single(advice.NewWarnings);
        Assert.Contains("tartományi", NetworkProfileAdvisor.BalloonText(n));
        Assert.StartsWith("⚠ Tartományi", NetworkProfileAdvisor.MenuText(n));
    }

    [Fact]
    public void PublicText_TellsHowToSwitchToPrivate()
    {
        var text = NetworkProfileAdvisor.BalloonText(Home(NetworkCategory.Public));
        Assert.Contains("„Otthoni Wi-Fi”", text);
        Assert.Contains("Hálózati profil típusa: Magán", text);
    }

    [Theory]
    [InlineData(NetworkCategory.Public)]
    [InlineData(NetworkCategory.Domain)]
    public void LongNetworkName_TextFitsBalloonLimit(NetworkCategory category)
    {
        var n = new ConnectedNetwork(Guid.NewGuid(), new string('x', 200), category, [WifiAdapter]);
        Assert.True(NetworkProfileAdvisor.BalloonText(n).Length <= NetworkProfileAdvisor.MaxBalloonText);
        Assert.True(NetworkProfileAdvisor.MenuText(n).Length < 100);
    }
}
