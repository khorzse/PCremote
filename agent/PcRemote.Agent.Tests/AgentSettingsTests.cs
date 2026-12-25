using PcRemote.Agent.Storage;

namespace PcRemote.Agent.Tests;

public sealed class AgentSettingsTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private string FilePath => Path.Combine(_dir.Path, "settings.json");

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void MissingFile_GivesDefaults()
    {
        Assert.Equal(new AgentSettingsData(47800, false), AgentSettings.Load(FilePath));
    }

    [Fact]
    public void SaveAndLoad_RoundTrips()
    {
        AgentSettings.Save(FilePath, new AgentSettingsData(48000, true));
        Assert.Equal(new AgentSettingsData(48000, true), AgentSettings.Load(FilePath));
        Assert.Contains("\"port\": 48000", File.ReadAllText(FilePath));
    }

    [Theory]
    [InlineData("""{"port":0,"autoStart":true}""")]
    [InlineData("""{"port":70000}""")]
    public void InvalidPort_FallsBackToDefault_KeepingOtherValues(string json)
    {
        Directory.CreateDirectory(_dir.Path);
        File.WriteAllText(FilePath, json);
        Assert.Equal(47800, AgentSettings.Load(FilePath).Port);
    }

    [Fact]
    public void CorruptFile_IsKeptAside_AndDefaultsAreUsed()
    {
        Directory.CreateDirectory(_dir.Path);
        File.WriteAllText(FilePath, "{ nem json");
        Assert.Equal(new AgentSettingsData(), AgentSettings.Load(FilePath));
        Assert.Equal("{ nem json", File.ReadAllText(FilePath + ".bad"));
    }

    [Fact]
    public void AutoStart_CommandIsQuotedPath()
    {
        Assert.Equal("\"C:\\Program Files\\PcRemote\\PcRemote.Agent.exe\"", AutoStart.CommandFor(@"C:\Program Files\PcRemote\PcRemote.Agent.exe"));
    }

    [Theory]
    [InlineData(@"C:\Private\pc-remote\agent\PcRemote.Agent\bin\Debug\net10.0-windows\PcRemote.Agent.exe", true)]
    [InlineData(@"C:\src\agent\PcRemote.Agent\BIN\RELEASE\net10.0-windows\PcRemote.Agent.exe", true)]
    [InlineData(@"C:\Users\k\AppData\Local\Programs\PcRemote\PcRemote.Agent.exe", false)]
    public void AutoStart_RecognisesDevelopmentBuild(string path, bool expected)
    {
        Assert.Equal(expected, AutoStart.IsDevelopmentBuild(path));
    }

    [Fact]
    public void DeviceStore_RaisesChanged_OnRegisterAndRemove()
    {
        var store = new DeviceStore(Path.Combine(_dir.Path, "devices.json"));
        int changes = 0;
        store.Changed += () => changes++;
        store.Register("id-1", "Telefon");
        store.Remove("id-1");
        Assert.Equal(2, changes);
    }
}
