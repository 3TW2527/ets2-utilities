namespace Ets2u.Core.Display;

/// <summary>How a picture becomes the sign: one dot per LED, then the LED look.</summary>
public enum SignLook
{
    /// <summary>Round LEDs with gaps and unlit dots, after the user's OMSI generator. The mod removes the game's own grid.</summary>
    LedDots,

    /// <summary>Square, sharp pixels.</summary>
    Plain,
}

/// <summary>What to do when the picture isn't the sign's shape.</summary>
public enum SignFit
{
    /// <summary>Keep its shape; black around it.</summary>
    Fit,

    /// <summary>Fill the sign; the edges that don't fit are cut off.</summary>
    Fill,

    /// <summary>Stretch to the sign's shape.</summary>
    Stretch,
}

/// <summary>The settings that turn a picture into a destination display texture.</summary>
public sealed class SignStyle
{
    /// <summary>LEDs across and down. 0 = the picture's own size (capped at <see cref="SignRender.MaxDots"/>).</summary>
    public int Width { get; set; }
    public int Height { get; set; }

    public SignLook Look { get; set; } = SignLook.LedDots;
    public SignFit Fit { get; set; } = SignFit.Fit;

    /// <summary>
    /// "FFCC00": every lit LED in this colour (a one-colour sign such as a 1-bit BMP; lit = brighter
    /// than half). Empty: each LED keeps its pixel's colour.
    /// </summary>
    public string LedColor { get; set; } = "";

    /// <summary>Black either side (or above and below) so the sign keeps its shape on the 512 × 85 panel.</summary>
    public bool KeepShape { get; set; } = true;

    public SignStyle Clone() => (SignStyle)MemberwiseClone();
}

/// <summary>
/// Turns any picture into the texture the destination display shows. Measured in the game
/// (ETS2 1.62): the panel is 512 × 85 units; with the game's LED grid removed it draws far finer
/// than its 256 × 32 render target suggests, and LED dots at a pitch of 3 picture pixels per LED
/// show every LED of 128 × 32 and 160 × 24 signs.
/// </summary>
public static class SignRender
{
    /// <summary>Picture pixels per LED for the LED look (the user's OMSI generator uses 3).</summary>
    public const int Pitch = 3;

    /// <summary>The largest sign tested to show every LED; bigger pictures are scaled down to fit.</summary>
    public static readonly (int Width, int Height) MaxDots = (160, 32);

    /// <summary>The panel's shape: 512 × 85 units.</summary>
    public const double PanelAspect = (double)PanelMarkup.PanelWidth / PanelMarkup.PanelHeight;

    /// <summary>The sign size in LEDs a picture gets with this style.</summary>
    public static (int Width, int Height) Dots(SignBitmap picture, SignStyle style)
    {
        if (style.Width > 0 && style.Height > 0)
            return (Math.Min(style.Width, MaxDots.Width), Math.Min(style.Height, MaxDots.Height));
        // The picture's own size, scaled down (keeping its shape) when it's bigger than the sign.
        var scale = Math.Min(1, Math.Min((double)MaxDots.Width / picture.Width, (double)MaxDots.Height / picture.Height));
        return (Math.Max(1, (int)Math.Round(picture.Width * scale)), Math.Max(1, (int)Math.Round(picture.Height * scale)));
    }

    /// <summary>A plain-language hint about a picture's size, for the app.</summary>
    public static string SizeHint(SignBitmap picture, SignStyle style)
    {
        var (w, h) = Dots(picture, style);
        var (mw, mh) = MaxDots;
        var own = $"{picture.Width} × {picture.Height}";
        if (picture.Width == w && picture.Height == h)
            return $"{own}: one pixel per LED, shown as it is. Pictures up to {mw} × {mh} show every LED.";
        return picture.Width > mw || picture.Height > mh
            ? $"{own} is bigger than {mw} × {mh}, the most the display shows sharply: it becomes {w} × {h} LEDs."
            : $"{own} becomes a {w} × {h} LED sign.";
    }

    /// <summary>One colour per LED, at the sign's size.</summary>
    public static SignBitmap ToDots(SignBitmap picture, SignStyle style)
    {
        var (w, h) = Dots(picture, style);
        if (picture.Width == w && picture.Height == h) return picture;
        return style.Fit switch
        {
            SignFit.Stretch => picture.Resample(w, h),
            SignFit.Fill => Fill(picture, w, h),
            _ => picture.FitInto(w, h),
        };
    }

    static SignBitmap Fill(SignBitmap picture, int w, int h)
    {
        var scale = Math.Max((double)w / picture.Width, (double)h / picture.Height);
        int sw = Math.Max(w, (int)Math.Ceiling(picture.Width * scale)), sh = Math.Max(h, (int)Math.Ceiling(picture.Height * scale));
        var big = picture.Resample(sw, sh);
        int left = (sw - w) / 2, top = (sh - h) / 2;
        return new SignBitmap(w, h, (x, y) => big[left + x, top + y]);
    }

    /// <summary>The finished texture for the display: LED dots or sharp pixels, padded to the panel's shape.</summary>
    public static SignBitmap Render(SignBitmap picture, SignStyle style)
    {
        var dots = ToDots(picture, style);
        uint? mono = ParseColor(style.LedColor);
        SignBitmap texture = style.Look == SignLook.LedDots
            ? LedDots.Render(dots, Pitch, Pitch, colour: mono is null, mono: mono ?? 0)
            : Blocks(mono is { } m ? Mono(dots, m) : dots);
        return style.KeepShape ? LedDots.FitPanel(texture, PanelAspect) : texture;
    }

    /// <summary>Whole-pixel enlargement, so the game's (nearest) filtering keeps each pixel square.</summary>
    static SignBitmap Blocks(SignBitmap dots)
    {
        var f = Math.Max(1, Math.Min(1024 / dots.Width, 1024 / dots.Height));
        return dots.Blocks(f, f);
    }

    static SignBitmap Mono(SignBitmap dots, uint colour) =>
        new(dots.Width, dots.Height, (x, y) => LedDots.IsLit(dots[x, y], false) ? colour : 0xFF000000);

    /// <summary>"FFCC00" or "#ffcc00" → 0xFFFFCC00; empty or invalid → null.</summary>
    public static uint? ParseColor(string? text)
    {
        var t = (text ?? "").Trim().TrimStart('#');
        return t.Length == 6 && uint.TryParse(t, System.Globalization.NumberStyles.HexNumber, null, out var v) ? 0xFF000000 | v : null;
    }
}
