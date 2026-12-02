namespace Ets2u.Core.Telemetry;

/// <summary>When the Openmatics panel beeps.</summary>
public enum OpenmaticsBeep { Off, NewLight, WhileLit }

/// <summary>
/// The Openmatics panel's rules. The defaults are the ones in the OMSI Volvo/Wright buses' openmatics.osc:
/// high revs above 2000 rpm with the throttle past 80% (off below 1700 rpm), speeding above 71 km/h,
/// idling after 10 minutes off the throttle with the engine on, and hard braking past 70% of the brake
/// above 10 km/h (off below 30%).
/// </summary>
public sealed class OpenmaticsSettings
{
    public bool Coaches { get; set; }
    public bool Trucks { get; set; }

    public double RevsRpm { get; set; } = 2000;
    public double RevsThrottle { get; set; } = 0.8;
    public double RevsOffRpm { get; set; } = 1700;

    public double SpeedKmh { get; set; } = 71;
    /// <summary>Not in the original: speeding from the road's limit (as the Speeding alert counts it) instead of a fixed speed.</summary>
    public bool SpeedFromRoad { get; set; }

    public double IdleMinutes { get; set; } = 10;
    /// <summary>Not in the original, which also counts coasting off the throttle: idling only while standing still.</summary>
    public bool IdleOnlyStopped { get; set; }

    public double BrakeOn { get; set; } = 0.7;
    public double BrakeOff { get; set; } = 0.3;
    public double BrakeMinKmh { get; set; } = 10;

    public OpenmaticsBeep Beep { get; set; } = OpenmaticsBeep.NewLight;
    public OverlayCorner Corner { get; set; } = OverlayCorner.BottomRight;
    public double Scale { get; set; } = 1;

    public bool Wanted => Coaches || Trucks;

    /// <summary>The original's rules (the switches and where it shows are kept).</summary>
    public void ResetRules()
    {
        var d = new OpenmaticsSettings();
        (RevsRpm, RevsThrottle, RevsOffRpm, SpeedKmh, SpeedFromRoad, IdleMinutes, IdleOnlyStopped, BrakeOn, BrakeOff, BrakeMinKmh) =
            (d.RevsRpm, d.RevsThrottle, d.RevsOffRpm, d.SpeedKmh, d.SpeedFromRoad, d.IdleMinutes, d.IdleOnlyStopped, d.BrakeOn, d.BrakeOff, d.BrakeMinKmh);
    }

    /// <summary>Throws a FormatException naming the first rule that can't work.</summary>
    public OpenmaticsSettings Validated()
    {
        if (RevsRpm is < 500 or > 5000) throw new FormatException("High revs: enter an rpm between 500 and 5000.");
        if (RevsOffRpm > RevsRpm) throw new FormatException("High revs: the light goes off below an rpm that is at most the one it comes on at.");
        if (RevsThrottle is < 0 or > 1) throw new FormatException("High revs: the throttle is between 0 and 100%.");
        if (!SpeedFromRoad && SpeedKmh is < 5 or > 250) throw new FormatException("Speeding: enter a speed between 5 and 250 km/h.");
        if (IdleMinutes is < 0.1 or > 120) throw new FormatException("Idling: enter between 0.1 and 120 minutes.");
        if (BrakeOn is <= 0 or > 1 || BrakeOff < 0 || BrakeOff > BrakeOn)
            throw new FormatException("Hard braking: the brake is between 0 and 100%, and it goes off at no more than it comes on.");
        if (BrakeMinKmh is < 0 or > 200) throw new FormatException("Hard braking: enter a speed between 0 and 200 km/h.");
        return this;
    }
}

/// <summary>The panel's four lights, left to right as on the unit.</summary>
public readonly record struct OpenmaticsLights(bool Revs, bool Speeding, bool Idling, bool Braking)
{
    public bool Any => Revs || Speeding || Idling || Braking;

    /// <summary>A light that is on now and wasn't before.</summary>
    public bool NewSince(OpenmaticsLights before) =>
        (Revs && !before.Revs) || (Speeding && !before.Speeding) || (Idling && !before.Idling) || (Braking && !before.Braking);
}

/// <summary>
/// Works the four lights out frame by frame, the way openmatics.osc does: revs and braking switch on past
/// one point and off below a lower one; speeding is on while over; idling counts real seconds off the
/// throttle with the engine running and resets as soon as the throttle moves.
/// </summary>
public sealed class OpenmaticsPanel
{
    const double KmhPerMs = 3.6;
    const double OffThrottle = 0.01;

    double _idleSeconds;
    DateTime? _last;

    public OpenmaticsLights Lights { get; private set; }

    /// <summary>Seconds counted towards the idling light.</summary>
    public double IdleSeconds => _idleSeconds;

    public OpenmaticsLights Update(OpenmaticsSettings s, DateTime now, float speedMs, float speedLimitMs, float rpm, float throttle, float brake, bool engineOn)
    {
        var dt = _last is { } last ? Math.Clamp((now - last).TotalSeconds, 0, 0.5) : 0;
        _last = now;
        var kmh = Math.Abs(speedMs) * KmhPerMs;
        var l = Lights;

        var revs = l.Revs;
        if (rpm > s.RevsRpm && throttle > s.RevsThrottle) revs = true;
        if (rpm < s.RevsOffRpm || !engineOn) revs = false;

        bool speeding;
        if (s.SpeedFromRoad)
            speeding = DrivingEventDetector.SpeedingThreshold(speedLimitMs * KmhPerMs) is { } over && kmh > over;
        else
            speeding = kmh > s.SpeedKmh;

        if (engineOn && throttle < OffThrottle && (!s.IdleOnlyStopped || kmh < 1)) _idleSeconds += dt;
        else _idleSeconds = 0;
        var idling = _idleSeconds >= s.IdleMinutes * 60;

        var braking = l.Braking;
        if (brake > s.BrakeOn && kmh > s.BrakeMinKmh) braking = true;
        if (brake < s.BrakeOff) braking = false;

        return Lights = new OpenmaticsLights(revs, speeding, idling, braking);
    }

    /// <summary>The game paused or closed: everything goes dark and the idling count starts again.</summary>
    public void Reset()
    {
        _idleSeconds = 0;
        _last = null;
        Lights = default;
    }
}
