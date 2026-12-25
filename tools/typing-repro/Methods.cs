using System.IO;
using System.Runtime.InteropServices;
using PcRemote.Agent.Commands;

namespace TypingRepro;

internal interface ITypingMethod
{
    string Name { get; }
    void Type(string text);
    void AfterStable() { }
    string Note => "";
}

internal static class Methods
{
    public static readonly string[] All = ["batch", "unicode", "unicode-enter", "vk", "clipboard", "agent"];

    public static ITypingMethod Create(string name, int enterWaitMs) => name switch
    {
        "batch" => new BatchMethod(),
        "unicode" => new UnicodeMethod(),
        "unicode-enter" => new UnicodeEnterWaitMethod(enterWaitMs),
        "vk" => new VirtualKeyMethod(),
        "clipboard" => new ClipboardMethod(),
        "agent" => new AgentMethod(),
        _ => throw new ArgumentException(name)
    };
}

internal sealed class BatchMethod : ITypingMethod
{
    public string Name => "batch";
    public void Type(string text) =>
        InputInjector.SendKeys(InputInjector.BuildTextSteps(text, Native.ScanCode).SelectMany(s => s).ToList());
}

internal sealed class UnicodeMethod : ITypingMethod
{
    public string Name => "unicode";
    public void Type(string text) => InputInjector.TypeUnicode(text);
}

internal sealed class AgentMethod : ITypingMethod
{
    public static readonly InputInjector Injector = new();
    private PasteResult? _result;

    public string Name => "agent";
    public string Note => $"eredmény: {_result}, elutasított kérés eddig: {Injector.Paster.RejectedRequests}, ismeretlen kérő kiszolgálva eddig: {Injector.Paster.ServedUnknown}" +
                          (Injector.Paster.LastRejectedProcess is { } p ? $" (utoljára: {p})" : "");

    public void Type(string text)
    {
        Injector.PasteCompleted = r => _result = r;
        Injector.Type(text, TextMode.Paste, () => { });
        Injector.WaitUntilKeyboardIdle(TimeSpan.FromSeconds(10));
    }
}

internal sealed class UnicodeEnterWaitMethod(int enterWaitMs) : ITypingMethod
{
    public string Name => "unicode-enter";
    public string Note => $"Enter utáni szünet: {enterWaitMs} ms";
    public void Type(string text)
    {
        foreach (var step in InputInjector.BuildTextSteps(text, Native.ScanCode))
        {
            InputInjector.SendKeys(step);
            InputInjector.WaitForTarget();
            if (step[0].Vk == 0x0D) Thread.Sleep(enterWaitMs);
        }
    }
}

// A karaktert lehetőleg az aktív billentyűkiosztás valódi billentyűjével küldjük. AltGr-t vagy holt billentyűt igénylő
// karaktereknél Unicode-eseményre váltunk.
internal sealed class VirtualKeyMethod : ITypingMethod
{
    private int _fallbacks, _chars;
    public string Name => "vk";
    public string Note => $"Unicode-tartalék: {_fallbacks}/{_chars} karakter";

    public void Type(string text)
    {
        var layout = Native.ForegroundLayout();
        foreach (var step in BuildSteps(text, layout))
        {
            InputInjector.SendKeys(step);
            InputInjector.WaitForTarget();
        }
    }

    private List<IReadOnlyList<KeyEvent>> BuildSteps(string text, IntPtr layout)
    {
        var steps = new List<IReadOnlyList<KeyEvent>>();
        foreach (char c in text)
        {
            if (c == '\r') continue;
            _chars++;
            if (c == '\n') { steps.Add(Press(0x0D, false, layout)); continue; }
            short r = Native.VkKeyScanEx(c, layout);
            byte vk = (byte)(r & 0xFF);
            int shiftState = (r >> 8) & 0xFF;
            bool usable = r != -1
                && (shiftState & ~0x01) == 0
                && (Native.MapVirtualKeyEx(vk, 2, layout) & 0x80000000) == 0;
            if (!usable)
            {
                _fallbacks++;
                steps.Add([new KeyEvent(0, c, InputInjector.KeyUnicode), new KeyEvent(0, c, InputInjector.KeyUnicode | InputInjector.KeyUp)]);
                continue;
            }
            steps.Add(Press(vk, (shiftState & 0x01) != 0, layout));
        }
        return steps;
    }

