namespace PcRemote.Agent.Ui;

public static class AppIcons
{
    public static Icon App { get; } = Load("PcRemote.app.ico", SystemInformation.IconSize);

    public static Icon TrayConnected { get; } = Load("PcRemote.app.ico", SystemInformation.SmallIconSize);

    public static Icon TrayIdle { get; } = Load("PcRemote.tray-idle.ico", SystemInformation.SmallIconSize);

    private static Icon Load(string name, Size size)
    {
        using var stream = typeof(AppIcons).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Hiányzó ikonerőforrás: {name}");
        return new Icon(stream, size);
    }
}
