using System.IO;
using Ets2u.Core.Display;
using Ets2u.Core.Features;

namespace Ets2u.App;

/// <summary>
/// Something for an LED sign to show: a picture (in memory or a file), pages of pictures that take turns,
/// one or two rows of text, or nothing.
/// </summary>
public sealed record SignSource(string Key, string Why, SignBitmap? Picture = null, string? Path = null, SignStyle? Style = null,
    string? Top = null, string? Bottom = null, uint Colour = 0, SignBitmap[]? Pages = null, double[]? Seconds = null, long Started = 0)
{
    static int _next;
    public static readonly SignSource Blank = new("blank", "nothing (all LEDs off)");

    public static SignSource FromPicture(SignBitmap picture, SignStyle style, string why) =>
        new($"pic#{Interlocked.Increment(ref _next)}|{style.LedColor}", why, Picture: picture, Style: style.Clone());

    /// <summary>Pictures shown in turn, each for its own number of seconds, round and round from the first.</summary>
    public static SignSource FromPages(SignBitmap[] pages, double[] seconds, SignStyle style, string why) =>
        new($"pages#{Interlocked.Increment(ref _next)}|{style.LedColor}", why, Picture: pages[0], Style: style.Clone(),
            Pages: pages, Seconds: seconds, Started: Environment.TickCount64);

    /// <summary>
    /// For pages: the one showing at <paramref name="now"/> (a <see cref="Environment.TickCount64"/>), as a
    /// single picture, and when the next one is due. Anything else is itself, with no change due.
    /// </summary>
    public (SignSource Now, long NextAt) PageAt(long now)
    {
        if (Pages is not { Length: > 1 } pages || Seconds is null) return (this, long.MaxValue);
        var ms = Seconds.Select(s => Math.Max(100L, (long)Math.Round(s * 1000))).ToArray();
        var into = (now - Started) % ms.Sum();
        var page = 0;
        while (into >= ms[page]) into -= ms[page++];
        return (this with { Key = $"{Key}|p{page}", Picture = pages[page], Pages = null }, now + ms[page] - into);
    }

    public static SignSource FromFile(string path, SignStyle style, string why) =>
        new($"file|{path}|{File.GetLastWriteTimeUtc(path).Ticks}|{style.LedColor}", why, Path: path, Style: style.Clone());

    public static SignSource FromText(string top, string? bottom, uint colour, string why) =>
        new($"text|{top}|{bottom}|{colour:X8}", why, Top: top, Bottom: bottom, Colour: colour);
}

/// <summary>
/// What each LED sign shows without an override, for the live engine and the page's previews alike:
/// during a trip the signs' trip display (the same for every size), else that size's own static display.
/// </summary>
public static class SignPlan
{
    public static SignSource For(BusDisplaySettings s, JobPlaces? job, string route, int slot)
    {
        var colour = BusDisplay.Argb(s.SignColor);
        if (job is not null)
            switch (s.SignTrip)
            {
                case SignTripMode.Destination:
                    return SignSource.FromText(job.Final, null, colour, $"\"{job.Final}\"");
                case SignTripMode.CustomText:
                {
                    var text = BusDisplay.SignTripText(s, BusDisplay.SignRouteFor(s, route), job.Final);
                    return SignSource.FromText(text, null, colour, $"\"{text}\"");
                }
                case SignTripMode.NextStop:
                {
                    // On the last leg the next stop is the destination: one row.
                    var bottom = job.Next is { } next && !SamePlace(job, next) ? (s.NextStopLabel.Trim() + " " + next).Trim() : null;
                    return SignSource.FromText(job.Final, bottom, colour, bottom is null ? $"\"{job.Final}\"" : $"\"{job.Final}\" / \"{bottom}\"");
                }
            }
        var stat = s.SignStaticFor(slot);
        switch (stat.Kind)
        {
            case StaticDisplay.Picture when File.Exists(stat.PicturePath):
                return SignSource.FromFile(stat.PicturePath, new SignStyle { LedColor = stat.LedColor }, "the static picture");
            case StaticDisplay.Text when BusDisplay.StaticContent(stat.Text) is { Length: > 0 } text:
                return SignSource.FromText(text, null, BusDisplay.Argb(stat.Color), "the static text");
        }
        if (job is null && s.SignTrip == SignTripMode.CustomText)
        {
            // Without a trip and no static display: my text with an empty destination.
            var text = BusDisplay.SignTripText(s, BusDisplay.SignRouteFor(s, route), "");
            if (text.Length > 0) return SignSource.FromText(text, null, colour, $"\"{text}\"");
        }
        return SignSource.Blank;
    }

    static bool SamePlace(JobPlaces job, string next) =>
        job.NextId is not null && job.FinalId is not null
            ? job.NextId == job.FinalId
            : string.Equals(next, job.Final, StringComparison.CurrentCultureIgnoreCase);

    /// <summary>
    /// One colour per LED at the sign's size. Pictures show pixel for pixel, so one of another size
    /// draws nothing (and <paramref name="error"/> says why). Must run on a WPF (STA) thread.
    /// </summary>
    public static SignBitmap Draw(SignSource source, ModelSigns.Size size, out string? error)
    {
        error = null;
        if (source.Top is null && (source.Picture is not null || source.Path is not null))
        {
            var picture = source.Picture ?? DisplayPictures.Load(source.Path!);
            if (picture.Width != size.W || picture.Height != size.H)
            {
                error = $"the picture is {picture.Width} × {picture.Height}, not {size.W} × {size.H}";
                return new SignBitmap(size.W, size.H, DisplayPictures.SignUnlit);
            }
            return DisplayPictures.SignDots(picture, null, source.Style, null, null, 0, size.W, size.H);
        }
        return DisplayPictures.SignDots(null, null, null, source.Top, source.Bottom, source.Colour, size.W, size.H);
    }
}
