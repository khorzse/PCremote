using PcRemote.Agent.Net;
using PcRemote.Agent.Storage;
using PcRemote.Agent.Ui;

namespace PcRemote.Agent.Pairing;

public sealed class DevicesWindow : Form
{
    private readonly DeviceStore _devices;
    private readonly TlsServer _server;
    private readonly ListView _list = new()
    {
        View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false,
        Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10)
    };
    private readonly Button _forget = new() { Text = "Elfelejtés", AutoSize = true, Enabled = false };

    public DevicesWindow(DeviceStore devices, TlsServer server)
    {
        _devices = devices;
        _server = server;
        Text = "PC távirányító – párosított eszközök";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(620, 320);

        _list.Columns.Add("Név", 240);
        _list.Columns.Add("Párosítva", 160);
        _list.Columns.Add("Utoljára látva", 160);
        _list.SelectedIndexChanged += (_, _) => _forget.Enabled = _list.SelectedItems.Count == 1;
        _forget.Click += (_, _) => ForgetSelected();

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        buttons.Controls.Add(_forget);
        var heading = new Label
        {
            Text = "Párosított eszközök", Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 8, 8, 4),
            Font = new Font("Segoe UI Semibold", 12), Tag = "heading"
        };
        Controls.Add(_list);
        Controls.Add(heading);
        Controls.Add(buttons);
        WindowTheme.Attach(this);

        _devices.Changed += OnChanged;
        FormClosed += (_, _) => _devices.Changed -= OnChanged;
        Load += (_, _) => Fill();
    }

    private void Fill()
    {
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var d in _devices.Devices.OrderBy(d => d.Name))
        {
            var item = new ListViewItem([d.Name, Local(d.PairedAt), d.LastSeen is { } seen ? Local(seen) : "–"]) { Tag = d.DeviceId };
            _list.Items.Add(item);
        }
        _list.EndUpdate();
        _forget.Enabled = false;
    }

    private void ForgetSelected()
    {
        if (_list.SelectedItems.Count != 1 || _list.SelectedItems[0].Tag is not string id) return;
        var name = _list.SelectedItems[0].Text;
        var answer = MessageBox.Show(this,
            $"Elfelejted ezt az eszközt: {name}?\nUtána csak új párosítással tud kapcsolódni.",
            "Eszköz elfelejtése", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes) return;
        _devices.Remove(id);
        _server.CloseDevice(id);
    }

    private void OnChanged()
    {
        if (IsHandleCreated) BeginInvoke(Fill);
    }

    private static string Local(DateTimeOffset t) => t.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
}
