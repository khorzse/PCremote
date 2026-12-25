using PcRemote.Agent.Ui;
using QRCoder;

namespace PcRemote.Agent.Pairing;

public sealed class QrWindow : Form
{
    private readonly PairingService _pairing;
    private readonly string _fingerprint;
    private readonly int _port;
    private readonly string _agentName;
    private readonly PictureBox _qr = new() { SizeMode = PictureBoxSizeMode.AutoSize, Anchor = AnchorStyles.None };
    private readonly Label _info = new() { AutoSize = true, Font = new Font("Segoe UI", 11) };
    private readonly Label _countdown = new() { AutoSize = true, Font = new Font("Segoe UI", 11, FontStyle.Bold) };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    private DateTimeOffset _expiresAt;
    private string _content = "";
    private int _moduleSize = QrLayout.DefaultModuleSize;
    private int _modules;

    public QrWindow(PairingService pairing, string fingerprint, int port, string agentName)
    {
        _pairing = pairing;
        _fingerprint = fingerprint;
        _port = port;
        _agentName = agentName;

        Text = "PC távirányító – új eszköz párosítása";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(16);

        var newCode = new Button { Text = "Új kód", AutoSize = true };
        newCode.Click += (_, _) => RenewCode();
        var layout = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
        layout.Controls.AddRange([
            new Label { Text = "Olvasd be a QR-kódot a telefonon a PC távirányító alkalmazással.", AutoSize = true, Font = new Font("Segoe UI Semibold", 12), Tag = "heading" },
            _qr, _info, _countdown, newCode]);
        Controls.Add(layout);
        WindowTheme.Attach(this);

        _timer.Tick += (_, _) => Tick();
        _pairing.Paired += OnPaired;
        // A QR-ablak a tartalom betöltése után újraméri magát, és szükség esetén kisebb modullal rajzolja újra a kódot.
        // Így megjelenéskor már nem lóg ki a munkaterületről.
        Load += (_, _) => { RenewCode(); FitToScreen(); _timer.Start(); };
        FormClosed += (_, _) =>
        {
            _timer.Stop();
            _pairing.Paired -= OnPaired;
            _pairing.Cancel();
        };
    }

    private void RenewCode()
    {
        var addresses = PairingService.CurrentAddresses();
        var (token, expiresAt) = _pairing.NewToken();
        _expiresAt = expiresAt;
        _content = PairingService.QrContent(addresses, _port, _fingerprint, token, _agentName);
        DrawQr();

        _info.Text = $"PC neve: {_agentName}\n" +
                     (addresses.Count > 0 ? $"Cím: {string.Join(", ", addresses)}" : "Nincs használható hálózati cím – csatlakozz egy Wi-Fi-hez!") +
                     $"\nPort: {_port}";
        Tick();
    }

    private void DrawQr()
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(_content, QRCodeGenerator.ECCLevel.M);
        _modules = data.ModuleMatrix.Count;
        var png = new PngByteQRCode(data).GetGraphic(_moduleSize);
        _qr.Image?.Dispose();
        _qr.Image = Image.FromStream(new MemoryStream(png));
    }

    private void FitToScreen()
    {
        var area = Screen.FromControl(this).WorkingArea;
        PerformLayout();
        if (Height > area.Height)
        {
            var size = QrLayout.ModuleSize(area.Height - (Height - _qr.Height), _modules);
            if (size != _moduleSize) { _moduleSize = size; DrawQr(); PerformLayout(); }
        }
        Location = QrLayout.FitToWorkArea(area, Size);
    }

    private void Tick()
    {
        var left = (int)Math.Ceiling((_expiresAt - DateTimeOffset.UtcNow).TotalSeconds);
        if (left <= 0) { RenewCode(); return; }
        _countdown.Text = $"A kód még {left} másodpercig érvényes.";
    }

    private void OnPaired(string deviceName)
    {
        if (IsHandleCreated) BeginInvoke(Close);
    }
}
