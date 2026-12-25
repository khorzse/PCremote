using Microsoft.Win32;

namespace PcRemote.Agent;

public static class AutoStart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string ValueName = "PcRemote";

    public static string CommandFor(string exePath) => $"\"{exePath}\"";

    public static bool IsDevelopmentBuild(string exePath) =>
        exePath.Contains(@"\bin\Debug\", StringComparison.OrdinalIgnoreCase)
        || exePath.Contains(@"\bin\Release\", StringComparison.OrdinalIgnoreCase);

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string;
    }

    public static void Enable(string exePath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        key.SetValue(ValueName, CommandFor(exePath));
    }

    public static void Disable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        key?.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
