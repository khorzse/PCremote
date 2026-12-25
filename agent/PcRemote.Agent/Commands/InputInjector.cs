using System.Drawing;
using System.Runtime.InteropServices;

namespace PcRemote.Agent.Commands;

public enum MouseButton { Left, Right, Middle }

public enum ClickAction { Click, Double, Down, Up }

public interface IInputInjector
{
    void Move(int dx, int dy);

    void Button(MouseButton button, ClickAction action);

    void Scroll(int dy, int dx);

    void Type(string text, TextMode mode, Action onPasteTimeout);

    void Key(VirtualKey key, IReadOnlyList<VirtualKey> mods);

    void Edit(int deleteCount, string text, Action onPasteTimeout);
}

public enum TextMode { Paste, Type }

// Az élő gépelés több küldési útját ugyanaz a kód kezeli, hogy mérés közben összehasonlíthatók legyenek. Az alapműködés
// a karakterenként ütemezett Unicode-küldés.
public enum EditStrategy { Unicode, Batch, Paste, Mixed }

public enum EditPath { Keys, Batch, Paste }

public enum PasteFollowUp { None, TypeUnicode, ReportTimeout }

public readonly record struct KeyEvent(ushort Vk, ushort Scan, uint Flags);

public sealed class InputInjector : IInputInjector
{
    private const uint InputMouse = 0;
    private const uint MouseMove = 0x0001, MouseAbsolute = 0x8000, MouseVirtualDesk = 0x4000;
    private const uint MouseWheel = 0x0800, MouseHWheel = 0x1000;
    private const uint InputKeyboard = 1;
    public const uint KeyExtended = 0x0001, KeyUp = 0x0002, KeyUnicode = 0x0004;
    private const uint MapVkToVsc = 0;
    private const uint WmNull = 0x0000, SmtoAbortIfHung = 0x0002;

    private const int WheelDelta = 120;

    public const int MaxNotches = 100;

    public void Move(int dx, int dy)
    {
        if (!GetCursorPos(out var p)) return;
        var (nx, ny) = ToAbsolute(p.X, p.Y, dx, dy, SystemInformation.VirtualScreen);
        Send(new MOUSEINPUT { dx = nx, dy = ny, dwFlags = MouseMove | MouseAbsolute | MouseVirtualDesk });
    }

    public void Button(MouseButton button, ClickAction action)
    {
        var (down, up) = ButtonFlags(button);
        uint[] flags = action switch
        {
            ClickAction.Down => [down],
            ClickAction.Up => [up],
            ClickAction.Click => [down, up],
            ClickAction.Double => [down, up, down, up],
            _ => []
        };
        Send(flags.Select(f => new MOUSEINPUT { dwFlags = f }).ToArray());
    }

    public void Scroll(int dy, int dx)
    {
        var events = new List<MOUSEINPUT>();
        if (dy != 0) events.Add(new MOUSEINPUT { mouseData = WheelData(dy), dwFlags = MouseWheel });
        if (dx != 0) events.Add(new MOUSEINPUT { mouseData = WheelData(dx), dwFlags = MouseHWheel });
        Send(events.ToArray());
    }

    // A görgetési rovátkát Windows WHEEL_DELTA egységre váltjuk, és biztonságos tartományra vágjuk. A negatív érték
    // bitmintája változatlanul kerül az előjel nélküli mezőbe.
    public static uint WheelData(int notches) =>
        unchecked((uint)(Math.Clamp(notches, -MaxNotches, MaxNotches) * WheelDelta));

    private readonly KeyboardWorker _keyboard = new();

    private readonly Lazy<ClipboardPaster> _paster = new(() => new ClipboardPaster());

    public Action<PasteResult>? PasteCompleted { get; set; }

    // Beillesztés módban először a vágólapos út fut. Ha a vágólap el sem érhető, karakterenként gépelünk;
    // időtúllépésnél viszont nem, mert abból könnyen dupla szöveg lenne.
    public void Type(string text, TextMode mode, Action onPasteTimeout) => _keyboard.Enqueue(() =>
    {
        if (mode == TextMode.Type) { TypeUnicode(text); return; }
        var result = _paster.Value.Paste(text);
        PasteCompleted?.Invoke(result);
        switch (AfterPaste(result))
        {
            case PasteFollowUp.TypeUnicode: TypeUnicode(text); break;
            case PasteFollowUp.ReportTimeout: onPasteTimeout(); break;
        }
    });

