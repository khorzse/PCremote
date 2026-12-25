using System.Diagnostics;
using System.Runtime.InteropServices;
using PcRemote.Agent.Logging;

namespace PcRemote.Agent.Commands;

public enum PasteResult { Pasted, ClipboardUnavailable, Timeout }

// A szöveg csak akkor kerül ténylegesen a vágólapra, amikor a célprogram kéri. Beillesztés után visszaállítjuk a
// korábbi tartalmat, és a szöveget nem naplózzuk.
public sealed class ClipboardPaster : IDisposable
{
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(2);

    private const uint CfUnicodeText = 13;
    private readonly OwnerWindow _window;
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _served = new();

    public int RejectedRequests { get; private set; }
    public string? LastRejectedProcess { get; private set; }

    public int ServedUnknown { get; private set; }

    private string? _pendingText;
    private uint _targetPid;

    // A vágólapkezelés külön STA-szálon fut saját üzenetciklussal és láthatatlan ablakkal, mert a Windows ennek az
    // ablaknak küldi a késleltetett megjelenítés eseményeit.
    public ClipboardPaster()
    {
        OwnerWindow? window = null;
        var ready = new ManualResetEventSlim();
        _thread = new Thread(() =>
        {
            window = new OwnerWindow(this);
            _ = window.Handle;
            ready.Set();
            Application.Run();
        })
        { IsBackground = true, Name = "PcRemote vágólap" };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        ready.Wait();
        _window = window!;
    }

    public PasteResult Paste(string text)
    {
        _served.Reset();
        var snapshot = (ClipboardSnapshot?)_window.Invoke(() => Begin(text));
        if (snapshot is null) return PasteResult.ClipboardUnavailable;

        bool served = _served.Wait(RequestTimeout);
        _window.Invoke(() => Finish(snapshot, served));
        if (!served) FileLog.Warn("Beillesztés: a célprogram nem kérte el a szöveget (PASTE_TIMEOUT).");
        return served ? PasteResult.Pasted : PasteResult.Timeout;
    }

    // A kezdés elmenti a régi vágólapot, felteszi a szöveges formátum ígéretét és elküldi a Ctrl+V-t. Ha nincs célablak
    // vagy a vágólap foglalt, nem indul el a beillesztés.
    private ClipboardSnapshot? Begin(string text)
    {
        var target = GetForegroundWindow();
        if (target == IntPtr.Zero) return null;
        GetWindowThreadProcessId(target, out _targetPid);

        ClipboardSnapshot snapshot;
        try { snapshot = ClipboardSnapshot.From(Clipboard.GetDataObject()); }
        catch (ExternalException) { return null; }

        if (!TryOpen()) return null;
        try
        {
            EmptyClipboard();
            SetClipboardData(CfUnicodeText, IntPtr.Zero);
            SetMarker(ClipboardMarkers.ExcludeFromMonitor);
            SetMarker(ClipboardMarkers.CanIncludeInHistory);
            SetMarker(ClipboardMarkers.CanUploadToCloud);
        }
        finally
        {
            CloseClipboard();
        }
        _pendingText = text;

        InputInjector.SendKeys(InputInjector.BuildKeyCombo(new VirtualKey(0x56, false), [new VirtualKey(0x11, false)], InputInjector.ScanCodeOf));
        return snapshot;
    }

    // A célprogram kiszolgálása után röviden várunk, majd visszaírjuk a korábbi vágólapot. A visszaállított
    // formátumokat újra kiolvassuk, és az eltéréseket tartalom nélkül naplózzuk.
    private void Finish(ClipboardSnapshot snapshot, bool served)
    {
        _pendingText = null;
        if (served) Thread.Sleep(50);
        try
        {
            if (snapshot.IsEmpty)
            {
                if (TryOpen(retries: 50)) { EmptyClipboard(); CloseClipboard(); }
                return;
            }
            Clipboard.SetDataObject(snapshot.ToDataObject(), copy: true, retryTimes: 40, retryDelay: 25);
            var diff = snapshot.Differences(ClipboardSnapshot.From(Clipboard.GetDataObject()));
            if (diff.Count > 0 || snapshot.Unreadable.Count > 0)
                FileLog.Warn($"Vágólap-visszaállítás: eltérő formátumok: [{string.Join(", ", diff)}], " +
                             $"ki nem olvasható: [{string.Join(", ", snapshot.Unreadable)}]");
        }
        catch (ExternalException e)
        {
            FileLog.Warn($"Vágólap-visszaállítás sikertelen: {e.GetType().Name}");
        }
    }

