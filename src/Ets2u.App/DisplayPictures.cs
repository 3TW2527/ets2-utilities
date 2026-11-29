using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ets2u.Core;
using Ets2u.Core.Display;

namespace Ets2u.App;

/// <summary>WPF's side of the destination display: reading pictures, drawing text as LEDs, previews.</summary>
public static class DisplayPictures
{
    /// <summary>PNG, JPG, BMP or GIF (first frame).</summary>
    public static SignBitmap Load(string path)
    {
        using var stream = File.OpenRead(path);
        return Decode(stream);
    }

    public static SignBitmap Decode(Stream stream)
    {
        var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
        return FromSource(frame);
    }

    /// <summary>
    /// The picture on the clipboard: a copied image, or a copied picture file (Explorer). Null when
    /// there's neither. Must run on the UI thread.
    /// </summary>
    public static SignBitmap? FromClipboard()
    {
        if (Clipboard.ContainsFileDropList() && Clipboard.GetFileDropList() is { Count: > 0 } files
            && files[0] is { } file && BusDisplayPicture(file))
            return Load(file);
        // Browsers and most editors also put PNG bytes on the clipboard: they keep transparency.
        if (Clipboard.GetData("PNG") is MemoryStream png) return Decode(png);
        return Clipboard.ContainsImage() && Clipboard.GetImage() is { } image ? FromSource(image) : null;
    }

