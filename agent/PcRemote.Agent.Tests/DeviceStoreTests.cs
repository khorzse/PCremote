using PcRemote.Agent.Storage;

namespace PcRemote.Agent.Tests;

public sealed class DeviceStoreTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private string FilePath => Path.Combine(_dir.Path, "devices.json");

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Register_StoresOnlyHash_AndVerifyAcceptsSecret()
    {
        var store = new DeviceStore(FilePath);
        var secret = store.Register("id-1", "Xiaomi 2201123G");
        Assert.Equal(43, secret.Length);
        var json = File.ReadAllText(FilePath);
        Assert.DoesNotContain(secret, json);
        Assert.Contains(DeviceStore.Hash(secret), json);
        Assert.NotNull(store.Verify("id-1", secret));
    }

    [Fact]
    public void Verify_RejectsWrongSecretAndUnknownDevice()
    {
        var store = new DeviceStore(FilePath);
        var secret = store.Register("id-1", "Telefon");
        Assert.Null(store.Verify("id-1", secret + "x"));
        Assert.Null(store.Verify("id-2", secret));
    }

    [Fact]
    public void Devices_SurviveReload_AndLastSeenUpdatesOnVerify()
    {
        var t = new DateTimeOffset(2026, 10, 25, 10, 0, 0, TimeSpan.Zero);
        var store = new DeviceStore(FilePath, () => t);
        var secret = store.Register("id-1", "Telefon");
        Assert.Null(store.Devices[0].LastSeen);

        t = t.AddHours(1);
        store.Verify("id-1", secret);
        var reloaded = new DeviceStore(FilePath);
        var d = Assert.Single(reloaded.Devices);
        Assert.Equal("Telefon", d.Name);
        Assert.Equal(new DateTimeOffset(2026, 10, 25, 10, 0, 0, TimeSpan.Zero), d.PairedAt);
        Assert.Equal(t, d.LastSeen);
        Assert.NotNull(reloaded.Verify("id-1", secret));
    }

    [Fact]
    public void Register_SameDevice_ReplacesEntryAndOldSecret()
    {
        var store = new DeviceStore(FilePath);
        var old = store.Register("id-1", "Telefon");
        var fresh = store.Register("id-1", "Telefon új néven");
        Assert.Single(store.Devices);
        Assert.Null(store.Verify("id-1", old));
        Assert.NotNull(store.Verify("id-1", fresh));
    }

    [Fact]
    public void Register_TrimsAndTruncatesName()
    {
        var store = new DeviceStore(FilePath);
        store.Register("id-1", "  " + new string('a', 100) + "  ");
        Assert.Equal(DeviceStore.MaxNameLength, store.Devices[0].Name.Length);
    }

    [Fact]
    public void Remove_ForgetsDevice()
    {
        var store = new DeviceStore(FilePath);
        var secret = store.Register("id-1", "Telefon");
        Assert.True(store.Remove("id-1"));
        Assert.False(store.Remove("id-1"));
        Assert.Null(store.Verify("id-1", secret));
        Assert.Empty(new DeviceStore(FilePath).Devices);
    }

    [Fact]
    public void CorruptFile_IsKeptAside_AndStoreStartsEmpty()
    {
        Directory.CreateDirectory(_dir.Path);
        File.WriteAllText(FilePath, "{ ez nem json");
        var store = new DeviceStore(FilePath);
        Assert.Empty(store.Devices);
        Assert.Equal("{ ez nem json", File.ReadAllText(FilePath + ".bad"));
    }
}
