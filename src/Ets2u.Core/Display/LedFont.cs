using System.Globalization;
using System.Text;

namespace Ets2u.Core.Display;

/// <summary>
/// Text for the LED signs as real LED lettering: a hand-made 5 × 7 dot font (capitals 7 dots tall,
/// lowercase 5, descenders 2 below), made bigger for taller rows by whole steps with Scale2x / Scale3x
/// (adding dots only), which fill in the steps of diagonals and curves but keep square corners square. Accented letters are
/// built from the letter and its mark (é = e + ´). Characters the font doesn't have (Chinese, say) come
/// from <see cref="Fallback"/>, which draws them in a system font at the row's size.
/// </summary>
public static class LedFont
{
    /// <summary>A glyph's rows run from -2 (accents over capitals) to 8 (the bottom of descenders); 6 is the baseline.</summary>
    const int Top = -2, Bottom = 8, Rows = Bottom - Top + 1;

    /// <summary>
    /// Draws a character the font doesn't have, <paramref name="scale"/> times the font's size: a grid
    /// 9 × scale rows tall (font rows 0 to 8), or null to skip it. Set by the app, which has the fonts.
    /// </summary>
    public static Func<string, int, bool[,]?>? Fallback { get; set; }

    sealed record Glyph(bool[,] Dots, int Width); // Dots[row - Top, x]

    static readonly Dictionary<string, Glyph> Cache = new();

    // ---------- the font: rows 0-6 (capitals, ascenders), rows 7-8 descenders ----------

