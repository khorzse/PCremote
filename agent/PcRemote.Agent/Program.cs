using PcRemote.Agent.Logging;

namespace PcRemote.Agent;

static class Program
{
    [STAThread]
    static void Main()
    {
        using var mutex = new Mutex(true, "PcRemoteAgent", out bool created);
        if (!created) return;

        ApplicationConfiguration.Initialize();

        TrayApp app;
        try
        {
            app = new TrayApp();
        }
        catch (Exception e)
        {
            FileLog.Error($"Indítási hiba: {e}");
            MessageBox.Show($"Az ügynök nem indult el:\n{e.Message}", "PC távirányító",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        Application.Run(app);
    }
}
