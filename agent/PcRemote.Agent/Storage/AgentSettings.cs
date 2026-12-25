using System.Text.Json;
using PcRemote.Agent.Logging;
using PcRemote.Agent.Protocol;

namespace PcRemote.Agent.Storage;

public sealed record AgentSettingsData(int Port = Messages.DefaultPort, bool AutoStart = false);

public static class AgentSettings
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static AgentSettingsData Load(string path)
    {
        if (!File.Exists(path)) return new AgentSettingsData();
        try
        {
            var data = JsonSerializer.Deserialize<AgentSettingsData>(File.ReadAllText(path), Json) ?? new AgentSettingsData();
            return data.Port is >= 1 and <= 65535 ? data : data with { Port = Messages.DefaultPort };
        }
        catch (JsonException)
        {
            File.Copy(path, path + ".bad", overwrite: true);
            FileLog.Warn("A settings.json sérült, félretéve: settings.json.bad; alapértékekkel indul.");
            return new AgentSettingsData();
        }
    }

    public static void Save(string path, AgentSettingsData data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(data, Json));
        File.Move(tmp, path, overwrite: true);
    }
}