    static readonly Dictionary<char, string> Shapes = new()
    {
        [' '] = "...|...|...|...|...|...|...",
        ['!'] = "#|#|#|#|#|.|#",
        ['"'] = "#.#|#.#",
        ['#'] = ".#.#.|.#.#.|#####|.#.#.|#####|.#.#.|.#.#.",
        ['$'] = "..#..|.####|#.#..|.###.|..#.#|####.|..#..",
        ['%'] = "##...|##..#|...#.|..#..|.#...|#..##|...##",
        ['&'] = ".##..|#..#.|#.#..|.#...|#.#.#|#..#.|.##.#",
        ['\''] = "#|#",
        ['('] = "..#|.#.|#..|#..|#..|.#.|..#",
        [')'] = "#..|.#.|..#|..#|..#|.#.|#..",
        ['*'] = ".....|..#..|#.#.#|.###.|#.#.#|..#..|.....",
        ['+'] = ".....|..#..|..#..|#####|..#..|..#..|.....",
        [','] = "..|..|..|..|..|.#|.#|#.",
        ['-'] = "....|....|....|####|....|....|....",
        ['.'] = ".|.|.|.|.|.|#",
        ['/'] = ".....|....#|...#.|..#..|.#...|#....|.....",
        ['0'] = ".###.|#...#|#..##|#.#.#|##..#|#...#|.###.",
        ['1'] = "..#..|.##..|..#..|..#..|..#..|..#..|.###.",
        ['2'] = ".###.|#...#|....#|...#.|..#..|.#...|#####",
        ['3'] = "#####|...#.|..#..|...#.|....#|#...#|.###.",
        ['4'] = "...#.|..##.|.#.#.|#..#.|#####|...#.|...#.",
        ['5'] = "#####|#....|####.|....#|....#|#...#|.###.",
        ['6'] = "..##.|.#...|#....|####.|#...#|#...#|.###.",
        ['7'] = "#####|....#|...#.|..#..|.#...|.#...|.#...",
        ['8'] = ".###.|#...#|#...#|.###.|#...#|#...#|.###.",
        ['9'] = ".###.|#...#|#...#|.####|....#|...#.|.##..",
        [':'] = ".|.|#|.|.|#|.",
        [';'] = "..|..|.#|..|..|.#|.#|#.",
        ['<'] = "...#|..#.|.#..|#...|.#..|..#.|...#",
        ['='] = ".....|.....|#####|.....|#####|.....|.....",
        ['>'] = "#...|.#..|..#.|...#|..#.|.#..|#...",
        ['?'] = ".###.|#...#|....#|...#.|..#..|.....|..#..",
        ['@'] = ".###.|#...#|#.###|#.#.#|#.###|#....|.###.",
        ['A'] = ".###.|#...#|#...#|#####|#...#|#...#|#...#",
        ['B'] = "####.|#...#|#...#|####.|#...#|#...#|####.",
        ['C'] = ".###.|#...#|#....|#....|#....|#...#|.###.",
        ['D'] = "###..|#..#.|#...#|#...#|#...#|#..#.|###..",
        ['E'] = "#####|#....|#....|####.|#....|#....|#####",
        ['F'] = "#####|#....|#....|####.|#....|#....|#....",
        ['G'] = ".###.|#...#|#....|#.###|#...#|#...#|.####",
        ['H'] = "#...#|#...#|#...#|#####|#...#|#...#|#...#",
        ['I'] = "###|.#.|.#.|.#.|.#.|.#.|###",
        ['J'] = "..###|...#.|...#.|...#.|...#.|#..#.|.##..",
        ['K'] = "#...#|#..#.|#.#..|##...|#.#..|#..#.|#...#",
        ['L'] = "#....|#....|#....|#....|#....|#....|#####",
        ['M'] = "#...#|##.##|#.#.#|#.#.#|#...#|#...#|#...#",
        ['N'] = "#...#|#...#|##..#|#.#.#|#..##|#...#|#...#",
        ['O'] = ".###.|#...#|#...#|#...#|#...#|#...#|.###.",
        ['P'] = "####.|#...#|#...#|####.|#....|#....|#....",
        ['Q'] = ".###.|#...#|#...#|#...#|#.#.#|#..#.|.##.#",
        ['R'] = "####.|#...#|#...#|####.|#.#..|#..#.|#...#",
        ['S'] = ".####|#....|#....|.###.|....#|....#|####.",
        ['T'] = "#####|..#..|..#..|..#..|..#..|..#..|..#..",
        ['U'] = "#...#|#...#|#...#|#...#|#...#|#...#|.###.",
        ['V'] = "#...#|#...#|#...#|#...#|#...#|.#.#.|..#..",
        ['W'] = "#...#|#...#|#...#|#.#.#|#.#.#|#.#.#|.#.#.",
        ['X'] = "#...#|#...#|.#.#.|..#..|.#.#.|#...#|#...#",
        ['Y'] = "#...#|#...#|.#.#.|..#..|..#..|..#..|..#..",
        ['Z'] = "#####|....#|...#.|..#..|.#...|#....|#####",
        ['['] = "###|#..|#..|#..|#..|#..|###",
        ['\\'] = ".....|#....|.#...|..#..|...#.|....#|.....",
        [']'] = "###|..#|..#|..#|..#|..#|###",
        ['^'] = "..#..|.#.#.|#...#",
        ['_'] = ".....|.....|.....|.....|.....|.....|#####",
        ['`'] = "#.|.#",
        ['a'] = ".....|.....|.###.|....#|.####|#...#|.####",
        ['b'] = "#....|#....|#.##.|##..#|#...#|#...#|####.",
        ['c'] = ".....|.....|.###.|#....|#....|#...#|.###.",
        ['d'] = "....#|....#|.##.#|#..##|#...#|#...#|.####",
        ['e'] = ".....|.....|.###.|#...#|#####|#....|.###.",
        ['f'] = "..##|.#..|.#..|###.|.#..|.#..|.#..",
        ['g'] = ".....|.....|.####|#...#|#...#|#...#|.####|....#|.###.",
        ['h'] = "#....|#....|#.##.|##..#|#...#|#...#|#...#",
        ['i'] = ".#.|...|##.|.#.|.#.|.#.|###",
        ['j'] = "...#|....|..##|...#|...#|...#|...#|#..#|.##.",
        ['k'] = "#...|#...|#..#|#.#.|##..|#.#.|#..#",
        ['l'] = "##.|.#.|.#.|.#.|.#.|.#.|###",
        ['m'] = ".....|.....|##.#.|#.#.#|#.#.#|#...#|#...#",
        ['n'] = ".....|.....|#.##.|##..#|#...#|#...#|#...#",
        ['o'] = ".....|.....|.###.|#...#|#...#|#...#|.###.",
        ['p'] = ".....|.....|####.|#...#|#...#|#...#|####.|#....|#....",
        ['q'] = ".....|.....|.####|#...#|#...#|#...#|.####|....#|....#",
        ['r'] = ".....|.....|#.##.|##..#|#....|#....|#....",
        ['s'] = ".....|.....|.####|#....|.###.|....#|####.",
        ['t'] = ".#..|.#..|####|.#..|.#..|.#.#|..#.",
        ['u'] = ".....|.....|#...#|#...#|#...#|#..##|.##.#",
        ['v'] = ".....|.....|#...#|#...#|#...#|.#.#.|..#..",
        ['w'] = ".....|.....|#...#|#...#|#.#.#|#.#.#|.#.#.",
        ['x'] = ".....|.....|#...#|.#.#.|..#..|.#.#.|#...#",
        ['y'] = ".....|.....|#...#|#...#|#...#|#...#|.####|....#|.###.",
        ['z'] = ".....|.....|#####|...#.|..#..|.#...|#####",
        ['{'] = "..#|.#.|.#.|#..|.#.|.#.|..#",
        ['|'] = "#|#|#|#|#|#|#",
        ['}'] = "#..|.#.|.#.|..#|.#.|.#.|#..",
        ['~'] = ".....|.....|.#...|#.#.#|...#.",
        ['ß'] = ".##..|#..#.|#..#.|#.##.|#...#|#...#|#.##.",
        ['ø'] = ".....|.....|.###.|#..##|#.#.#|##..#|.###.",
        ['Ø'] = ".###.|#..##|#.#.#|#.#.#|#.#.#|##..#|.###.",
        ['æ'] = ".....|.....|##.#.|..#.#|.####|#.#..|.#.##",
        ['Æ'] = ".####|#.#..|#.#..|#####|#.#..|#.#..|#.###",
        ['œ'] = ".....|.....|.#.#.|#.#.#|#.###|#.#..|.#.##",
        ['Œ'] = ".####|#.#..|#.#..|#.###|#.#..|#.#..|.####",
        ['ł'] = "##.|.#.|.##|##.|.#.|.#.|###",
        ['Ł'] = "#....|#....|#.#..|##...|#....|#....|#####",
        ['đ'] = "..###|....#|.##.#|#..##|#...#|#...#|.####",
        ['Đ'] = "###..|#..#.|#...#|###.#|#...#|#..#.|###..",
        ['ı'] = "...|...|##.|.#.|.#.|.#.|###",
        ['€'] = "..###|.#...|####.|.#...|####.|.#...|..###",
        ['–'] = "....|....|....|####|....|....|....",
        ['—'] = ".....|.....|.....|#####|.....|.....|.....",
        ['·'] = ".|.|.|#",
        ['’'] = "#|#",
        ['‘'] = "#|#",
        ['“'] = "#.#|#.#",
        ['”'] = "#.#|#.#",
        ['°'] = ".#.|#.#|.#.",
    };

