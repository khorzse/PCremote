using System.Drawing.Imaging;

namespace PcRemote.Agent.Commands;

public sealed class ClipboardSnapshot
{
    private readonly Dictionary<string, object> _data;

    public IReadOnlyList<string> Unreadable { get; }

    private ClipboardSnapshot(Dictionary<string, object> data, List<string> unreadable)
    {
        _data = data;
        Unreadable = unreadable;
    }

    public IReadOnlyCollection<string> Formats => _data.Keys;

    public bool IsEmpty => _data.Count == 0 && Unreadable.Count == 0;

    public static ClipboardSnapshot From(IDataObject? source)
    {
        var data = new Dictionary<string, object>();
        var unreadable = new List<string>();
        if (source is null) return new ClipboardSnapshot(data, unreadable);
        foreach (var format in source.GetFormats(autoConvert: false))
        {
            if (ClipboardMarkers.IsMarker(format)) continue;
            try
            {
                // A vágólap formátumait először átalakítás nélkül olvassuk. Ha így üres eredmény jön, egyszer
                // átalakítással is próbálkozunk, mert egyes képformátumok csak így érhetők el.
                var value = source.GetData(format, autoConvert: false) ?? source.GetData(format, autoConvert: true);
                if (value is null) { unreadable.Add(format); continue; }
                data[format] = Detach(value);
            }
            catch (Exception)
            {
                unreadable.Add(format);
            }
        }
        return new ClipboardSnapshot(data, unreadable);
    }

    public DataObject ToDataObject()
    {
        var obj = new DataObject();
        foreach (var (format, value) in _data)
        {
            if (value is MemoryStream ms) ms.Position = 0;
            obj.SetData(format, value);
        }
        ClipboardMarkers.Add(obj);
        return obj;
    }

    public List<string> Differences(ClipboardSnapshot other)
    {
        var diff = new List<string>();
        foreach (var (format, value) in _data)
            if (!other._data.TryGetValue(format, out var o) || !Bytes(value).AsSpan().SequenceEqual(Bytes(o)))
                diff.Add(format);
        return diff;
    }

    private static object Detach(object value)
    {
        if (value is Stream s && value is not MemoryStream)
        {
            var copy = new MemoryStream();
            s.CopyTo(copy);
            return copy;
        }
        return value;
    }

    // A Bitmap és Image objektumokat méret és nyers ARGB-pixelek alapján vetjük össze. A külön PNG-formátum továbbra is
    // a saját eredeti bájtjai alapján hasonlítódik.
    private static byte[] Pixels(Bitmap bmp)
    {
        var rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
        var data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var bytes = new byte[8 + data.Stride * bmp.Height];
            BitConverter.GetBytes(bmp.Width).CopyTo(bytes, 0);
            BitConverter.GetBytes(bmp.Height).CopyTo(bytes, 4);
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, bytes, 8, data.Stride * bmp.Height);
            return bytes;
        }
        finally
        {
            bmp.UnlockBits(data);
        }
    }

    private static byte[] Bytes(object value)
    {
        switch (value)
        {
            case string s: return System.Text.Encoding.Unicode.GetBytes(s);
            case string[] a: return System.Text.Encoding.Unicode.GetBytes(string.Join("\0", a));
            case byte[] b: return b;
            case MemoryStream ms: return ms.ToArray();
            case Bitmap bmp: return Pixels(bmp);
            case Image img: using (var b = new Bitmap(img)) return Pixels(b);
            default: return System.Text.Encoding.Unicode.GetBytes(value.GetType().FullName + ":" + value);
        }
    }
}

// A jelzőformátumok megakadályozzák, hogy a szöveg vagy a visszaállított tartalom bekerüljön a vágólapelőzményekbe és a
// felhős vágólapra.
public static class ClipboardMarkers
{
    public const string ExcludeFromMonitor = "ExcludeClipboardContentFromMonitorProcessing";
    public const string CanIncludeInHistory = "CanIncludeInClipboardHistory";
    public const string CanUploadToCloud = "CanUploadToCloudClipboard";

    public static bool IsMarker(string format) =>
        format is ExcludeFromMonitor or CanIncludeInHistory or CanUploadToCloud;

    public static void Add(DataObject obj)
    {
        obj.SetData(ExcludeFromMonitor, new MemoryStream(new byte[4]));
        obj.SetData(CanIncludeInHistory, new MemoryStream(BitConverter.GetBytes(0)));
        obj.SetData(CanUploadToCloud, new MemoryStream(BitConverter.GetBytes(0)));
    }
}
