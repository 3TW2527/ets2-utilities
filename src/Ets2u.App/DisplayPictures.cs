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
