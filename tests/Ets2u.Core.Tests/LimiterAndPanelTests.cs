using System.Runtime.InteropServices;
using System.Text;
using Ets2u.Core.Extract;
using Ets2u.Core.Features;
using Ets2u.Core.Mods;
using Ets2u.Core.Sii;
using Ets2u.Core.Telemetry;

namespace Ets2u.Core.Tests;

public class SpeedLimiterTests
{
    // Same shape as 1.62's def/game_data.sii (shortened).
    const string GameData =
        "SiiNunit\r\n{\r\ngame_data : .game.data {\r\n\r\n\t# Version of the structure\r\n\r\n\tversion: 1\r\n\r\n" +
        "\tmirror_fov[]:\t\t45.0f \t// front2 mirror\r\n\ttiny_garages[]: \tprefab.43002\r\n\tcargo_groups[]: livestock\r\n}\r\n\r\n}\r\n";

    const string Interior =
        "SiiNunit\n{\naccessory_interior_data : std_143d6.volvo.9700_23.interior\n{\n\tname: \"@@interior_standard@@\"\n" +
        "\tspeed_limiter_value: 100\n\n@include \"animations.sui\"\n}\n}\n";

    static SpeedLimiterSettings Settings(double? truck = null, LimiterSpeed? coach = null) => new()
    {
        TruckEnabled = truck is not null,
        Truck = new LimiterSpeed(truck ?? 90, SpeedUnit.Kmh),
        CoachEnabled = coach is not null,
        Coach = coach ?? new LimiterSpeed(100, SpeedUnit.Kmh),
    };

    static SiiDocument Built(SpeedLimiterSettings s) => SiiDocument.Parse(SpeedLimiter.BuildGameData(Encoding.UTF8.GetBytes(GameData), s));

    [Fact]
    public void TruckLimitIsAddedAndTheRestOfTheFileKept()
    {
        var bytes = SpeedLimiter.BuildGameData(Encoding.UTF8.GetBytes(GameData), Settings(truck: 120));
        var text = Encoding.UTF8.GetString(bytes);
        var doc = SiiDocument.Parse(bytes);
        Assert.Equal("120", doc.GetValue("game_data", SpeedLimiter.TruckKey));
        // Everything the game has stays, unlike the Workshop mod that dropped 1.62's garages and a mirror.
        Assert.Contains("prefab.43002", text);
        Assert.Contains("front2 mirror", text);
        Assert.Equal(GameData.Length, text.Replace("\ttruck_speed_limit: 120\t// ETS2 Utilities\r\n", "").Length);
    }

    [Fact]
    public void MphIsTurnedIntoKmhForTheGame()
    {
        var s = Settings(truck: 0);
        s.Truck = new LimiterSpeed(56, SpeedUnit.Mph);
        Assert.Equal("90.1", Built(s).GetValue("game_data", SpeedLimiter.TruckKey));
    }

    [Fact]
    public void AKeyTheGameAlreadyHasIsChangedNotAddedTwice()
    {
        var withKey = GameData.Replace("\tversion: 1", "\tversion: 1\r\n\ttruck_speed_limit: 90");
        var doc = SiiDocument.Parse(SpeedLimiter.BuildGameData(Encoding.UTF8.GetBytes(withKey), Settings(truck: 100)));
        var unit = doc.FindUnit("game_data")!;
        Assert.Equal(["100"], doc.GetValues(unit, SpeedLimiter.TruckKey));
    }

    [Fact]
    public void OffShipsOnlyTheManifest()
    {
        var game = new InMemoryGameFiles(new Dictionary<string, byte[]> { [SpeedLimiter.GameDataPath] = Encoding.UTF8.GetBytes(GameData) });
        Assert.Empty(SpeedLimiter.Files(game, new SpeedLimiterSettings()));
    }

    [Fact]
    public void CoachLimitInMphIsWrittenAsWholeKmh()
    {
        // The game reads speed_limiter_value as a whole number; "112.7" broke the Volvo 9700 interior and crashed the game.
        var bytes = SpeedLimiter.BuildInterior(Encoding.UTF8.GetBytes(Interior), new LimiterSpeed(70, SpeedUnit.Mph).Kmh)!;
        Assert.Equal("113", SiiDocument.Parse(bytes).GetValue("accessory_interior_data", SpeedLimiter.InteriorKey));
    }

