using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;
using Ets2u.Core.Display;

namespace Ets2u.Core.Tests;

public class DisplayTests
{
    [Fact]
    public void SlotIsExactlyTheReservedLengthAndPadsInsideATag()
    {
        var slot = PanelMarkup.Slot("<nowrap>Wien</nowrap>", 200);
        Assert.Equal(200, Encoding.UTF8.GetByteCount(slot));
        Assert.StartsWith("<nowrap>Wien</nowrap><color value=FFFFFFFF ", slot);
        Assert.EndsWith(" >", slot);

        // Non-ASCII counts in bytes, as the game's memory holds it.
        Assert.Equal(64, Encoding.UTF8.GetByteCount(PanelMarkup.Slot("Klaipėda 台北", 64)));
        Assert.Throws<FormatException>(() => PanelMarkup.Slot(new string('x', 100), 64));
        Assert.Throws<FormatException>(() => PanelMarkup.Slot("say \"hi\"", 64));
    }

    [Fact]
    public void DdsHoldsBgraPixelsAfterA128ByteHeader()
    {
        var bitmap = new SignBitmap(3, 2, 0xFF112233);
        bitmap[2, 1] = 0x80AABBCC;
        var dds = DisplayFiles.Dds(bitmap);
        Assert.Equal(128 + 3 * 2 * 4, dds.Length);
        Assert.Equal("DDS "u8.ToArray(), dds[..4]);
        Assert.Equal(2u, BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(12)));
        Assert.Equal(3u, BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(16)));
        Assert.Equal(new byte[] { 0x33, 0x22, 0x11, 0xFF }, dds[128..132]);
        Assert.Equal(new byte[] { 0xCC, 0xBB, 0xAA, 0x80 }, dds[^4..]);
    }

    [Fact]
    public void TobjIsTheUiHeaderThenThePathLengthAndPath()
    {
        var tobj = DisplayFiles.Tobj("material/ui/lab/a.dds");
        Assert.Equal(0x010ab170u, BinaryPrimitives.ReadUInt32BigEndian(tobj));
        Assert.Equal(22ul, BinaryPrimitives.ReadUInt64LittleEndian(tobj.AsSpan(40)));
        Assert.Equal("/material/ui/lab/a.dds", Encoding.ASCII.GetString(tobj, 48, 22));

        var files = DisplayFiles.Picture("lab", "a", new SignBitmap(2, 2));
        Assert.Equal(["material/ui/lab/a.dds", "material/ui/lab/a.mat", "material/ui/lab/a.tobj"], files.Keys.Order());
        Assert.Contains("source : \"a.tobj\"", Encoding.ASCII.GetString(files["material/ui/lab/a.mat"]));
        Assert.Equal("/material/ui/lab/a.mat", DisplayFiles.MatPath("lab", "a"));
    }

    [Fact]
    public void GameColorsAreAbgr()
    {
        Assert.Equal("FF03B0FA", SignBitmap.GameColor(0xFFFAB003)); // the game's amber
        Assert.Equal("FF0000FF", SignBitmap.GameColor(0xFFFF0000)); // red
    }

    [Fact]
    public void PixelMarkupMergesRunsAndCoversThePanelExactly()
    {
        var dots = new SignBitmap(4, 2, 0xFF000000);
        dots[0, 0] = dots[1, 0] = 0xFFFF0000;
        var markup = PanelMarkup.Pixels(dots, "/material/ui/lab/px.mat");

        var rows = markup.Split("<br>");
        Assert.Equal(2, rows.Length);
        int Width(string row) => Regex.Matches(row, @"width=(\d+)").Sum(m => int.Parse(m.Groups[1].Value));
        Assert.All(rows, r => Assert.Equal(PanelMarkup.PanelWidth, Width(r)));
        var heights = rows.Select(r => int.Parse(Regex.Match(r, @"height=(\d+)").Groups[1].Value)).Sum();
        Assert.Equal(PanelMarkup.PanelHeight, heights);
        // Row 1: red run then black run; row 2: one black run, no repeated colour tag.
        Assert.Equal(2, Regex.Matches(rows[0], "<img").Count);
        Assert.Single(Regex.Matches(rows[1], "<img"));
        Assert.DoesNotContain("<color", rows[1]);
        Assert.Contains("<color value=FF0000FF>", rows[0]);
    }

    [Fact]
    public void FitKeepsShapeAndCentres()
    {
        // 4x2 white into 8x8: grows 2x (whole number) to 8x4, centred vertically.
        var fitted = new SignBitmap(4, 2, 0xFFFFFFFF).FitInto(8, 8);
        Assert.Equal(0xFF000000, fitted[0, 1]);
        Assert.Equal(0xFFFFFFFF, fitted[0, 2]);
        Assert.Equal(0xFFFFFFFF, fitted[7, 5]);
        Assert.Equal(0xFF000000, fitted[7, 6]);

        // Shrinking averages: a 2x1 black/white pair becomes one mid-grey dot.
        var grey = new SignBitmap(2, 1, (x, _) => x == 0 ? 0xFF000000 : 0xFFFFFFFF).Resample(1, 1);
        Assert.InRange(grey[0, 0] & 0xFF, 127u, 128u);
    }

    [Fact]
    public void GridChangesOnlyTheLedGridTiling()
    {
        const string window = "text: \"<color value=FFFFFFFF><img src=/material/ui/dashboard/share/bus_panel_grid.mat xscale=stretch yscale=stretch left=0 right=120 top=16 bottom=0>\"";
        Assert.Contains("left=0 right=128 top=32 bottom=0", PanelMarkup.WithGrid(window, 128, 32));
        Assert.Throws<FormatException>(() => PanelMarkup.WithGrid("nothing here", 128, 32));
        Assert.Equal((144, 19), PanelMarkup.ParseSize("144x19"));
        Assert.Equal((160, 24), PanelMarkup.ParseSize("160*24"));
        Assert.Throws<FormatException>(() => PanelMarkup.ParseSize("big"));
    }

    [Fact]
    public void LocaleReadsKeyValuePairs()
    {
        var locale = GameLocale.Parse("en_gb", ["""
            key[]: "klagenfurt"
            val[]: "Klagenfurt"

            key[]: "klaipeda"
            	val[]: "Klaipėda"
            """]);
        Assert.Equal("Klagenfurt", locale["klagenfurt"]);
        Assert.Equal("Klagenfurt", locale["@@klagenfurt@@"]);
        Assert.Equal(["klaipeda"], locale.KeysOf("Klaipėda"));
        Assert.Null(locale["nowhere"]);
    }
}
