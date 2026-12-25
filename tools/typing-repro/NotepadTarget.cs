using System.Diagnostics;
using System.Text;
using System.Windows.Automation;
using PcRemote.Agent.Commands;

namespace TypingRepro;

internal sealed class NotepadTarget : ITarget
{
    private readonly AutomationElement _window;
    private readonly IntPtr _hwnd;

    public string Name => "notepad";

    private NotepadTarget(AutomationElement window)
    {
        _window = window;
        _hwnd = new IntPtr(window.Current.NativeWindowHandle);
    }

    public static NotepadTarget Open()
    {
        if (Process.GetProcessesByName("Notepad").Length > 0)
            throw new InvalidOperationException("A Jegyzettömb már fut – zárd be, és indítsd újra a mérést.");
        Process.Start(new ProcessStartInfo("notepad.exe") { UseShellExecute = true });

        AutomationElement? window = null;
        var clock = Stopwatch.StartNew();
        while (window is null && clock.Elapsed < TimeSpan.FromSeconds(15))
        {
            Thread.Sleep(200);
            window = AutomationElement.RootElement.FindFirst(TreeScope.Children,
                new PropertyCondition(AutomationElement.ClassNameProperty, "Notepad"));
        }
        if (window is null) throw new InvalidOperationException("A Jegyzettömb ablaka nem jelent meg.");

        var target = new NotepadTarget(window);
        Thread.Sleep(1000);
        target.Focus();
        Keys.Combo(0x11, 0x4E);
        Thread.Sleep(800);
        if (target.ReadText() != "")
            throw new InvalidOperationException("Az új lap nem üres – nem gépelek bele.");
        return target;
    }

    public void Focus()
    {
        if (!Foreground.Bring(_window, _hwnd))
            throw new InvalidOperationException("A Jegyzettömb nem került előtérbe – nem gépelek máshová.");
    }

    public void Prepare()
    {
        Focus();
        Keys.Combo(0x11, 0x41);
        Keys.Press(0x2E, extended: true);
        var clock = Stopwatch.StartNew();
        while (ReadText() != "" && clock.Elapsed < TimeSpan.FromSeconds(3)) Thread.Sleep(50);
        if (ReadText() != "") throw new InvalidOperationException("A lap nem ürült ki.");
        Focus();
    }

    public string ReadText()
    {
        var doc = FindDocument() ?? throw new InvalidOperationException("Nem találom a Jegyzettömb szövegmezőjét.");
        var pattern = (TextPattern)doc.GetCurrentPattern(TextPattern.Pattern);
        return pattern.DocumentRange.GetText(-1).Replace("\r\n", "\n").Replace('\r', '\n');
    }

    private AutomationElement? FindDocument()
    {
        var docs = _window.FindAll(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));
        foreach (AutomationElement d in docs)
            if ((bool)d.GetCurrentPropertyValue(AutomationElement.IsTextPatternAvailableProperty)) return d;
        return null;
    }

    public string Close()
    {
        try
        {
            Prepare();
            Keys.Combo(0x11, 0x57);
            Thread.Sleep(1000);
            var dontSave = _window.FindFirst(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.AutomationIdProperty, "SecondaryButton"));
            if (dontSave is not null)
            {
                ((InvokePattern)dontSave.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
                Thread.Sleep(500);
            }
            var tabs = _window.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem));
            if (tabs.Count == 1 && ReadText() == "")
            {
                ((WindowPattern)_window.GetCurrentPattern(WindowPattern.Pattern)).Close();
                return "a saját lap és az üres induló lap bezárva, mentés nélkül";
            }
            return $"a saját lap bezárva mentés nélkül; {tabs.Count} másik lap maradt nyitva, azokhoz nem nyúltam";
        }
        catch (ElementNotAvailableException)
        {
            return "a lap és az ablak bezárva";
        }
    }

    public static string Probe()
    {
        var target = Open();
        var sb = new StringBuilder();
        Dump(target._window, 0, sb);
        sb.AppendLine(target.Close());
        return sb.ToString();
    }

    private static void Dump(AutomationElement e, int depth, StringBuilder sb)
    {
        if (depth > 12) return;
        var c = e.Current;
        sb.AppendLine($"{new string(' ', depth * 2)}{c.ControlType.ProgrammaticName} class={c.ClassName} id={c.AutomationId}");
        foreach (AutomationElement child in e.FindAll(TreeScope.Children, Condition.TrueCondition)) Dump(child, depth + 1, sb);
    }
}

internal static class Foreground
{
    public static bool Bring(AutomationElement window, IntPtr hwnd)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            Native.SetForegroundWindow(hwnd);
            Thread.Sleep(150);
            if (Native.GetForegroundWindow() == hwnd) return true;
            try { window.SetFocus(); } catch (InvalidOperationException) { }
            Thread.Sleep(250);
            if (Native.GetForegroundWindow() == hwnd) return true;
        }
        return false;
    }
}

internal static class Keys
{
    public static void Combo(ushort mod, ushort vk) =>
        InputInjector.SendKeys(InputInjector.BuildKeyCombo(new VirtualKey(vk, false), [new VirtualKey(mod, false)], Native.ScanCode));

    public static void Press(ushort vk, bool extended) =>
        InputInjector.SendKeys(InputInjector.BuildKeyCombo(new VirtualKey(vk, extended), [], Native.ScanCode));
}
