using System.Diagnostics;
using System.Net;
using PcRemote.Agent.Commands;
using PcRemote.Agent.Logging;
using PcRemote.Agent.Net;
using PcRemote.Agent.Pairing;
using PcRemote.Agent.Protocol;
using PcRemote.Agent.Storage;
using PcRemote.Agent.Ui;

namespace PcRemote.Agent;

public sealed class TrayApp : ApplicationContext
{
    public static readonly string DataDirectory =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PcRemote");

    private readonly NotifyIcon _icon;
    private readonly TlsServer _server;
    private readonly PairingService _pairing = new();
    private readonly DeviceStore _devices;
    private readonly ToolStripMenuItem _status = new("Várakozás kapcsolatra") { Enabled = false };
    private readonly ToolStripMenuItem _autoStart = new("Indítás a Windows-zal");
    private readonly ToolStripMenuItem _networkWarning = new() { Visible = false };
    private readonly NetworkProfileAdvisor _networkAdvisor = new();
    private readonly System.Windows.Forms.Timer _networkTimer = new() { Interval = 5000 };
    private bool _networkBalloon;
    private readonly Control _ui = new();
    private readonly string _fingerprint;
    private readonly string _settingsPath = Path.Combine(DataDirectory, "settings.json");
    private AgentSettingsData _settings;
    private QrWindow? _qrWindow;
    private DevicesWindow? _devicesWindow;

    public TrayApp()
    {
        FileLog.Init(DataDirectory);
        var certificate = CertificateStore.LoadOrCreate(DataDirectory);
        _fingerprint = CertificateStore.Fingerprint(certificate);
        FileLog.Info($"Ügynök indul, tanúsítvány-ujjlenyomat: {_fingerprint}");

        _settings = AgentSettings.Load(_settingsPath) with { AutoStart = AutoStart.IsEnabled() };
        AgentSettings.Save(_settingsPath, _settings);

        _devices = new DeviceStore(Path.Combine(DataDirectory, "devices.json"));
        var authenticator = new Authenticator(_pairing, _devices, Environment.MachineName);
        _server = new TlsServer(certificate, IPAddress.Any, _settings.Port, new InputInjector(), authenticator);
        _server.ConnectionChanged += name => _ui.BeginInvoke(() => ShowConnection(name));
        _pairing.Paired += name => _ui.BeginInvoke(() => ShowBalloon("PC távirányító", $"Párosítva: {name}", ToolTipIcon.Info, network: false));
        // A BeginInvoke használata előtt a segédvezérlő ablakleíróját még a UI-szálon létrehozzuk. Így a
        // háttéresemények biztosan a megfelelő üzenetciklusba kerülnek.
        _ = _ui.Handle;
        _server.Start();

        _autoStart.Checked = _settings.AutoStart;
        _autoStart.Click += (_, _) => ToggleAutoStart();

        var menu = new ContextMenuStrip();
        menu.Items.Add(_status);
        _networkWarning.Click += (_, _) => OpenNetworkSettings();
        menu.Items.Add(_networkWarning);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Új eszköz párosítása…", null, (_, _) => OpenQrWindow());
        menu.Items.Add("Párosított eszközök…", null, (_, _) => OpenDevicesWindow());
        menu.Items.Add(_autoStart);
        menu.Items.Add("Napló megnyitása", null, (_, _) => OpenLog());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Kilépés", null, (_, _) => ExitThread());

        _icon = new NotifyIcon
        {
            Icon = AppIcons.TrayIdle,
            Text = "PC távirányító – Várakozás kapcsolatra",
            ContextMenuStrip = menu,
            Visible = true
        };
        _icon.BalloonTipClicked += (_, _) => { if (_networkBalloon) OpenNetworkSettings(); };

        // A hálózati profilt indításkor és öt másodpercenként ellenőrizzük. Erre azért van szükség, mert a
        // Nyilvános–Magán váltás nem feltétlenül jár címváltozási eseménnyel.
        _networkTimer.Tick += (_, _) => CheckNetworkProfile();
        _networkTimer.Start();
        CheckNetworkProfile();
    }

