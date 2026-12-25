using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using PcRemote.Agent.Pairing;

namespace PcRemote.Agent.Net;

public static class NetworkProfiles
{
    public static IReadOnlyList<ConnectedNetwork> Query()
    {
        var result = new List<ConnectedNetwork>();
        try
        {
            var manager = (INetworkListManager)new NetworkListManager();
            var networks = manager.GetNetworks(NlmEnumNetworkConnected);
            var one = new INetwork[1];
            while (networks.Next(1, one, out var fetched) == 0 && fetched == 1)
            {
                var n = one[0];
                var adapters = new List<Guid>();
                var connections = n.GetNetworkConnections();
                var c = new INetworkConnection[1];
                while (connections.Next(1, c, out var got) == 0 && got == 1) adapters.Add(c[0].GetAdapterId());
                var category = n.GetCategory() switch
                {
                    1 => NetworkCategory.Private,
                    2 => NetworkCategory.Domain,
                    _ => NetworkCategory.Public
                };
                result.Add(new ConnectedNetwork(n.GetNetworkId(), n.GetName(), category, adapters));
            }
        }
        catch (Exception e) when (e is COMException or InvalidCastException) { }
        return result;
    }

    public static IReadOnlySet<Guid> UsableAdapters() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => PairingService.IsCandidate(new NetInterfaceInfo(n.Name, n.Description, n.NetworkInterfaceType,
            n.OperationalStatus == OperationalStatus.Up, [])))
        .Select(n => Guid.TryParse(n.Id, out var id) ? id : Guid.Empty)
        .Where(id => id != Guid.Empty)
        .ToHashSet();

    private const int NlmEnumNetworkConnected = 1;

    // A COM-felület metódusait a Windows fejlécben szereplő sorrendben kell felsorolni, mert a hívás sorszám alapján
    // történik. A nem használt tagok ezért helykitöltőként is szükségesek.
    [ComImport, Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B")]
    private class NetworkListManager;

    [ComImport, Guid("DCB00000-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface INetworkListManager
    {
        IEnumNetworks GetNetworks(int flags);
    }

    [ComImport, Guid("DCB00003-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface IEnumNetworks
    {
        [return: MarshalAs(UnmanagedType.Interface)] object GetNewEnum();
        [PreserveSig] int Next(uint count, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] INetwork[] items, out uint fetched);
    }

    [ComImport, Guid("DCB00002-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface INetwork
    {
        [return: MarshalAs(UnmanagedType.BStr)] string GetName();
        void SetName([MarshalAs(UnmanagedType.BStr)] string name);
        [return: MarshalAs(UnmanagedType.BStr)] string GetDescription();
        void SetDescription([MarshalAs(UnmanagedType.BStr)] string description);
        Guid GetNetworkId();
        int GetDomainType();
        IEnumNetworkConnections GetNetworkConnections();
        void GetTimeCreatedAndConnected(out uint createdLow, out uint createdHigh, out uint connectedLow, out uint connectedHigh);
        [return: MarshalAs(UnmanagedType.VariantBool)] bool GetIsConnectedToInternet();
        [return: MarshalAs(UnmanagedType.VariantBool)] bool GetIsConnected();
        int GetConnectivity();
        int GetCategory();
    }

    [ComImport, Guid("DCB00006-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface IEnumNetworkConnections
    {
        [return: MarshalAs(UnmanagedType.Interface)] object GetNewEnum();
        [PreserveSig] int Next(uint count, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] INetworkConnection[] items, out uint fetched);
    }

    [ComImport, Guid("DCB00005-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface INetworkConnection
    {
        INetwork GetNetwork();
        [return: MarshalAs(UnmanagedType.VariantBool)] bool GetIsConnectedToInternet();
        [return: MarshalAs(UnmanagedType.VariantBool)] bool GetIsConnected();
        int GetConnectivity();
        Guid GetConnectionId();
        Guid GetAdapterId();
    }
}