    /// <summary>Accents, as shapes over (or for the cedilla and ogonek, under) the letter.</summary>
    static readonly Dictionary<char, (string Shape, bool Below)> Marks = new()
    {
        ['́'] = ("..#|.#.", false),   // acute
        ['̀'] = ("#..|.#.", false),   // grave
        ['̂'] = (".#.|#.#", false),   // circumflex
        ['̈'] = ("#.#", false),       // diaeresis
        ['̃'] = (".#.#|#.#.", false), // tilde
        ['̊'] = (".#.|#.#", false),   // ring
        ['̌'] = ("#.#|.#.", false),   // caron
        ['̆'] = ("#..#|.##.", false), // breve
        ['̄'] = ("###", false),       // macron
        ['̇'] = ("#", false),         // dot above
        ['̋'] = (".#.#|#.#.", false), // double acute
        ['̧'] = (".#.|#..", true),    // cedilla
        ['̨'] = (".#.|..#", true),    // ogonek
    };

    static bool[,] Parse(string shape, out int width)
    {
        var rows = shape.Split('|');
        width = rows.Max(r => r.Length);
        var dots = new bool[Rows, width];
        for (var y = 0; y < rows.Length; y++)
        for (var x = 0; x < rows[y].Length; x++)
            dots[y - Top, x] = rows[y][x] == '#';
        return dots;
    }