    [Fact]
    public void CoachesChangeOnlyTheirInteriors()
    {
        var game = new InMemoryGameFiles(new Dictionary<string, byte[]>
        {
            [SpeedLimiter.GameDataPath] = Encoding.UTF8.GetBytes(GameData),
            [SpeedLimiter.CoachInteriors[4]] = Encoding.UTF8.GetBytes(Interior),
        });
        var files = SpeedLimiter.Files(game, Settings(coach: new LimiterSpeed(110, SpeedUnit.Kmh)));
        Assert.Single(files); // the one interior this game has; game_data's bus_speed_limit does nothing
        var interior = SiiDocument.Parse(files[SpeedLimiter.CoachInteriors[4]]);
        Assert.Equal("110", interior.GetValue("accessory_interior_data", SpeedLimiter.InteriorKey));
        Assert.Contains("@include \"animations.sui\"", Encoding.UTF8.GetString(files[SpeedLimiter.CoachInteriors[4]]));
        // Trucks only: the coach interiors stay the game's.
        Assert.Single(SpeedLimiter.Files(game, Settings(truck: 100)));
    }

    [Fact]
    public void TheModIsBuiltOnlyOnceSwitchedOn()
    {
        var game = new InMemoryGameFiles(new Dictionary<string, byte[]> { [SpeedLimiter.GameDataPath] = Encoding.UTF8.GetBytes(GameData) });
        var s = new AppSettings { ModTag = "t1" };
        Assert.DoesNotContain(GeneratedMods.Build(game, s, _ => false).Keys, k => k.StartsWith("ets2u_limiter"));
        s.SpeedLimiter = Settings(truck: 110);
        var mod = GeneratedMods.Build(game, s, _ => false)["ets2u_limiter_t1.scs"];
        var built = SiiDocument.Parse(ScsModBuilder.Read(mod, SpeedLimiter.GameDataPath)!);
        Assert.Equal("110", built.GetValue("game_data", SpeedLimiter.TruckKey));
    }

    [Theory]
    [InlineData(20, SpeedUnit.Kmh, false)]
    [InlineData(30, SpeedUnit.Kmh, true)]
    [InlineData(155, SpeedUnit.Mph, true)]
    [InlineData(160, SpeedUnit.Mph, false)]
    public void LimitsOutsideThirtyToTwoHundredFiftyAreRefused(double value, SpeedUnit unit, bool ok)
    {
        var speed = new LimiterSpeed(value, unit);
        if (ok) Assert.Same(speed, speed.Validated("Trucks"));
        else Assert.Throws<FormatException>(() => speed.Validated("Trucks"));
    }
}