    private static IReadOnlyList<KeyEvent> Press(ushort vk, bool shift, IntPtr layout)
    {
        ushort scan = (ushort)Native.MapVirtualKeyEx(vk, 0, layout);
        ushort shiftScan = (ushort)Native.MapVirtualKeyEx(0x10, 0, layout);
        var list = new List<KeyEvent>(4);
        if (shift) list.Add(new KeyEvent(0x10, shiftScan, 0));
        list.Add(new KeyEvent(vk, scan, 0));
        list.Add(new KeyEvent(vk, scan, InputInjector.KeyUp));
        if (shift) list.Add(new KeyEvent(0x10, shiftScan, InputInjector.KeyUp));
        return list;
    }
}

internal sealed class ClipboardMethod : ITypingMethod
{
    private DataObject? _saved;
    private int _savedFormats, _restoreFailures;
    public string Name => "clipboard";
    public string Note => $"visszaállított formátumok: {_savedFormats}, sikertelen: {_restoreFailures}";

    public void Type(string text)
    {
        _saved = Save();
        var data = new DataObject();
        data.SetData(DataFormats.UnicodeText, text.Replace("\n", "\r\n"));
        ExcludeFromHistory(data);
        Clipboard.SetDataObject(data, copy: true, retryTimes: 10, retryDelay: 50);
        ushort ctrlScan = Native.ScanCode(0x11), vScan = Native.ScanCode(0x56);
        InputInjector.SendKeys([
            new KeyEvent(0x11, ctrlScan, 0), new KeyEvent(0x56, vScan, 0),
            new KeyEvent(0x56, vScan, InputInjector.KeyUp), new KeyEvent(0x11, ctrlScan, InputInjector.KeyUp)]);
    }

    public void AfterStable()
    {
        if (_saved is null || _savedFormats == 0) { Clipboard.Clear(); return; }
        ExcludeFromHistory(_saved);
        Clipboard.SetDataObject(_saved, copy: true, retryTimes: 10, retryDelay: 50);
    }

    private DataObject Save()
    {
        var copy = new DataObject();
        _savedFormats = 0;
        var current = Clipboard.GetDataObject();
        if (current is null) return copy;
        foreach (var format in current.GetFormats(autoConvert: false))
        {
            try
            {
                var value = current.GetData(format, autoConvert: false);
                if (value is null) { _restoreFailures++; continue; }
                if (value is Stream s && s.CanSeek) s.Position = 0;
                copy.SetData(format, value);
                _savedFormats++;
            }
            catch (Exception) { _restoreFailures++; }
        }
        return copy;
    }

    private static void ExcludeFromHistory(DataObject data)
    {
        data.SetData("ExcludeClipboardContentFromMonitorProcessing", new MemoryStream(new byte[4]));
        data.SetData("CanIncludeInClipboardHistory", new MemoryStream(BitConverter.GetBytes(0)));
        data.SetData("CanUploadToCloudClipboard", new MemoryStream(BitConverter.GetBytes(0)));
    }
}

internal static class Native
{
    public static IntPtr ForegroundLayout() =>
        GetKeyboardLayout(GetWindowThreadProcessId(GetForegroundWindow(), out _));

    public static ushort ScanCode(ushort vk) => (ushort)MapVirtualKeyEx(vk, 0, ForegroundLayout());

    public static bool CapsLockOn() => (GetKeyState(0x14) & 1) != 0;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern short VkKeyScanEx(char ch, IntPtr layout);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint MapVirtualKeyEx(uint code, uint mapType, IntPtr layout);
    [DllImport("user32.dll")] public static extern IntPtr GetKeyboardLayout(uint threadId);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern short GetKeyState(int vk);
}