    public static PasteFollowUp AfterPaste(PasteResult result) => result switch
    {
        PasteResult.ClipboardUnavailable => PasteFollowUp.TypeUnicode,
        PasteResult.Timeout => PasteFollowUp.ReportTimeout,
        _ => PasteFollowUp.None
    };

    public static void TypeUnicode(string text) => SendSteps(BuildTextSteps(text, ScanCodeOf));

    public EditStrategy EditStrategy { get; set; } = EditStrategy.Unicode;

    public const int MixedPasteThreshold = 16;

    public void Edit(int deleteCount, string text, Action onPasteTimeout) => _keyboard.Enqueue(() =>
    {
        var backspaces = BuildBackspaceSteps(deleteCount, ScanCodeOf);
        switch (ChooseEditPath(EditStrategy, text))
        {
            case EditPath.Batch:
                SendKeys(backspaces.Concat(BuildTextSteps(text, ScanCodeOf)).SelectMany(s => s).ToList());
                WaitForTarget();
                break;
            case EditPath.Paste:
                SendSteps(backspaces);
                var result = _paster.Value.Paste(text);
                PasteCompleted?.Invoke(result);
                switch (AfterPaste(result))
                {
                    case PasteFollowUp.TypeUnicode: TypeUnicode(text); break;
                    case PasteFollowUp.ReportTimeout: onPasteTimeout(); break;
                }
                break;
            default:
                SendSteps(backspaces);
                if (deleteCount > 0 && text.Length > 0 && EditSettleMs > 0) Thread.Sleep(EditSettleMs);
                var steps = BuildTextSteps(text, ScanCodeOf);
                SendSteps(steps, steps.Count > 1 ? EditCharIntervalMs : 0);
                break;
        }
    });

    public int EditSettleMs { get; set; }

    // Több karakteres élő módosításnál 30 ms szünetet tartunk a karakterek között. Ez a Jegyzettömb automatikus
    // javításával sem lett teljesen hibátlan, de Edge-ben és kikapcsolt javítóval megbízható.
    public int EditCharIntervalMs { get; set; } = 30;

    // A vegyes stratégia rövid szövegnél billentyűket, hosszabb vagy többsoros szövegnél vágólapot használ. Az üres
    // szöveg mindig csak törlést jelent.
    public static EditPath ChooseEditPath(EditStrategy strategy, string text) => strategy switch
    {
        _ when text.Length == 0 => EditPath.Keys,
        EditStrategy.Batch => EditPath.Batch,
        EditStrategy.Paste => EditPath.Paste,
        EditStrategy.Mixed => text.Length >= MixedPasteThreshold || (text.Contains('\n') && text.Length > 1) ? EditPath.Paste : EditPath.Keys,
        _ => EditPath.Keys
    };

    public static List<IReadOnlyList<KeyEvent>> BuildBackspaceSteps(int count, Func<ushort, ushort> scanOf)
    {
        var steps = new List<IReadOnlyList<KeyEvent>>(count);
        for (int i = 0; i < count; i++)
        {
            var step = new List<KeyEvent>(2);
            AddPress(step, new VirtualKey(0x08, false), scanOf);
            steps.Add(step);
        }
        return steps;
    }

    private static void SendSteps(IEnumerable<IReadOnlyList<KeyEvent>> steps, int intervalMs = 0)
    {
        bool first = true;
        foreach (var step in steps)
        {
            if (!first && intervalMs > 0) Thread.Sleep(intervalMs);
            first = false;
            SendKeys(step);
            WaitForTarget();
        }
    }

    // A módosítók és a fő billentyű teljes lenyomás-felengedés sorozata egyetlen SendInput-hívásban megy ki. Így nem
    // kerülhet más esemény a kombináció közepére.
    public void Key(VirtualKey key, IReadOnlyList<VirtualKey> mods) => _keyboard.Enqueue(() =>
    {
        SendKeys(BuildKeyCombo(key, mods, ScanCodeOf));
        WaitForTarget();
    });

    public ClipboardPaster Paster => _paster.Value;

    public bool WaitUntilKeyboardIdle(TimeSpan timeout) => _keyboard.WaitUntilIdle(timeout);

    // A normál karakterek Unicode-eseményként mennek, a sortörés és a tabulátor viszont valódi Enter és Tab billentyű.
    // A kocsivissza kimarad, hogy a CRLF ne adjon két Entert.
    public static List<IReadOnlyList<KeyEvent>> BuildTextSteps(string text, Func<ushort, ushort> scanOf)
    {
        var steps = new List<IReadOnlyList<KeyEvent>>(text.Length);
        foreach (char c in text)
        {
            var step = new List<KeyEvent>(2);
            switch (c)
            {
                case '\r': continue;
                case '\n': AddPress(step, new VirtualKey(0x0D, false), scanOf); break;
                case '\t': AddPress(step, new VirtualKey(0x09, false), scanOf); break;
                default:
                    step.Add(new KeyEvent(0, c, KeyUnicode));
                    step.Add(new KeyEvent(0, c, KeyUnicode | KeyUp));
                    break;
            }
            steps.Add(step);
        }
        return steps;
    }

