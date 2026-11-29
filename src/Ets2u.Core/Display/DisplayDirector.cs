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

/// <summary>What the game's display should show now: markup for the live slot, and why (for the log).</summary>
public sealed record DisplayPlan(string Content, string Why);

/// <summary>
/// Picks what the game's display shows: without a trip what the slot holds before one (the armed
/// trip display), and during one the static display (off), the game's own display, or the custom text.
/// </summary>
public static class DisplayDirector
{
    /// <param name="noTrip">The static display (<see cref="BusDisplay.NoTripContent"/>).</param>
    /// <param name="armed">The trip display as the slot holds it before a trip (<see cref="BusDisplay.ArmedContent"/>).</param>
    /// <param name="stockMarkup">The game's own template markup, with %0 for the destination.</param>
    public static DisplayPlan Plan(BusDisplaySettings s, JobPlaces? job, string noTrip, string armed, string stockMarkup)
    {
        if (job is null) return new DisplayPlan(armed, "no trip");
        return s.Trip switch
        {
            TripMode.Off => new DisplayPlan(noTrip, "the static display"),
            TripMode.CustomText => new DisplayPlan(armed, "your text"),
            _ => new DisplayPlan(stockMarkup, $"\"{job.Final}\""),
        };
    }
}
