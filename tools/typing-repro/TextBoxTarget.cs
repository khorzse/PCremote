namespace TypingRepro;

internal interface ITarget
{
    string Name { get; }
    void Prepare();
    string ReadText();
    string Close();
}

internal sealed class TextBoxTarget : ITarget
{
    private readonly Form _form;
    private readonly TextBox _box;

    public string Name => "textbox";

    public TextBoxTarget(int stallMs)
    {
        var ready = new ManualResetEventSlim();
        Form? form = null; TextBox? box = null;
        var thread = new Thread(() =>
        {
            box = new TextBox { Multiline = true, AcceptsReturn = true, Dock = DockStyle.Fill, Font = new Font("Consolas", 14) };
            box.KeyPress += (_, e) => { if (e.KeyChar is ' ' or '\r') Thread.Sleep(stallMs); };
            form = new Form
            {
                Text = "PcRemote – gépelési teszt (ne nyúlj a billentyűzethez)",
                Width = 700, Height = 300, StartPosition = FormStartPosition.CenterScreen, TopMost = true
            };
            form.Controls.Add(box);
            form.Shown += (_, _) => ready.Set();
            Application.Run(form);
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        if (!ready.Wait(TimeSpan.FromSeconds(10))) throw new InvalidOperationException("A tesztablak nem jelent meg.");
        _form = form!; _box = box!;
    }

    public void Prepare()
    {
        _form.Invoke(() => { _box.Clear(); _form.Activate(); _box.Focus(); });
        Thread.Sleep(300);
        if (Native.GetForegroundWindow() != _form.Invoke(() => _form.Handle))
            throw new InvalidOperationException("A tesztablak nem kapta meg a fókuszt – nem gépelek máshová.");
    }

    public string ReadText() => _form.Invoke(() => _box.Text).Replace("\r\n", "\n");

    public string Close()
    {
        _form.Invoke(_form.Close);
        return "a tesztablak bezárva";
    }
}