    /// <summary>Keeps a pasted picture as a file, so it can be built into the mod: settings\display_pictures\pasted-….png.</summary>
    public static string SavePasted(SignBitmap picture)
    {
        var dir = Path.Combine(AppDirs.Settings, "display_pictures");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"pasted-{DateTime.Now:yyyyMMdd-HHmmss-fff}.png");
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(ToSource(picture)));
        using var file = File.Create(path);
        encoder.Save(file);
        return path;
    }

    static bool BusDisplayPicture(string file) =>
        new[] { ".png", ".bmp", ".jpg", ".jpeg", ".gif" }.Contains(Path.GetExtension(file).ToLowerInvariant());

    static SignBitmap FromSource(BitmapSource source)
    {
        var bgra = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int w = bgra.PixelWidth, h = bgra.PixelHeight;
        var pixels = new int[w * h];
        bgra.CopyPixels(pixels, w * 4, 0);
        var bitmap = new SignBitmap(w, h);
        for (var i = 0; i < pixels.Length; i++) bitmap.Pixels[i] = (uint)pixels[i]; // BGRA bytes = 0xAARRGGBB
        return bitmap;
    }

    public static BitmapSource ToSource(SignBitmap bitmap)
    {
        var source = BitmapSource.Create(bitmap.Width, bitmap.Height, 96, 96, PixelFormats.Bgra32, null,
            bitmap.Pixels.Select(p => (int)p).ToArray(), bitmap.Width * 4);
        source.Freeze();
        return source;
    }

    /// <summary>An unlit LED on the LED signs: dark grey, so the dots show.</summary>
    public const uint SignUnlit = 0xFF1C1C1C;

    /// <summary>
    /// What an LED sign of <paramref name="w"/> × <paramref name="h"/> shows, one colour per LED: one or two
    /// rows of text lit in <paramref name="colour"/>, or a picture (in memory or a file) fitted as its style
    /// says, or all LEDs off. Dark pixels become unlit LEDs. Must run on a WPF (STA) thread.
    /// </summary>
    public static SignBitmap SignDots(SignBitmap? picture, string? path, SignStyle? style, string? top, string? bottom, uint colour, int w, int h)
    {
        if (top is not null)
        {
            LedFont.Fallback ??= FallbackGlyph;
            var lit = LedFont.Render(top, bottom, w, h);
            return new SignBitmap(w, h, (x, y) => lit[y, x] ? colour : SignUnlit);
        }
        if (picture is null && path is null) return new SignBitmap(w, h, SignUnlit);
        picture ??= Load(path!);
        var s = (style ?? new SignStyle()).Clone();
        (s.Width, s.Height) = (w, h);
        var fitted = SignRender.ToDots(picture, s);
        var mono = SignRender.ParseColor(s.LedColor);
        return new SignBitmap(w, h, (x, y) =>
        {
            var p = fitted[x, y];
            if (mono is { } m) return LedDots.IsLit(p, false) ? m : SignUnlit;
            return Math.Max(Math.Max(p >> 16 & 0xFF, p >> 8 & 0xFF), p & 0xFF) < 0x1C ? SignUnlit : 0xFF000000 | p;
        });
    }

    /// <summary>
    /// A character the LED font doesn't have (Chinese, say), drawn in a system font to fill the font's
    /// rows 0 to 8 at <paramref name="scale"/>: lit or not, no smoothing. Must run on a WPF (STA) thread.
    /// </summary>
    public static bool[,]? FallbackGlyph(string text, int scale)
    {
        var h = 9 * scale;
        var face = new Typeface(new FontFamily("Microsoft JhengHei, Microsoft YaHei, Yu Gothic, Malgun Gothic, Segoe UI, Arial"),
            FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        var formatted = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, h, Brushes.White, 1.0);
        var geometry = formatted.BuildGeometry(new Point(0, 0));
        var bounds = geometry.Bounds;
        if (bounds.IsEmpty || bounds.Width < 0.5) return null;
        var fit = Math.Min(1, h / bounds.Height);
        var w = Math.Max(1, (int)Math.Ceiling(bounds.Width * fit));
        var visual = new DrawingVisual();
        RenderOptions.SetEdgeMode(visual, EdgeMode.Aliased);
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, w, h));
            dc.PushTransform(new TranslateTransform((w - bounds.Width * fit) / 2, (h - bounds.Height * fit) / 2));
            dc.PushTransform(new ScaleTransform(fit, fit));
            dc.PushTransform(new TranslateTransform(-bounds.X, -bounds.Y));
            dc.DrawGeometry(Brushes.White, null, geometry);
        }
        var target = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        target.Render(visual);
        var pixels = FromSource(target);
        var dots = new bool[h, w];
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
            dots[y, x] = (pixels[x, y] >> 8 & 0xFF) > 110;
        return dots;
    }

    /// <summary>An LED sign as it looks, round dots and all, for previews.</summary>
    public static SignBitmap SignLooks(SignBitmap dots) => LedDots.Render(dots, 4, 4, colour: true);

    /// <summary>
    /// Text as one pixel per LED: the destination large and bold on top, the next stop smaller
    /// below (or the destination alone, filling the sign). White on black, lit/unlit only, for
    /// <see cref="SignRender"/> to light in the LED colour. Must run on a WPF (STA) thread.
    /// </summary>
    public static SignBitmap TextSign(string top, string? bottom, int width, int height)
    {
        var visual = new DrawingVisual();
        TextOptions.SetTextRenderingMode(visual, TextRenderingMode.Aliased);
        TextOptions.SetTextFormattingMode(visual, TextFormattingMode.Display);
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, width, height));
            if (bottom is null)
                DrawLine(dc, top, width, 0, height, bold: true, maxSize: height * 0.8);
            else
            {
                var split = (int)Math.Round(height * 0.6);
                DrawLine(dc, top, width, 0, split, bold: true, maxSize: split * 0.95);
                DrawLine(dc, bottom, width, split, height - split, bold: false, maxSize: (height - split) * 1.0);
            }
        }
        var target = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        target.Render(visual);
        var sign = FromSource(target);
        // Crisp LEDs: each one on or off.
        for (var i = 0; i < sign.Pixels.Length; i++)
            sign.Pixels[i] = (sign.Pixels[i] >> 8 & 0xFF) > 110 ? 0xFFFFFFFF : 0xFF000000;
        return sign;
    }

    /// <summary>One centred line, as large as fits the band (pixel-sized text, no anti-aliasing hint).</summary>
    static void DrawLine(DrawingContext dc, string text, int width, double top, double band, bool bold, double maxSize)
    {
        var face = new Typeface(new FontFamily("Arial"), FontStyles.Normal, bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal);
        FormattedText Make(double size) => new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, Brushes.White, 1.0);
        var size = maxSize;
        var ft = Make(size);
        while (size > 5 && (ft.Width > width - 2 || ft.Height > band + 1)) ft = Make(size -= 0.5);
        dc.DrawText(ft, new Point(Math.Round((width - ft.Width) / 2), Math.Round(top + (band - ft.Height) / 2)));
    }
}