public class OpenmaticsTests
{
    static readonly DateTime T0 = new(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
    const float Kmh = 1 / 3.6f;

    sealed class Drive(OpenmaticsSettings? s = null)
    {
        public readonly OpenmaticsSettings S = s ?? new OpenmaticsSettings();
        public readonly OpenmaticsPanel Panel = new();
        public DateTime Now = T0;

        public OpenmaticsLights Step(float kmh = 50, float rpm = 1200, float throttle = 0.3f, float brake = 0, bool engine = true,
            float limitKmh = 0, double seconds = 0.1)
        {
            Now += TimeSpan.FromSeconds(seconds);
            return Panel.Update(S, Now, kmh * Kmh, limitKmh * Kmh, rpm, throttle, brake, engine);
        }

        /// <summary>Holds the same input for a while, in 0.1 s frames.</summary>
        public OpenmaticsLights Hold(double seconds, float kmh = 50, float rpm = 1200, float throttle = 0.3f, float brake = 0)
        {
            var l = default(OpenmaticsLights);
            for (var t = 0.0; t < seconds; t += 0.1) l = Step(kmh, rpm, throttle, brake);
            return l;
        }
    }

    [Fact]
    public void HighRevsNeedsAHeavyFootAndGoesOffOnlyBelowTheLowerRpm()
    {
        var d = new Drive();
        Assert.False(d.Step(rpm: 2100, throttle: 0.5f).Revs); // high revs, light throttle
        Assert.True(d.Step(rpm: 2100, throttle: 0.9f).Revs);
        Assert.True(d.Step(rpm: 1800, throttle: 0.2f).Revs);  // still above 1700
        Assert.False(d.Step(rpm: 1650, throttle: 0.2f).Revs);
    }

    [Fact]
    public void SpeedingIsAFixedSpeedOrTheRoadsLimit()
    {
        var d = new Drive();
        Assert.False(d.Step(kmh: 70).Speeding);
        Assert.True(d.Step(kmh: 72).Speeding);
        d.S.SpeedFromRoad = true;
        Assert.False(d.Step(kmh: 89.5f, limitKmh: 80).Speeding); // 80 + 10% + 2 = 90
        Assert.True(d.Step(kmh: 91, limitKmh: 80).Speeding);
        Assert.False(d.Step(kmh: 120, limitKmh: 0).Speeding); // no limit known
    }

    [Fact]
    public void IdlingCountsMinutesOffTheThrottleAndStartsAgainWhenItMoves()
    {
        var d = new Drive(new OpenmaticsSettings { IdleMinutes = 1 });
        Assert.False(d.Hold(59, kmh: 0, throttle: 0).Idling);
        Assert.True(d.Hold(2, kmh: 0, throttle: 0).Idling);
        Assert.False(d.Step(kmh: 0, throttle: 0.2f).Idling);
        Assert.False(d.Hold(30, kmh: 0, throttle: 0).Idling);
        // The original also counts coasting; "only while standing still" doesn't.
        Assert.True(d.Hold(31, kmh: 40, throttle: 0).Idling);
        d.S.IdleOnlyStopped = true;
        Assert.False(d.Step(kmh: 40, throttle: 0).Idling);
    }

    [Fact]
    public void IdlingNeedsTheEngineRunning()
    {
        var d = new Drive(new OpenmaticsSettings { IdleMinutes = 0.1 });
        for (var i = 0; i < 100; i++) Assert.False(d.Step(kmh: 0, throttle: 0, engine: false).Idling);
    }

    [Fact]
    public void HardBrakingAboveTenKmhStaysOnUntilTheBrakeIsEased()
    {
        var d = new Drive();
        Assert.False(d.Step(kmh: 8, brake: 0.9f).Braking);
        Assert.True(d.Step(kmh: 40, brake: 0.8f).Braking);
        Assert.True(d.Step(kmh: 5, brake: 0.4f).Braking);
        Assert.False(d.Step(kmh: 5, brake: 0.2f).Braking);
    }

    [Fact]
    public void ANewLightIsOneThatWasOff()
    {
        var before = new OpenmaticsLights(Revs: true, Speeding: false, Idling: false, Braking: false);
        Assert.False(before.NewSince(before));
        Assert.True(before with { Braking = true } is var after && after.NewSince(before));
        Assert.False(default(OpenmaticsLights).NewSince(before));
    }

    [Fact]
    public void ResetGoesDark()
    {
        var d = new Drive();
        d.Step(kmh: 100);
        d.Panel.Reset();
        Assert.False(d.Panel.Lights.Any);
    }

    [Fact]
    public void RulesThatCantWorkAreRefused()
    {
        Assert.Throws<FormatException>(() => new OpenmaticsSettings { RevsOffRpm = 2500 }.Validated());
        Assert.Throws<FormatException>(() => new OpenmaticsSettings { BrakeOff = 0.8 }.Validated());
        new OpenmaticsSettings().Validated();
    }

    [Fact]
    public void ThePluginsEngineFieldsAreWhereItWritesThem()
    {
        // plugin/test_host.cpp reads them at these offsets.
        Assert.Equal(16528, (int)Marshal.OffsetOf<TelemetryFrame>(nameof(TelemetryFrame.EngineRpm)));
        Assert.Equal(16540, (int)Marshal.OffsetOf<TelemetryFrame>(nameof(TelemetryFrame.EngineOn)));
        Assert.Equal(16544, Marshal.SizeOf<TelemetryFrame>());
    }
}

public class TrafficLightFlashTests
{
    [Fact]
    public void AnEventFlashesLightsSteadyOrIsLeftOut()
    {
        AlertLevel[] red = [AlertLevel.Red];
        Assert.Equal(new LightState(AlertLevel.Red, true), AlertLight.Show(red, null, LightEvents.Flash));
        Assert.Equal(new LightState(AlertLevel.Red, false), AlertLight.Show(red, null, LightEvents.Steady));
        Assert.Equal(new LightState(AlertLevel.Yellow, false), AlertLight.Show(red, AlertLevel.Yellow, LightEvents.Hide));
        Assert.Equal(new LightState(null, false), AlertLight.Show([], null, LightEvents.Flash));
    }

    [Fact]
    public void AnEventShowsWhileItLastsAndForTheHoldAfter()
    {
        var now = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
        Assert.True(AlertLight.Showing(null, now, TimeSpan.Zero));
        Assert.True(AlertLight.Showing(now.AddSeconds(-3), now, TimeSpan.FromSeconds(4)));
        Assert.False(AlertLight.Showing(now.AddSeconds(-5), now, TimeSpan.FromSeconds(4)));
        Assert.False(AlertLight.Showing(now.AddSeconds(-1), now, TimeSpan.Zero));
    }
}
