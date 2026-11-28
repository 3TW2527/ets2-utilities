using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Ets2u.Core.Display;

/// <summary>
/// Markup for the destination display. The game lays out the panel's text element (512 × 85 units)
/// from the template <c>txt.dlc_bus.bus_panel</c>, renders it into a 256 × 32 texture, and draws a
/// 120 × 16 LED grid over it (a 16 × 16 tile repeated, in ui/dashboard/bus_panel_generic.sii).
/// </summary>
public static class PanelMarkup
{
    public const int PanelWidth = 512, PanelHeight = 85;
    public const int RenderWidth = 256, RenderHeight = 32;
    public const int GridWidth = 120, GridHeight = 16;

    public const string PanelWindowPath = "ui/dashboard/bus_panel_generic.sii";
    public const string RenderTexturePath = "material/ui/dashboard/bus_panel.tobj";

    /// <summary>
    /// A template slot of exactly <paramref name="bytes"/> UTF-8 bytes: the content, then padding inside
    /// a harmless tag. Padding goes before the tag's "&gt;" because trailing spaces count as text and
    /// push centred content out of view. Every later write into the slot in game memory keeps this
    /// length.
    /// </summary>
    public static string Slot(string content, int bytes)
    {
        const string open = "<color value=FFFFFFFF", close = ">";
        CheckContent(content);
        var used = Encoding.UTF8.GetByteCount(content) + open.Length + close.Length;
        if (used > bytes)
            throw new FormatException($"The markup is {used:N0} bytes; the display's slot holds {bytes:N0}.");
        return content + open + new string(' ', bytes - used) + close;
    }

    /// <summary>Starts every live slot, so it can be found in memory. An invisible colour, overridden by what follows.</summary>
    public const string Marker = "<color value=01E7502F>";

    /// <summary>
    /// The destination (%0), tiny and transparent. It makes the template the only copy that holds a
    /// literal "%0": the panel's own markup has the value put in, so writes can't hit it by mistake
    /// (writing the panel's copy too left nothing for the game to change, and it skipped the redraw).
    /// </summary>
    public const string HiddenValue = "<font face=/font/normal.font xscale=0.01 yscale=0.01><color value=00000000>%0</font>";

    /// <summary>A live slot: <see cref="Marker"/>, the content, <see cref="HiddenValue"/>, padded to <paramref name="bytes"/>.</summary>
    public static string LiveSlot(string content, int bytes) => Slot(Marker + content + HiddenValue, bytes);

    /// <summary>Characters an SII string or the game's memory copy can't hold.</summary>
    public static void CheckContent(string content)
    {
        if (content.Any(c => c is '"' or '\\' or '\0' || char.IsControl(c)))
            throw new FormatException("Display markup can't contain quotes, backslashes or control characters.");
    }

    /// <summary>A picture over the whole panel, stretched to fit it: the way the game draws its LED grid.</summary>
    public static string FullPanelPicture(string matPath) =>
        $"<color value=FFFFFFFF><img src={matPath} xscale=stretch yscale=stretch>";

    /// <summary>Centred one-line text, the stock template's style, at <paramref name="scale"/> of its letter size.</summary>
    public static string Text(string text, string gameColor = "FF03B0FA", double scale = 1, bool bold = true, int vshift = -12)
    {
        var x = (5 * scale).ToString("0.##", CultureInfo.InvariantCulture);
        var y = (5.5 * scale).ToString("0.##", CultureInfo.InvariantCulture);
        var font = bold ? "normal_bold" : "normal";
        return $"<offset vshift={vshift}><align hstyle=center vstyle=center><font face=/font/{font}.font xscale={x} yscale={y} spacing=1>" +
               $"<color value={gameColor}><nowrap>{text}</nowrap></font></align>";
    }

    /// <summary>
    /// Any picture, drawn from markup alone, with no texture of its own: each run of same-coloured
    /// dots in a row is one tinted copy of a small white texture (<paramref name="whiteMat"/>), and
    /// each row ends with a line break. Dot edges are rounded to whole panel units.
    /// </summary>
    public static string Pixels(SignBitmap dots, string whiteMat, string lineBreak = "<br>")
    {
        var sb = new StringBuilder("<align hstyle=left vstyle=top><font face=/font/normal.font xscale=0.1 yscale=0.1>");
        int Edge(int i, int count, int size) => (int)Math.Round((double)i * size / count);
        uint? last = null;
        for (var y = 0; y < dots.Height; y++)
        {
            var h = Edge(y + 1, dots.Height, PanelHeight) - Edge(y, dots.Height, PanelHeight);
            for (var x = 0; x < dots.Width;)
            {
                var c = dots[x, y] | 0xFF000000;
                var end = x + 1;
                while (end < dots.Width && (dots[end, y] | 0xFF000000) == c) end++;
                var w = Edge(end, dots.Width, PanelWidth) - Edge(x, dots.Width, PanelWidth);
                if (c != last) sb.Append("<color value=").Append(SignBitmap.GameColor(c)).Append('>');
                last = c;
                sb.Append("<img src=").Append(whiteMat).Append(" width=").Append(w).Append(" height=").Append(h).Append('>');
                x = end;
            }
            if (y + 1 < dots.Height) sb.Append(lineBreak);
        }
        return sb.Append("</font></align>").ToString();
    }

    /// <summary>
    /// The panel window with its LED grid set to <paramref name="columns"/> × <paramref name="rows"/>
    /// dots instead of the game's 120 × 16. The grid is the one img in the file.
    /// </summary>
    public static string WithGrid(string panelWindow, int columns, int rows)
    {
        var grid = new Regex(@"right=\d+ top=\d+");
        if (!grid.IsMatch(panelWindow)) throw new FormatException($"{PanelWindowPath} no longer has its LED grid: the game changed.");
        return grid.Replace(panelWindow, $"right={columns} top={rows}", 1);
    }

    /// <summary>The panel window without the game's LED grid: pictures then carry their own dots.</summary>
    public static string WithoutGrid(string panelWindow)
    {
        var grid = new Regex(@"<img src=/material/ui/dashboard/share/bus_panel_grid\.mat[^>]*>");
        if (!grid.IsMatch(panelWindow)) throw new FormatException($"{PanelWindowPath} no longer has its LED grid: the game changed.");
        return grid.Replace(panelWindow, "", 1);
    }

    /// <summary>"128x32" → (128, 32).</summary>
    public static (int Width, int Height) ParseSize(string text)
    {
        var m = Regex.Match(text.Trim(), @"^(\d+)\s*[x×*]\s*(\d+)$", RegexOptions.IgnoreCase);
        if (!m.Success) throw new FormatException($"\"{text}\" isn't a size like 128x32.");
        var (w, h) = (int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value));
        if (w is < 1 or > 4096 || h is < 1 or > 4096) throw new FormatException($"{text} is out of range.");
        return (w, h);
    }
}
