using System.Diagnostics;
using System.IO;
using System.Windows.Automation;

namespace TypingRepro;

internal sealed class EdgeTarget : ITarget
{
    private const string Title = "PcRemote typing-repro";
    private static readonly string EdgePath = @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe";
    private readonly Process _process;
    private readonly AutomationElement _window;
    private readonly IntPtr _hwnd;
    private readonly string _profile;

    public string Name => "edge";

    private EdgeTarget(Process process, AutomationElement window, string profile)
    {
        _process = process;
        _window = window;
        _hwnd = new IntPtr(window.Current.NativeWindowHandle);
        _profile = profile;
    }

    public static EdgeTarget Open()
    {
        var dir = Path.Combine(Path.GetTempPath(), "pcremote-typing-edge");
        Directory.CreateDirectory(dir);
        var page = Path.Combine(dir, "textarea.html");
        File.WriteAllText(page, $"<!doctype html><html lang=\"hu\"><head><meta charset=\"utf-8\"><title>{Title}</title></head>" +
            "<body style=\"margin:8px\"><textarea id=\"t\" spellcheck=\"false\" autocomplete=\"off\" autocapitalize=\"off\" " +
            "style=\"width:95vw;height:85vh;font:16px sans-serif\" autofocus></textarea></body></html>");
        var profile = Path.Combine(dir, "profil");
        var process = Process.Start(new ProcessStartInfo(EdgePath,
            $"--user-data-dir=\"{profile}\" --no-first-run --no-default-browser-check --force-renderer-accessibility " +
            $"--app=\"{new Uri(page).AbsoluteUri}\"") { UseShellExecute = false })
            ?? throw new InvalidOperationException("Az Edge nem indult el.");

        AutomationElement? window = null;
        var clock = Stopwatch.StartNew();
        while (window is null && clock.Elapsed < TimeSpan.FromSeconds(20))
        {
            Thread.Sleep(300);
            window = AutomationElement.RootElement.FindFirst(TreeScope.Children,
                new PropertyCondition(AutomationElement.NameProperty, Title, PropertyConditionFlags.IgnoreCase));
            window ??= AutomationElement.RootElement.FindAll(TreeScope.Children, Condition.TrueCondition)
                .Cast<AutomationElement>().FirstOrDefault(w => w.Current.Name.StartsWith(Title, StringComparison.Ordinal));
        }
        if (window is null) { process.Kill(entireProcessTree: true); throw new InvalidOperationException("Az Edge-ablak nem jelent meg."); }

        var target = new EdgeTarget(process, window, profile);
        var wait = Stopwatch.StartNew();
        while (target.FindBox() is null && wait.Elapsed < TimeSpan.FromSeconds(10)) Thread.Sleep(300);
        if (target.FindBox() is null) { target.Close(); throw new InvalidOperationException("Nem találom az Edge szövegmezőjét."); }
        return target;
    }

    private void Focus()
    {
        if (!Foreground.Bring(_window, _hwnd))
            throw new InvalidOperationException("Az Edge-ablak nem került előtérbe – nem gépelek máshová.");
        try { FindBox()?.SetFocus(); } catch (InvalidOperationException) { }
        Thread.Sleep(100);
        if (Native.GetForegroundWindow() != _hwnd)
            throw new InvalidOperationException("Az Edge-ablak nem került előtérbe – nem gépelek máshová.");
    }

    public void Prepare()
    {
        Focus();
        Keys.Combo(0x11, 0x41);
        Keys.Press(0x2E, extended: true);
        var clock = Stopwatch.StartNew();
        while (ReadText() != "" && clock.Elapsed < TimeSpan.FromSeconds(3)) Thread.Sleep(50);
        if (ReadText() != "") throw new InvalidOperationException("A szövegmező nem ürült ki.");
        Focus();
    }

    public string ReadText()
    {
        var box = FindBox() ?? throw new InvalidOperationException("Nem találom az Edge szövegmezőjét.");
        var value = ((ValuePattern)box.GetCurrentPattern(ValuePattern.Pattern)).Current.Value ?? "";
        return value.Replace("\r\n", "\n").Replace('\r', '\n');
    }

    private AutomationElement? FindBox()
    {
        var box = _window.FindFirst(TreeScope.Descendants, new AndCondition(
            new PropertyCondition(AutomationElement.AutomationIdProperty, "t"),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit)));
        return box is not null && (bool)box.GetCurrentPropertyValue(AutomationElement.IsValuePatternAvailableProperty) ? box : null;
    }

    public string Close()
    {
        try { _process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
        return "a saját Edge-példány bezárva (ideiglenes profil: " + _profile + ")";
    }
}