    // Minden lépés után kétszer küldünk WM_NULL üzenetet az előtérablaknak, hogy legyen ideje feldolgozni a bemenetet.
    // Egy hívás legfeljebb 500 ms-ig vár.
    public static void WaitForTarget()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return;
        for (int i = 0; i < 2; i++)
            if (SendMessageTimeout(hwnd, WmNull, IntPtr.Zero, IntPtr.Zero, SmtoAbortIfHung, 500, out _) == IntPtr.Zero) return;
    }

    public static List<KeyEvent> BuildKeyCombo(VirtualKey key, IReadOnlyList<VirtualKey> mods, Func<ushort, ushort> scanOf)
    {
        var unique = mods.Distinct().ToList();
        var list = new List<KeyEvent>();
        foreach (var m in unique) list.Add(Event(m, scanOf, up: false));
        AddPress(list, key, scanOf);
        for (int i = unique.Count - 1; i >= 0; i--) list.Add(Event(unique[i], scanOf, up: true));
        return list;
    }

    private static void AddPress(List<KeyEvent> list, VirtualKey key, Func<ushort, ushort> scanOf)
    {
        list.Add(Event(key, scanOf, up: false));
        list.Add(Event(key, scanOf, up: true));
    }

    // A virtuális kód mellé az aktuális kiosztás szerinti scan-kódot is megadjuk. A kiterjesztett jelzőt a nyilak, a
    // Win- és médiabillentyűk mellett a Home, End, Page Up, Page Down, Delete, valamint a prezentációs lapozóbillentyűk
    // is megkapják.
    private static KeyEvent Event(VirtualKey key, Func<ushort, ushort> scanOf, bool up) =>
        new(key.Code, scanOf(key.Code), (key.Extended ? KeyExtended : 0) | (up ? KeyUp : 0));

    public static ushort ScanCodeOf(ushort vk) => (ushort)MapVirtualKey(vk, MapVkToVsc);

    private static (uint Down, uint Up) ButtonFlags(MouseButton button) => button switch
    {
        MouseButton.Left => (0x0002, 0x0004),
        MouseButton.Right => (0x0008, 0x0010),
        _ => (0x0020, 0x0040)
    };

    // A relatív elmozdulást abszolút virtuálisasztal-koordinátára váltjuk, így a Windows egérgyorsítása nem módosítja.
    // Felfelé kerekítünk, hogy a visszaalakítás pontosan a kívánt képpontra érkezzen.
    public static (int X, int Y) ToAbsolute(int x, int y, int dx, int dy, Rectangle vs) =>
        (Normalize(x, dx, vs.Left, vs.Width), Normalize(y, dy, vs.Top, vs.Height));

    private static int Normalize(int pos, int delta, int origin, int size)
    {
        if (size <= 0) return 0;
        long target = Math.Clamp((long)pos + delta, origin, (long)origin + size - 1);
        return (int)(((target - origin) * 65536 + size - 1) / size);
    }

    // A SendInput eredményéből nem lehet megbízhatóan megállapítani, hogy UIPI blokkolta-e a műveletet. Emiatt a
    // rendszergazdai ablakok vezérlése dokumentált korlát marad.
    private static void Send(params MOUSEINPUT[] events)
    {
        if (events.Length == 0) return;
        var inputs = events.Select(e => new INPUT { type = InputMouse, u = new InputUnion { mi = e } }).ToArray();
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    public static void SendKeys(IReadOnlyList<KeyEvent> events)
    {
        if (events.Count == 0) return;
        var inputs = events.Select(e => new INPUT
        {
            type = InputKeyboard,
            u = new InputUnion { ki = new KEYBDINPUT { wVk = e.Vk, wScan = e.Scan, dwFlags = e.Flags } }
        }).ToArray();
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    [StructLayout(LayoutKind.Sequential)] private struct INPUT { public uint type; public InputUnion u; }
    [StructLayout(LayoutKind.Explicit)] private struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
    [StructLayout(LayoutKind.Sequential)] private struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] private struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }

    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint code, uint mapType);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeoutMs, out IntPtr result);
}