    /// <summary>A text element (letter with its accents) at the font's own size, or null if the font can't draw it.</summary>
    static Glyph? Get(string element)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(element, out var cached)) return cached;
            var glyph = Make(element);
            if (glyph is not null) Cache[element] = glyph;
            return glyph;
        }
    }

    static Glyph? Make(string element)
    {
        if (element.Length == 1 && Shapes.TryGetValue(element[0], out var own))
            return new Glyph(Parse(own, out var w), w);
        var parts = element.Normalize(NormalizationForm.FormD);
        if (parts.Length < 2 || !Shapes.ContainsKey(parts[0])) return null;
        var letter = parts[0] == 'i' ? 'ı' : parts[0]; // í: the accent takes the dot's place
        var dots = Parse(Shapes[letter], out var width);
        var capital = char.IsUpper(letter) || letter is 'b' or 'd' or 'f' or 'h' or 'k' or 'l' or 't';
        foreach (var c in parts[1..])
        {
            if (!Marks.TryGetValue(c, out var mark)) return null;
            var m = Parse(mark.Shape, out var mw);
            var mh = mark.Shape.Split('|').Length;
            var left = Math.Max(0, (width - mw + 1) / 2);
            // Over a lowercase letter the mark sits in rows 0-1; over a capital (or an ascender) in rows -2 and -1.
            var top = mark.Below ? 7 : (capital ? -2 : 2 - mh) + (mh == 1 ? (capital ? 1 : 0) : 0);
            if (mark.Below && letter is 'g' or 'j' or 'p' or 'q' or 'y') continue;
            for (var y = 0; y < mh; y++)
            for (var x = 0; x < mw && left + x < width; x++)
                if (m[y - Top, x])
                    dots[top + y - Top, left + x] = true;
        }
        return new Glyph(dots, width);
    }

    // ---------- making it bigger ----------

    static bool At(bool[,] g, int y, int x) => y >= 0 && x >= 0 && y < g.GetLength(0) && x < g.GetLength(1) && g[y, x];

    /// <summary>Scale2x (EPX), adding dots only: twice as big, diagonals stepped by one dot instead of two.</summary>
    static bool[,] Scale2(bool[,] g)
    {
        int h = g.GetLength(0), w = g.GetLength(1);
        var o = new bool[h * 2, w * 2];
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            bool p = g[y, x], a = At(g, y - 1, x), b = At(g, y, x + 1), c = At(g, y, x - 1), d = At(g, y + 1, x);
            // Only ever adds dots (fills the steps of a diagonal): square corners stay square.
            o[2 * y, 2 * x] = p || (c == a && c != d && a != b && a);
            o[2 * y, 2 * x + 1] = p || (a == b && a != c && b != d && b);
            o[2 * y + 1, 2 * x] = p || (d == c && d != b && c != a && c);
            o[2 * y + 1, 2 * x + 1] = p || (b == d && b != a && d != c && d);
        }
        return o;
    }

    /// <summary>Scale3x: three times as big, the same idea as <see cref="Scale2"/>.</summary>
    static bool[,] Scale3(bool[,] g)
    {
        int h = g.GetLength(0), w = g.GetLength(1);
        var o = new bool[h * 3, w * 3];
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            bool a = At(g, y - 1, x - 1), b = At(g, y - 1, x), c = At(g, y - 1, x + 1);
            bool d = At(g, y, x - 1), e = g[y, x], f = At(g, y, x + 1);
            bool gg = At(g, y + 1, x - 1), hh = At(g, y + 1, x), i = At(g, y + 1, x + 1);
            bool[] r = new bool[9];
            if (b != hh && d != f)
            {
                r[0] = d == b ? d : e;
                r[1] = (d == b && e != c) || (b == f && e != a) ? b : e;
                r[2] = b == f ? f : e;
                r[3] = (d == b && e != gg) || (d == hh && e != a) ? d : e;
                r[4] = e;
                r[5] = (b == f && e != i) || (hh == f && e != c) ? f : e;
                r[6] = d == hh ? d : e;
                r[7] = (d == hh && e != i) || (hh == f && e != gg) ? hh : e;
                r[8] = hh == f ? f : e;
            }
            else Array.Fill(r, e);
            for (var k = 0; k < 9; k++) o[3 * y + k / 3, 3 * x + k % 3] = e || r[k]; // adds dots only, as Scale2
        }
        return o;
    }

    static bool[,] Scale(bool[,] g, int s) => s switch
    {
        1 => g,
        2 => Scale2(g),
        3 => Scale3(g),
        4 => Scale2(Scale2(g)),
        _ => throw new ArgumentOutOfRangeException(nameof(s)),
    };

    /// <summary>Bold: every dot also lights the one to its right (one column wider).</summary>
    static bool[,] Embolden(bool[,] g)
    {
        int h = g.GetLength(0), w = g.GetLength(1);
        var o = new bool[h, w + 1];
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
            if (g[y, x]) o[y, x] = o[y, x + 1] = true;
        return o;
    }

    // ---------- lines ----------

    /// <summary>One line laid out at a scale: its dots (rows from the top of what it uses) and size.</summary>
    sealed record Line(bool[,] Dots)
    {
        public int Height => Dots.GetLength(0);
        public int Width => Dots.GetLength(1);
    }

    static Line? Layout(string text, int scale, bool bold, int gap)
    {
        var glyphs = new List<bool[,]>();
        foreach (var element in Elements(text))
        {
            if (Get(element) is { } g)
            {
                // Bold after scaling: one dot wider at the final size, not a doubled stroke.
                var big = Scale(g.Dots, scale);
                glyphs.Add(bold && element != " " ? Embolden(big) : big);
            }
            else if (Fallback?.Invoke(element, scale) is { } drawn)
            {
                // Font rows 0-8: put it into the glyph box (rows -2 to 8).
                var box = new bool[Rows * scale, drawn.GetLength(1)];
                for (var y = 0; y < drawn.GetLength(0) && y + (0 - Top) * scale < box.GetLength(0); y++)
                for (var x = 0; x < drawn.GetLength(1); x++)
                    box[y + (0 - Top) * scale, x] = drawn[y, x];
                glyphs.Add(box);
            }
        }
        if (glyphs.Count == 0) return null;
        var space = gap * scale;
        var width = glyphs.Sum(g => g.GetLength(1)) + space * (glyphs.Count - 1);
        var full = new bool[Rows * scale, width];
        var at = 0;
        foreach (var g in glyphs)
        {
            for (var y = 0; y < g.GetLength(0); y++)
            for (var x = 0; x < g.GetLength(1); x++)
                full[y, at + x] |= g[y, x];
            at += g.GetLength(1) + space;
        }
        // Only the rows it uses, but always from the capitals' top to the baseline.
        int first = (0 - Top) * scale, last = (6 - Top + 1) * scale - 1;
        for (var y = 0; y < full.GetLength(0); y++)
            if (Enumerable.Range(0, width).Any(x => full[y, x])) { first = Math.Min(first, y); last = Math.Max(last, y); }
        var dotsUsed = new bool[last - first + 1, width];
        for (var y = first; y <= last; y++)
        for (var x = 0; x < width; x++)
            dotsUsed[y - first, x] = full[y, x];
        return new Line(dotsUsed);
    }

    static IEnumerable<string> Elements(string text)
    {
        var e = StringInfo.GetTextElementEnumerator(text.Normalize(NormalizationForm.FormC));
        while (e.MoveNext()) yield return (string)e.Current;
    }

    /// <summary>The biggest way to draw a line in <paramref name="width"/> × <paramref name="height"/> dots: scale, bold, then tighter.</summary>
    static IEnumerable<Line> Candidates(string text, int width, int height, bool bold)
    {
        foreach (var scale in new[] { 4, 3, 2, 1 })
        {
            if (bold && Layout(text, scale, true, 1) is { } b && b.Width <= width && b.Height <= height) yield return b;
            if (Layout(text, scale, false, 1) is { } r && r.Width <= width && r.Height <= height) yield return r;
        }
        if (Layout(text, 1, false, 0) is { } tight && tight.Height <= height) yield return tight; // may be cut at the sides
    }

    /// <summary>
    /// One or two rows of text on a <paramref name="width"/> × <paramref name="height"/> LED sign, as lit
    /// dots: as big as fits, centred. With two rows the first is as big as possible, then the second.
    /// </summary>
    public static bool[,] Render(string top, string? bottom, int width, int height)
    {
        var sign = new bool[height, width];
        if (string.IsNullOrWhiteSpace(bottom))
        {
            if (Candidates(top, width, height, bold: true).FirstOrDefault() is { } line)
                Place(sign, line, (height - line.Height) / 2);
            return sign;
        }
        foreach (var upper in Candidates(top, width, height, bold: true))
        {
            var room = height - upper.Height - 1;
            if (Candidates(bottom, width, room, bold: false).FirstOrDefault() is not { } lower) continue;
            var gap = Math.Min(2, height - upper.Height - lower.Height);
            var y = (height - upper.Height - lower.Height - gap) / 2;
            Place(sign, upper, y);
            Place(sign, lower, y + upper.Height + gap);
            return sign;
        }
        // Not even the smallest pair fits: the first row alone.
        return Render(top, null, width, height);
    }

    static void Place(bool[,] sign, Line line, int top)
    {
        int width = sign.GetLength(1), left = (width - line.Width) / 2;
        for (var y = 0; y < line.Height; y++)
        for (var x = 0; x < line.Width; x++)
        {
            int sy = top + y, sx = left + x;
            if (sy >= 0 && sx >= 0 && sy < sign.GetLength(0) && sx < width && line.Dots[y, x]) sign[sy, sx] = true;
        }
    }

    /// <summary>Whether the font itself draws this character (with its accents), without the fallback.</summary>
    public static bool Has(string element) => Get(element) is not null;
}