    private void ShowConnection(string? deviceName)
    {
        var text = deviceName is null ? "Várakozás kapcsolatra" : $"Csatlakozva: {deviceName}";
        _status.Text = text;
        _icon.Icon = deviceName is null ? AppIcons.TrayIdle : AppIcons.TrayConnected;
        var tip = $"PC távirányító – {text}";
        // A tálcaikon súgója legfeljebb 127 karakter lehet. A hosszabb állapotszöveget levágjuk, különben a WinForms
        // kivételt dobna.
        _icon.Text = tip.Length > 127 ? tip[..127] : tip;
        if (deviceName is not null) ShowBalloon("PC távirányító", text, ToolTipIcon.Info, network: false);
    }

    private void CheckNetworkProfile()
    {
        var advice = _networkAdvisor.Update(NetworkProfiles.Query(), NetworkProfiles.UsableAdapters());
        _networkWarning.Visible = advice.Blocking.Count > 0;
        if (advice.Blocking.Count > 0) _networkWarning.Text = NetworkProfileAdvisor.MenuText(advice.Blocking[0]);
        foreach (var n in advice.NewWarnings)
        {
            FileLog.Warn($"A hálózat profilja nem Magán ({n.Category}): {n.Name}");
            ShowBalloon(NetworkProfileAdvisor.BalloonTitle, NetworkProfileAdvisor.BalloonText(n), ToolTipIcon.Warning, network: true);
        }
    }

    private void ShowBalloon(string title, string text, ToolTipIcon icon, bool network)
    {
        _networkBalloon = network;
        _icon.ShowBalloonTip(network ? 10000 : 3000, title, text, icon);
    }

    private static void OpenNetworkSettings()
    {
        Process.Start(new ProcessStartInfo("ms-settings:network") { UseShellExecute = true });
    }

    private void OpenQrWindow()
    {
        if (_qrWindow is { IsDisposed: false }) { _qrWindow.Activate(); return; }
        _qrWindow = new QrWindow(_pairing, _fingerprint, _settings.Port, Environment.MachineName);
        _qrWindow.Show();
    }

    private void OpenDevicesWindow()
    {
        if (_devicesWindow is { IsDisposed: false }) { _devicesWindow.Activate(); return; }
        _devicesWindow = new DevicesWindow(_devices, _server);
        _devicesWindow.Show();
    }

    private void ToggleAutoStart()
    {
        var exe = Environment.ProcessPath ?? Application.ExecutablePath;
        try
        {
            if (AutoStart.IsEnabled()) AutoStart.Disable();
            else
            {
                if (AutoStart.IsDevelopmentBuild(exe))
                    MessageBox.Show("Ez a fejlesztői változat (dotnet run). Az automatikus indításhoz a kiadott, telepített változatot használd; ha a fejlesztői mappa változik, a bejegyzés érvénytelen lesz.",
                        "PC távirányító", MessageBoxButtons.OK, MessageBoxIcon.Information);
                AutoStart.Enable(exe);
            }
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            FileLog.Warn($"Automatikus indítás beállítása sikertelen: {e.GetType().Name}");
        }
        _settings = _settings with { AutoStart = AutoStart.IsEnabled() };
        _autoStart.Checked = _settings.AutoStart;
        AgentSettings.Save(_settingsPath, _settings);
    }

    private static void OpenLog()
    {
        if (FileLog.FilePath is { } path && File.Exists(path))
            Process.Start("notepad.exe", $"\"{path}\"");
    }

    protected override void ExitThreadCore()
    {
        _networkTimer.Stop();
        _qrWindow?.Close();
        _devicesWindow?.Close();
        _server.Stop();
        FileLog.Info("Ügynök leáll");
        _icon.Visible = false;
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _icon.ContextMenuStrip?.Dispose();
            _icon.Dispose();
            _ui.Dispose();
            _networkTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}
