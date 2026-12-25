namespace PcRemote.Agent.Net;

public enum NetworkCategory { Public, Private, Domain }

public sealed record ConnectedNetwork(Guid Id, string Name, NetworkCategory Category, IReadOnlyList<Guid> AdapterIds);

public sealed record NetworkAdvice(IReadOnlyList<ConnectedNetwork> Blocking, IReadOnlyList<ConnectedNetwork> NewWarnings);

// Ha a PC hálózata nem Magán profilú, külön figyelmeztetést adunk, mert a tűzfal ilyenkor nem engedi be a telefont.
// Ugyanarról az állapotról csak egyszer szólunk.
public sealed class NetworkProfileAdvisor
{
    public const int MaxBalloonText = 255;
    private const int MaxName = 40;

    private readonly HashSet<(Guid, NetworkCategory)> _warned = [];

    // Csak a telefon felé ténylegesen használható hálózati adapterek profilja számít. A Hyper-V, WSL és más virtuális
    // hálózatok így nem okoznak téves figyelmeztetést.
    public NetworkAdvice Update(IEnumerable<ConnectedNetwork> networks, IReadOnlySet<Guid> usableAdapters)
    {
        var blocking = networks
            .Where(n => n.Category != NetworkCategory.Private && n.AdapterIds.Any(usableAdapters.Contains))
            .OrderBy(n => n.Name, StringComparer.CurrentCulture)
            .ToList();
        var keys = blocking.Select(n => (n.Id, n.Category)).ToHashSet();
        var fresh = blocking.Where(n => !_warned.Contains((n.Id, n.Category))).ToList();
        _warned.IntersectWith(keys);
        _warned.UnionWith(keys);
        return new NetworkAdvice(blocking, fresh);
    }

    public const string BalloonTitle = "A telefon nem éri el a PC-t";

    public static string BalloonText(ConnectedNetwork n) => n.Category == NetworkCategory.Domain
        ? $"A(z) „{Short(n.Name)}” tartományi hálózat. A PC távirányító tűzfal-szabálya csak magánhálózaton engedi be a telefont, a profilt pedig valószínűleg csak a rendszergazda állíthatja át."
        : $"A(z) „{Short(n.Name)}” hálózat Nyilvános, ezért a tűzfal nem engedi be a telefont. Állítsd Magánra: Beállítások → Hálózat és internet → a hálózat tulajdonságai → Hálózati profil típusa: Magán.";

    public static string MenuText(ConnectedNetwork n) => n.Category == NetworkCategory.Domain
        ? $"⚠ Tartományi hálózat: {Short(n.Name)} – a telefon nem éri el"
        : $"⚠ Nyilvános hálózat: {Short(n.Name)} – állítsd Magánra…";

    private static string Short(string name) => name.Length <= MaxName ? name : name[..(MaxName - 1)] + "…";
}
