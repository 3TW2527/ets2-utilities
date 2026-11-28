namespace Ets2u.Core.Display;

/// <summary>
/// Draws a sign the way a real LED matrix looks, after the user's OMSI generator (dcgen,
/// internal/render/pieces.go renderSection). A base of unlit dots, then a tile pasted at every lit
/// pixel: a bright core, a dimmer one-pixel halo that overlaps the gap so neighbours glow together,
/// and dimmer still corners. dcgen's tile is 4 x 4 at a pitch of 3 (core 2 x 2), with halo and
/// corners at about 65 % and 38 % of the core (81a600 and 4c6200 against c6ff00); unlit dots are
/// #212121. Here the tile grows with the pitch, and each LED takes the colour of its pixel instead
/// of one fixed colour.
/// </summary>
public static class LedDots
{
    public const uint Unlit = 0xFF212121;
    const double Halo = 0x81 / (double)0xC6, Corner = 0x4C / (double)0xC6;

    /// <summary>A pixel counts as lit when its brightness is over this (dcgen: luma &gt; 128).</summary>
    public const int LitThreshold = 128;

    /// <param name="dots">One pixel per LED.</param>
    /// <param name="pitchX">Picture pixels per LED, across (dcgen: 3).</param>
    /// <param name="pitchY">Picture pixels per LED, down.</param>
    /// <param name="colour">Keep each pixel's colour; otherwise every lit LED is <paramref name="mono"/>.</param>
    public static SignBitmap Render(SignBitmap dots, int pitchX, int pitchY, bool colour = true, uint mono = 0xFFFFCC00)
    {
        if (pitchX < 2 || pitchY < 2) throw new ArgumentException("An LED needs at least 2 x 2 pixels: one for the light, one for the gap.");
        var canvas = new SignBitmap(dots.Width * pitchX + 1, dots.Height * pitchY + 1, 0xFF000000);

        // Unlit dots: the core of every cell, with a one-pixel black gap.
        for (var row = 0; row < dots.Height; row++)
        for (var col = 0; col < dots.Width; col++)
            Fill(canvas, col * pitchX + 1, row * pitchY + 1, pitchX - 1, pitchY - 1, Unlit);

        for (var row = 0; row < dots.Height; row++)
        for (var col = 0; col < dots.Width; col++)
        {
            var p = dots[col, row];
            if (!IsLit(p, colour)) continue;
            var c = colour ? p | 0xFF000000 : mono;
            PasteTile(canvas, col * pitchX, row * pitchY, pitchX + 1, pitchY + 1, c);
        }
        return canvas;
    }

    /// <summary>
    /// The picture centred on black at the panel's shape (512 × 85 units), so the game's stretch to
    /// the whole panel keeps every LED round instead of pulling a 4 : 1 sign out to 6 : 1.
    /// </summary>
    public static SignBitmap FitPanel(SignBitmap picture, double aspect = (double)PanelMarkup.PanelWidth / PanelMarkup.PanelHeight)
    {
        var (w, h) = (double)picture.Width / picture.Height < aspect
            ? ((int)Math.Round(picture.Height * aspect), picture.Height)
            : (picture.Width, (int)Math.Round(picture.Width / aspect));
        var result = new SignBitmap(w, h, 0xFF000000);
        int left = (w - picture.Width) / 2, top = (h - picture.Height) / 2;
        for (var y = 0; y < picture.Height; y++)
        for (var x = 0; x < picture.Width; x++)
            result[left + x, top + y] = picture[x, y];
        return result;
    }

    /// <summary>dcgen's tile at any size: the core inside, a halo ring, dimmer corners.</summary>
    static void PasteTile(SignBitmap canvas, int x0, int y0, int w, int h, uint c)
    {
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var edgeX = x == 0 || x == w - 1;
            var edgeY = y == 0 || y == h - 1;
            var tint = edgeX && edgeY ? Scale(c, Corner) : edgeX || edgeY ? Scale(c, Halo) : c;
            var (cx, cy) = (x0 + x, y0 + y);
            if (cx >= canvas.Width || cy >= canvas.Height) continue;
            // Overlapping halos keep the brighter light, so lit neighbours glow into each other.
            canvas[cx, cy] = Brighter(canvas[cx, cy], tint);
        }
    }

    static void Fill(SignBitmap canvas, int x0, int y0, int w, int h, uint c)
    {
        for (var y = y0; y < y0 + h && y < canvas.Height; y++)
        for (var x = x0; x < x0 + w && x < canvas.Width; x++)
            canvas[x, y] = c;
    }

    /// <summary>
    /// Whether an LED is on. One colour: brighter than half (dcgen's rule). Own colours: any channel
    /// over half, so a pure red or blue counts too. Transparent pixels are off.
    /// </summary>
    public static bool IsLit(uint p, bool colour) =>
        p >> 24 >= 0x80 && (Luma(p) > LitThreshold || (colour && Max(p) > LitThreshold));

    static int Luma(uint p) => (int)(0.299 * (p >> 16 & 0xFF) + 0.587 * (p >> 8 & 0xFF) + 0.114 * (p & 0xFF));
    static int Max(uint p) => (int)Math.Max(p >> 16 & 0xFF, Math.Max(p >> 8 & 0xFF, p & 0xFF));

    static uint Scale(uint c, double f)
    {
        uint S(int shift) => (uint)Math.Round(((c >> shift) & 0xFF) * f);
        return 0xFF000000 | S(16) << 16 | S(8) << 8 | S(0);
    }

    static uint Brighter(uint a, uint b) => Luma(b) > Luma(a) ? b : a;
}
