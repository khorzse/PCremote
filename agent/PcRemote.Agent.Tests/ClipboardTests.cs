using System.Drawing;
using System.Windows.Forms;
using PcRemote.Agent.Commands;

namespace PcRemote.Agent.Tests;

public class ClipboardTests
{
    private static DataObject Sample(string text = "Árvíztűrő", byte r = 10)
    {
        var obj = new DataObject();
        obj.SetData(DataFormats.UnicodeText, text);
        obj.SetData("HTML Format", new MemoryStream([1, 2, 3, 4]));
        obj.SetData(DataFormats.FileDrop, new[] { @"C:\a.txt", @"C:\b.txt" });
        var bmp = new Bitmap(2, 2);
        bmp.SetPixel(0, 0, Color.FromArgb(r, 20, 30));
        obj.SetData(DataFormats.Bitmap, bmp);
        return obj;
    }

    [Fact]
    public void Snapshot_OfSameContent_HasNoDifferences()
    {
        var a = ClipboardSnapshot.From(Sample());
        var b = ClipboardSnapshot.From(Sample());
        Assert.Empty(a.Differences(b));
        Assert.Contains(DataFormats.UnicodeText, a.Formats);
        Assert.Contains("HTML Format", a.Formats);
    }

    [Fact]
    public void Snapshot_DetectsChangedAndMissingFormats()
    {
        var original = ClipboardSnapshot.From(Sample());
        var changedText = ClipboardSnapshot.From(Sample(text: "más"));
        var changedImage = ClipboardSnapshot.From(Sample(r: 99));
        var onlyText = new DataObject();
        onlyText.SetData(DataFormats.UnicodeText, "Árvíztűrő");

        Assert.Equal([DataFormats.UnicodeText], original.Differences(changedText));
        Assert.Equal([DataFormats.Bitmap], original.Differences(changedImage));
        Assert.Contains("HTML Format", original.Differences(ClipboardSnapshot.From(onlyText)));
    }

    [Fact]
    public void ToDataObject_RoundTrips_AndAddsHistoryMarkers()
    {
        var original = ClipboardSnapshot.From(Sample());
        var restored = original.ToDataObject();
        Assert.Empty(original.Differences(ClipboardSnapshot.From(restored)));
        var formats = restored.GetFormats(autoConvert: false);
        Assert.Contains(ClipboardMarkers.CanIncludeInHistory, formats);
        Assert.Contains(ClipboardMarkers.CanUploadToCloud, formats);
        Assert.Contains(ClipboardMarkers.ExcludeFromMonitor, formats);
    }

    [Fact]
    public void ToDataObject_CanBeUsedTwice()
    {
        var original = ClipboardSnapshot.From(Sample());
        original.ToDataObject();
        Assert.Empty(original.Differences(ClipboardSnapshot.From(original.ToDataObject())));
    }

    [Fact]
    public void Snapshot_SkipsMarkers()
    {
        var obj = new DataObject();
        obj.SetData(DataFormats.UnicodeText, "x");
        ClipboardMarkers.Add(obj);
        Assert.Equal([DataFormats.UnicodeText], ClipboardSnapshot.From(obj).Formats);
    }

    [Fact]
    public void EmptySource_IsEmptySnapshot()
    {
        Assert.True(ClipboardSnapshot.From(null).IsEmpty);
        Assert.True(ClipboardSnapshot.From(new DataObject()).IsEmpty);
    }

    [Theory]
    [InlineData(100u, 100u, true)]
    [InlineData(200u, 100u, false)]
    [InlineData(0u, 100u, true)]
    [InlineData(300u, 100u, false)]
    public void ShouldServe_ForegroundOrUnknown_NotKnownForeign(uint requester, uint target, bool expected)
    {
        Assert.Equal(expected, ClipboardPaster.ShouldServe(requester, target));
    }

    [Theory]
    [InlineData(PasteResult.Pasted, PasteFollowUp.None)]
    [InlineData(PasteResult.ClipboardUnavailable, PasteFollowUp.TypeUnicode)]
    [InlineData(PasteResult.Timeout, PasteFollowUp.ReportTimeout)]
    public void AfterPaste_ChoosesFollowUp(PasteResult result, PasteFollowUp expected)
    {
        Assert.Equal(expected, InputInjector.AfterPaste(result));
    }
}
