namespace Ets2u.Core.Display;

/// <summary>A picture for the destination display: 0xAARRGGBB pixels, row by row from the top.</summary>
public sealed class SignBitmap
{
    public int Width { get; }
    public int Height { get; }
    public uint[] Pixels { get; }

    public SignBitmap(int width, int height, uint fill = 0xFF000000)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width), "A picture needs a size.");
        Width = width;
        Height = height;
        Pixels = new uint[width * height];
        Array.Fill(Pixels, fill);
    }

    public SignBitmap(int width, int height, Func<int, int, uint> pixel) : this(width, height)
    {
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
            Pixels[y * width + x] = pixel(x, y);
    }

    public uint this[int x, int y]
    {
        get => Pixels[y * Width + x];
        set => Pixels[y * Width + x] = value;
    }

    /// <summary>Each pixel becomes a <paramref name="fx"/> × <paramref name="fy"/> block: sharp edges when the game scales it.</summary>
    public SignBitmap Blocks(int fx, int fy) => new(Width * fx, Height * fy, (x, y) => this[x / fx, y / fy]);

    /// <summary>
    /// The picture fitted inside <paramref name="width"/> × <paramref name="height"/>, keeping its shape,
    /// centred on <paramref name="background"/>. Shrinking averages the pixels each dot covers;
    /// growing repeats pixels. (A first version: Phase 1 adds fill, stretch and frames.)
    /// </summary>
    public SignBitmap FitInto(int width, int height, uint background = 0xFF000000)
    {
        var scale = Math.Min((double)width / Width, (double)height / Height);
        // Whole-number growth keeps pixel art crisp.
        if (scale >= 1) scale = Math.Floor(scale);
        var w = Math.Clamp((int)Math.Round(Width * scale), 1, width);
        var h = Math.Clamp((int)Math.Round(Height * scale), 1, height);
        var scaled = Resample(w, h);
        var result = new SignBitmap(width, height, background);
        int left = (width - w) / 2, top = (height - h) / 2;
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
            result[left + x, top + y] = Over(background, scaled[x, y]);
        return result;
    }

    /// <summary>Box filter when shrinking, nearest pixel when growing.</summary>
    public SignBitmap Resample(int width, int height)
    {
        var result = new SignBitmap(width, height);
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            int x0 = x * Width / width, x1 = Math.Max(x0 + 1, (x + 1) * Width / width);
            int y0 = y * Height / height, y1 = Math.Max(y0 + 1, (y + 1) * Height / height);
            double a = 0, r = 0, g = 0, b = 0;
            for (var sy = y0; sy < y1; sy++)
            for (var sx = x0; sx < x1; sx++)
            {
                var p = this[sx, sy];
                var pa = (p >> 24) / 255.0;
                a += pa;
                r += (p >> 16 & 0xFF) * pa;
                g += (p >> 8 & 0xFF) * pa;
                b += (p & 0xFF) * pa;
            }
            var n = (x1 - x0) * (y1 - y0);
            result[x, y] = a <= 0 ? 0 : Argb(a / n, r / a, g / a, b / a);
        }
        return result;
    }

    /// <summary>Fewer colours per channel (2–256 levels): flat areas make a much shorter pixel markup.</summary>
    public SignBitmap Posterize(int levels)
    {
        levels = Math.Clamp(levels, 2, 256);
        uint Q(uint v) => (uint)Math.Round(Math.Round(v * (levels - 1) / 255.0) * 255.0 / (levels - 1));
        return new SignBitmap(Width, Height, (x, y) =>
        {
            var p = this[x, y];
            return p & 0xFF000000 | Q(p >> 16 & 0xFF) << 16 | Q(p >> 8 & 0xFF) << 8 | Q(p & 0xFF);
        });
    }

    static uint Argb(double a, double r, double g, double b) =>
        (uint)Math.Round(a * 255) << 24 | (uint)Math.Round(r) << 16 | (uint)Math.Round(g) << 8 | (uint)Math.Round(b);

    /// <summary><paramref name="top"/> drawn over an opaque <paramref name="under"/>.</summary>
    public static uint Over(uint under, uint top)
    {
        var a = (top >> 24) / 255.0;
        uint Mix(int shift) => (uint)Math.Round(((top >> shift) & 0xFF) * a + ((under >> shift) & 0xFF) * (1 - a));
        return 0xFF000000 | Mix(16) << 16 | Mix(8) << 8 | Mix(0);
    }

    /// <summary>The game's colour notation, AABBGGRR, as in &lt;color value=FF03B0FA&gt; (amber).</summary>
    public static string GameColor(uint argb) =>
        $"{argb >> 24:X2}{argb & 0xFF:X2}{argb >> 8 & 0xFF:X2}{argb >> 16 & 0xFF:X2}";
}
