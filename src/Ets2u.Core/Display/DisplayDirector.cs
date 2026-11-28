using System.Globalization;
using Ets2u.Core.Features;

namespace Ets2u.Core.Display;

/// <summary>Where a job is going, as the plugin reports it.</summary>
/// <param name="Final">The job's destination as the game's language names it: the name the display shows.</param>
/// <param name="FinalId">Its city token, e.g. "venezia".</param>
/// <param name="Next">A coach job's next stop (null for a delivery, or when it's the last stop).</param>
public sealed record JobPlaces(string Final, string? FinalId, string? Next, string? NextId)
{
    public static JobPlaces? From(IReadOnlyDictionary<string, string> job)
    {
        if (Num(job.GetValueOrDefault("bus.stages.count")) is { } count && count >= 1)
        {
            var last = count - 1;
            var current = Math.Clamp(Num(job.GetValueOrDefault("bus.stages.current")) ?? 0, 0, last);
            var final = job.GetValueOrDefault($"destination_stop.name[{last}]");
            if (string.IsNullOrEmpty(final)) return null;
            var finalId = Id(job.GetValueOrDefault($"destination_stop.id[{last}]"));
            string? next = null, nextId = null;
            if (current < last)
            {
                next = job.GetValueOrDefault($"destination_stop.name[{current}]") is { Length: > 0 } n ? n : null;
                nextId = Id(job.GetValueOrDefault($"destination_stop.id[{current}]"));
            }
            return new JobPlaces(final, finalId, next, nextId);
        }
        var city = job.GetValueOrDefault("destination_city") ?? job.GetValueOrDefault("destination.city");
        if (string.IsNullOrEmpty(city)) return null;
        return new JobPlaces(city, Id(job.GetValueOrDefault("destination_city_id") ?? job.GetValueOrDefault("destination.city.id")), null, null);
    }

    static int? Num(string? s) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;
    static string? Id(string? s) => string.IsNullOrEmpty(s) ? null : s;
}

///// <summary>What the display should show now.</summary>
/// <param name="Content">Markup for the live slot, or null when it's text still to be drawn as LEDs (<see cref="Rows"/>).</param>
/// <param name="Rows">Text in one or two rows for the app to draw (as LEDs or in the game's font); null otherwise.</param>
public sealed record DisplayPlan(string? Content, (string Top, string? Bottom)? Rows, string Why);

/// <summary>
/// Picks what the display shows during a trip. An override picture beats everything; otherwise
/// the trip mode: the static display (off), the game's own display, the same in English, the
/// custom text (the game fills in the destination), or two English rows, destination and next
/// stop (one row when the next stop is the destination).
/// </summary>
public static class DisplayDirector
{
    /// <param name="english">City token → English name (the game's en_gb texts).</param>
    /// <param name="noTrip">What shows without a trip (<see cref="BusDisplay.NoTripContent"/>).</param>
    /// <param name="armed">The trip display as the slot holds it before a trip (<see cref="BusDisplay.ArmedContent"/>).</param>
    /// <param name="stockMarkup">The game's own template markup, with %0 for the destination.</param>
    /// <param name="route">This trip's route number, for the custom text drawn as LEDs.</param>
    public static DisplayPlan Plan(BusDisplaySettings s, JobPlaces? job, string? sent, Func<string, string?> english,
        string noTrip, string armed, string stockMarkup, string route = "")
    {
        if (sent is not null) return new DisplayPlan(sent, null, "your picture");
        if (job is null) return new DisplayPlan(armed, null, "no trip");

        switch (s.Trip)
        {
            case TripMode.Off:
                return new DisplayPlan(noTrip, null, "the static display");
            case TripMode.GameDefault:
                return new DisplayPlan(stockMarkup, null, $"\"{job.Final}\"");
            case TripMode.GameEnglish:
            {
                var name = English(job.Final, job.FinalId, english);
                return new DisplayPlan(stockMarkup.Replace("%0", BusDisplay.Clean(name)), null, $"\"{name}\"");
            }
            case TripMode.NextStop:
            {
                var top = English(job.Final, job.FinalId, english);
                string? bottom = null;
                if (job.Next is { } next && English(next, job.NextId, english) is var stop && !SamePlace(job, stop, top))
                    bottom = (s.NextStopLabel.Trim() + " " + stop).Trim();
                return new DisplayPlan(null, (top, bottom), "next stop");
            }
            case TripMode.CustomText when s.CustomLook == TextLook.LedDots:
            {
                var text = BusDisplay.TripText(s, BusDisplay.RouteFor(s, route), job.Final);
                return new DisplayPlan(null, (text, null), $"\"{text}\"");
            }
            default:
                return new DisplayPlan(armed, null, "your text");
        }
    }

    /// <summary>The next stop is the destination: by id when both are known, else by name.</summary>
    static bool SamePlace(JobPlaces job, string next, string final) =>
        job.NextId is not null && job.FinalId is not null
            ? job.NextId == job.FinalId
            : string.Equals(next, final, StringComparison.CurrentCultureIgnoreCase);

    static string English(string name, string? id, Func<string, string?> english) =>
        id is not null && english(id) is { Length: > 0 } e ? e : name;

    /// <summary>
    /// One or two rows in the game's font: large bold destination, smaller next stop, at
    /// <paramref name="size"/> of the usual letter size. Also the fallback when LED text can't be drawn.
    /// </summary>
    public static string TextRows(string top, string? bottom, string gameColor = "FF03B0FA", double size = 1)
    {
        string S(double v) => (v * Math.Clamp(size, 0.3, 1.5)).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        var first = $"<font face=/font/normal_bold.font xscale={S(2.6)} yscale={S(2.9)}><color value={gameColor}>{BusDisplay.Clean(top)}</font>";
        if (bottom is null)
            return $"<offset vshift=-6><align hstyle=center vstyle=center><font face=/font/normal_bold.font xscale={S(3.4)} yscale={S(3.7)}><color value={gameColor}><nowrap>{BusDisplay.Clean(top)}</nowrap></font></align>";
        return $"<offset vshift=-4><align hstyle=center vstyle=center>{first}<br><font face=/font/normal.font xscale={S(1.6)} yscale={S(1.8)}><color value={gameColor}>{BusDisplay.Clean(bottom)}</font></align>";
    }
}