    private void OnRenderFormat(uint format)
    {
        var text = _pendingText;
        if (format != CfUnicodeText || text is null) return;
        var opener = GetOpenClipboardWindow();
        uint pid = 0;
        if (opener != IntPtr.Zero) GetWindowThreadProcessId(opener, out pid);
        if (!ShouldServe(pid, _targetPid))
        {
            RejectedRequests++;
            LastRejectedProcess = ProcessName(pid);
            FileLog.Info($"Beillesztés: idegen kérés elutasítva ({LastRejectedProcess}).");
            return;
        }
        if (pid == 0)
        {
            ServedUnknown++;
            FileLog.Info("Beillesztés: ismeretlen (ablak nélküli) kérő kiszolgálva.");
        }
        SetClipboardData(CfUnicodeText, AllocText(text));
        _served.Set();
    }

    // A szöveget az előtérben lévő folyamat és az ablak nélkül jelentkező, ezért nem azonosítható kérő kaphatja meg. Az
    // ismert idegen folyamatok kérése elutasításra kerül.
    public static bool ShouldServe(uint requesterPid, uint targetPid) => requesterPid == 0 || requesterPid == targetPid;

    public void Dispose()
    {
        _window.Invoke(() => { _window.DestroyHandle(); Application.ExitThread(); });
        _thread.Join(TimeSpan.FromSeconds(2));
    }

    private bool TryOpen(int retries = 10)
    {
        for (int i = 0; i < retries; i++)
        {
            if (OpenClipboard(_window.Handle)) return true;
            Thread.Sleep(20);
        }
        return false;
    }

    private static void SetMarker(string name)
    {
        var h = GlobalAlloc(GmemMoveable, (UIntPtr)4);
        var p = GlobalLock(h);
        Marshal.WriteInt32(p, 0);
        GlobalUnlock(h);
        SetClipboardData(RegisterClipboardFormat(name), h);
    }

    private static IntPtr AllocText(string text)
    {
        var s = text.Replace("\r\n", "\n").Replace("\n", "\r\n") + "\0";
        var h = GlobalAlloc(GmemMoveable, (UIntPtr)(s.Length * 2));
        var p = GlobalLock(h);
        Marshal.Copy(s.ToCharArray(), 0, p, s.Length);
        GlobalUnlock(h);
        return h;
    }

    private static string ProcessName(uint pid)
    {
        if (pid == 0) return "ismeretlen";
        try { return Process.GetProcessById((int)pid).ProcessName; } catch (ArgumentException) { return pid.ToString(); }
    }

    private sealed class OwnerWindow(ClipboardPaster owner) : Form
    {
        private const int WmRenderFormat = 0x0305, WmRenderAllFormats = 0x0306;

        protected override void SetVisibleCore(bool value) => base.SetVisibleCore(false);

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case WmRenderFormat: owner.OnRenderFormat((uint)m.WParam); return;
                // Kilépéskor nem teljesítjük a Windows minden formátumot kérő üzenetét. Így a még be nem illesztett
                // szöveg nem marad a vágólapon az ügynök leállása után.
                case WmRenderAllFormats: return;
            }
            base.WndProc(ref m);
        }

        public new void DestroyHandle() => base.DestroyHandle();
    }

    private const uint GmemMoveable = 0x0002;
    [DllImport("user32.dll", SetLastError = true)] private static extern bool OpenClipboard(IntPtr owner);
    [DllImport("user32.dll")] private static extern bool CloseClipboard();
    [DllImport("user32.dll")] private static extern bool EmptyClipboard();
    [DllImport("user32.dll")] private static extern IntPtr SetClipboardData(uint format, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterClipboardFormat(string name);
    [DllImport("user32.dll")] private static extern IntPtr GetOpenClipboardWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
    [DllImport("kernel32.dll")] private static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
    [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr h);
    [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr h);
}
