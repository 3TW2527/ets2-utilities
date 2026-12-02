using System.Runtime.InteropServices;
using System.Text;
using Ets2u.Core.Extract;
using Ets2u.Core.Features;
using Ets2u.Core.Mods;
using Ets2u.Core.Paths;
using Ets2u.Core.Sii;
using Ets2u.Core.Telemetry;

namespace Ets2u.Core.Tests;

public class TrafficLightTests
{
    [Fact]
    public void GreenWithoutAlertsAndTheWorstLevelOtherwise()
    {
        Assert.Null(AlertLight.For([]));
        Assert.Equal(AlertLevel.Yellow, AlertLight.For([AlertLevel.Yellow, AlertLevel.Yellow]));
        Assert.Equal(AlertLevel.Red, AlertLight.For([AlertLevel.Yellow, AlertLevel.Red]));
    }
}

public class JobTrackerTests
{
    static readonly DateTime T0 = new(2026, 11, 21, 10, 0, 0, DateTimeKind.Utc);

    /// <summary>A frame as the plugin writes it: the job and the gameplay events.</summary>
    sealed class Plugin
    {
        public uint JobSeq, JobKind, Count;
        public string Job = "";
        readonly string[] _events = new string[4];

        public void SetJob(uint kind, string info)
        {
            JobSeq += 2;
            JobKind = kind;
            Job = info;
        }

        public void Event(string text) => _events[Count++ % 4] = text;

        public TelemetryFrame Frame()
        {
            var f = new TelemetryFrame
            {
                Magic = TelemetryFrame.ExpectedMagic, Version = TelemetryFrame.ExpectedVersion,
                JobSeq = JobSeq, JobKind = JobKind, GameplayCount = Count,
            };
            Span<byte> job = f.JobInfoRaw;
            Encoding.UTF8.GetBytes(Job).CopyTo(job);
            Span<byte> events = f.GameplayRaw;
            for (var i = 0; i < 4; i++)
                if (_events[i] is { } e) Encoding.UTF8.GetBytes(e).CopyTo(events[(i * TelemetryFrame.GameplaySlotSize)..]);
            return f;
        }
    }

    static JobSummary? Drive(JobTracker jobs, Plugin plugin, ref DateTime now, int seconds, float speedMs, bool coach = true,
                             bool paused = false)
    {
        JobSummary? finished = null;
        for (var i = 0; i < seconds * 10; i++)
        {
            now += TimeSpan.FromMilliseconds(100);
            finished ??= jobs.Step(now, plugin.Frame(), paused ? null : speedMs, coach, []);
        }
        return finished;
    }

    [Fact]
    public void ABusJobFromStartToDelivery()
    {
        var jobs = new JobTracker();
        var plugin = new Plugin();
        // Delivered before the app was watching: not this job's.
        plugin.Event("bus_job.delivered\nrevenue=999\n");
        var now = T0;
        Assert.Null(Drive(jobs, plugin, ref now, 1, 0));
        Assert.Null(jobs.Current());

        plugin.SetJob(2, "source_city=Praha\ndestination_city=Brno\n");
        Assert.Null(Drive(jobs, plugin, ref now, 60, 20));
        var current = jobs.Current()!;
        Assert.Equal(JobOutcome.InProgress, current.Outcome);
        Assert.Equal("Praha → Brno", current.Route);
        Assert.Null(current.Result);

        // The results screen pauses the game; the event and the job's end still come through.
        plugin.Event("bus_job.delivered\nrevenue=1234\nearned.xp=300\n");
        Assert.Null(Drive(jobs, plugin, ref now, 2, 0, paused: true));
        plugin.SetJob(0, "");
        var done = Drive(jobs, plugin, ref now, 1, 0, paused: true)!;
        Assert.Equal(JobOutcome.Delivered, done.Outcome);
        Assert.Equal(JobKind.Bus, done.Kind);
        Assert.Equal("1234", done.Result!["revenue"]);
        Assert.Equal("bus_job.delivered", done.ResultEvent);
        Assert.InRange(done.Trip.DrivingTime.TotalSeconds, 59, 61);
        Assert.InRange(done.Trip.DistanceKm, 1.18, 1.22); // 20 m/s for a minute
        Assert.Contains("Delivered, revenue 1234, 300 XP", done.ToText());
        Assert.Null(jobs.Current());
    }

    // What ETS2 1.62 sent for a real quick bus job, Copenhagen to Trelleborg.
    const string RealBusJob =
        "bus.stages.count=1\nbus.stages.current=0\nincome=3081\nplanned_distance.km=94\nbus_job.market=quick_job\n" +
        "source_stop.type[0]=city\nsource_stop.id[0]=kobenhavn\nsource_stop.name[0]=Copenhagen\n" +
        "destination_stop.type[0]=city\ndestination_stop.id[0]=trelleborg\ndestination_stop.name[0]=Trelleborg\n" +
        "source_stop.departure_time.planned[0]=57375\nsource_stop.entering_passengers.planned[0]=44\n";
    const string RealCompleted = "bus_job.completed\nrevenue=3081\nearned.xp=228\npassenger.satisfaction=1\ndistance.km=97\ndelivery.time=96\n";

    [Fact]
    public void ARealBusJobIsCompletedWithItsRoute()
    {
        var jobs = new JobTracker();
        var plugin = new Plugin();
        var now = T0;
        Drive(jobs, plugin, ref now, 1, 0);
        plugin.SetJob(2, RealBusJob);
        Drive(jobs, plugin, ref now, 30, 20);
        Assert.Equal("Copenhagen → Trelleborg", jobs.Current()!.Route);
        // The arrival times fill in as the job goes: still the same job.
        plugin.SetJob(2, RealBusJob + "destination_stop.arrival_time.actual[0]=57471\n");
        Drive(jobs, plugin, ref now, 1, 0, paused: true);
        plugin.Event(RealCompleted);
        Drive(jobs, plugin, ref now, 1, 0, paused: true);
        plugin.SetJob(0, "");
        var done = Drive(jobs, plugin, ref now, 1, 0, paused: true)!;
        Assert.Equal(JobOutcome.Delivered, done.Outcome);
        Assert.Equal("Delivered, revenue 3081, 228 XP, passengers 100% satisfied", JobText.Describe(done.Outcome, done.Result));
        Assert.InRange(done.Trip.DrivingTime.TotalSeconds, 29, 31);
    }

    [Theory]
    [InlineData("job.delivered", JobOutcome.Delivered)]
    [InlineData("bus_job.completed", JobOutcome.Delivered)]
    [InlineData("job.cancelled", JobOutcome.Cancelled)]
    [InlineData("bus_job.cancelled", JobOutcome.Cancelled)]
    [InlineData("bus_job.failed", JobOutcome.Failed)]
    [InlineData("player.fined", null)]
    [InlineData("player.tollgate.paid", null)]
    public void TellsHowAJobEnded(string id, JobOutcome? outcome) => Assert.Equal(outcome, JobText.OutcomeOf(id));

    [Fact]
    public void ARouteOfSeveralStagesRunsFromTheFirstToTheLast() =>
        Assert.Equal("A → C", JobText.Route(new Dictionary<string, string>
        {
            ["source_stop.name[1]"] = "B", ["source_stop.name[0]"] = "A",
            ["destination_stop.name[0]"] = "B", ["destination_stop.name[1]"] = "C",
            ["source_stop.type[0]"] = "city",
        }));

    [Fact]
    public void AHalfWrittenJobWaitsForTheNextStep()
    {
        var jobs = new JobTracker();
        var plugin = new Plugin();
        var now = T0;
        plugin.SetJob(2, "source_city=A\n");
        plugin.JobSeq++; // odd: being written
        Drive(jobs, plugin, ref now, 1, 10);
        Assert.Null(jobs.Current());
        plugin.JobSeq++;
        Drive(jobs, plugin, ref now, 1, 10);
        Assert.NotNull(jobs.Current());
    }

    [Fact]
    public void ATruckJobInATruckIsKeptAsATruckJob()
    {
        var jobs = new JobTracker();
        var plugin = new Plugin();
        var now = T0;
        plugin.SetJob(1, "cargo=wood\nsource_city=A\ndestination_city=B\n");
        Drive(jobs, plugin, ref now, 10, 20, coach: false);
        plugin.SetJob(1, "cargo=wood\nsource_city=A\ndestination_city=B\nis_cargo_loaded=true\n");
        Drive(jobs, plugin, ref now, 10, 20, coach: false);
        Assert.Equal("true", jobs.Current()!.Job["is_cargo_loaded"]); // the same job, updated
        plugin.SetJob(0, "");
        var done = Drive(jobs, plugin, ref now, 1, 0, coach: false)!;
        Assert.False(done.IsCoach);
        Assert.Equal("Truck job", done.Noun);
        Assert.StartsWith("Truck job, ", done.ToText());
    }

    [Fact]
    public void AJobInACoachThroughTheTruckJobConfigIsKept()
    {
        var jobs = new JobTracker();
        var plugin = new Plugin();
        var now = T0;
        plugin.SetJob(1, "source_city=A\n");
        Drive(jobs, plugin, ref now, 10, 15);
        plugin.Event("job.cancelled\ncancel.penalty=500\n");
        plugin.SetJob(1, "source_city=C\n"); // the next job right away
        var done = Drive(jobs, plugin, ref now, 1, 15)!;
        Assert.Equal(JobOutcome.Cancelled, done.Outcome);
        Assert.Equal("A", done.Route);
        Assert.Equal("C", jobs.Current()!.Route);
    }

    [Fact]
    public void AJobNeverDrivenIsDropped()
    {
        var jobs = new JobTracker();
        var plugin = new Plugin();
        var now = T0;
        plugin.SetJob(2, "source_city=A\n");
        Drive(jobs, plugin, ref now, 5, 0);
        plugin.SetJob(0, "");
        Assert.Null(Drive(jobs, plugin, ref now, 1, 0));
    }

    [Fact]
    public void AJobCountsInGameTime()
    {
        var jobs = new JobTracker();
        var plugin = new Plugin();
        var now = T0;
        Drive(jobs, plugin, ref now, 1, 0);
        plugin.SetJob(2, RealBusJob);
        for (var i = 0; i < 600; i++) // a minute at 20 m/s on a road at scale 16
        {
            now += TimeSpan.FromMilliseconds(100);
            jobs.Step(now, plugin.Frame(), 20, true, [], 16);
        }
        var trip = jobs.Current()!.Trip;
        Assert.InRange(trip.DrivingTime.TotalMinutes, 15.9, 16.1);
        Assert.InRange(trip.DistanceKm, 19.1, 19.3);
        Assert.InRange(trip.RealDistanceKm!.Value, 1.19, 1.21);
    }

    /// <summary>The job saved by 0.12.0 on 21 Nov, as it was in coach_jobs.json: real time and distance only.</summary>
    [Fact]
    public void AJobSavedInRealTimeIsPutInGameTime()
    {
        var events = Enumerable.Range(0, 10).Select(i => new TripEvent(DrivingEventKind.Cornering, AlertLevel.Yellow, T0, T0, "Cornering", "", "0.40 g", 0.4, 50, 50, true))
            .Concat(Enumerable.Range(0, 6).Select(i => new TripEvent(DrivingEventKind.Speeding, AlertLevel.Red, T0, T0, "Speeding", "", "70 km/h", 70, 70, 70, true)))
            .ToList();
        var real = new TripSummary(T0, T0.AddMinutes(7.5), TimeSpan.Parse("00:06:27.2779740"), 5.987700324162971, 80, true, false, events);
        // What 0.12.0 showed: (10 + 2 x 6) / 6.45 real minutes, per 10 hours.
        Assert.Equal(2045, 22 / real.DrivingTime.TotalHours * 10, 0);
        var saved = new JobSummary(T0, T0.AddMinutes(7.5), JobKind.Bus, JobOutcome.Ended,
            JobText.Parse(RealBusJob.Replace("bus.stages.count=1", "planned_distance.km=94")), null, null, real);
        var fixedUp = JobLog.InGameTime(saved);
        Assert.Equal(94, fixedUp.Trip.DistanceKm);
        Assert.Equal(5.99, fixedUp.Trip.RealDistanceKm!.Value, 2);
        Assert.InRange(fixedUp.Trip.DrivingTime.TotalMinutes, 101, 102); // 6.45 min x 15.7
        Assert.InRange(fixedUp.Trip.Score, 129, 131);
        // Once is enough: it now has real figures beside the game's.
        Assert.Same(fixedUp, JobLog.InGameTime(fixedUp));
    }

    [Fact]
    public void SavedJobsReadBack()
    {
        var path = Path.Combine(Path.GetTempPath(), $"ets2u_jobs_{Guid.NewGuid():N}.json");
        try
        {
            var events = new List<TripEvent>
            {
                new(DrivingEventKind.Braking, AlertLevel.Red, T0, T0.AddSeconds(2), "Braking", "Braking to a stop", "0.81 g", 0.81, 40, 0, true),
            };
            var trip = new TripSummary(T0, T0.AddHours(1), TimeSpan.FromMinutes(50), 42.5, 88, true, false, events);
            var job = new JobSummary(T0, T0.AddHours(1), JobKind.Bus, JobOutcome.Delivered,
                new Dictionary<string, string> { ["source_city"] = "Praha" }, new Dictionary<string, string> { ["revenue"] = "10" },
                "bus_job.delivered", trip);
            JobLog.Save([job], path);
            var back = Assert.Single(JobLog.Load(path));
            Assert.Equal(JobOutcome.Delivered, back.Outcome);
            Assert.Equal("Praha", back.Route);
            Assert.Equal(TimeSpan.FromMinutes(50), back.Trip.DrivingTime);
            Assert.Equal(AlertLevel.Red, Assert.Single(back.Trip.Events).Level);
            Assert.Equal(job.Trip.Score, back.Trip.Score);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TheFrameMatchesThePluginsLayout() =>
        // 12 four-byte fields, truck_id[64], job_seq, job_kind, job_info[8192], gameplay_count, gameplay[4][2048], local_scale, game_time, time_offset, nav_distance_m, nav_time_s,
        // engine_rpm, throttle, brake, engine_on
        Assert.Equal(48 + 64 + 8 + 8192 + 4 + 8192 + 4 + 4 + 4 + 4 + 4 + 16, Marshal.SizeOf<TelemetryFrame>());
}

public class GMeterTests
{
    [Fact]
    public void TheHudModNoLongerShipsTheMeterFiles()
    {
        var game = new InMemoryGameFiles(new Dictionary<string, byte[]>
        {
            ["ui/adviser.sii"] = Encoding.UTF8.GetBytes("SiiNunit\n{\n}\n"),
            ["ui/adviser_center.sii"] = Encoding.UTF8.GetBytes("SiiNunit\n{\n}\n"),
            ["ui/template/text.mod_bus.sii"] = Encoding.UTF8.GetBytes("SiiNunit\n{\n}\n"),
        });
        static IReadOnlyList<string> Entries(byte[] zip)
        {
            using var archive = new System.IO.Compression.ZipArchive(new MemoryStream(zip));
            return archive.Entries.Select(e => e.FullName).ToList();
        }
        var mods = GeneratedMods.Build(game, new AppSettings { ModTag = "abcdef" }, m => m == HudMod.Mod);
        Assert.Equal(["description.txt", "manifest.sii", "mod_icon.jpg", "ui/adviser.sii"], Entries(mods["ets2u_ui_abcdef.scs"]).Order());
        // Nobody asked for a HUD mod: none is made.
        Assert.Empty(GeneratedMods.Build(game, new AppSettings { ModTag = "abcdef" }, _ => false));
    }

    [Theory]
    [InlineData("{ \"HideGMeter\": true, \"ModTag\": \"abcdef\" }", true)]
    [InlineData("{ \"CoachHideGMeter\": true, \"ModTag\": \"abcdef\" }", true)]
    [InlineData("{ \"HideGMeter\": false, \"ModTag\": \"abcdef\" }", false)]
    public void AnOldSwitchIsDroppedAndSaidOnce(string json, bool said)
    {
        var path = Path.Combine(Path.GetTempPath(), $"ets2u_settings_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, json);
            var s = AppSettings.Load(path);
            Assert.Equal(said, s.GMeterDropped);
            s.Save(path);
            Assert.DoesNotContain("GMeter", File.ReadAllText(path));
            Assert.False(AppSettings.Load(path).GMeterDropped);
        }
        finally
        {
            File.Delete(path);
        }
    }
}

public class DriveStatusTests
{
    static readonly DateTime T0 = new(2026, 11, 22, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void AnEventFlashesItsLampAndOtherwiseTheRecentDrivingShowsSteady()
    {
        Assert.Equal(new LightState(AlertLevel.Yellow, true), AlertLight.Show([AlertLevel.Yellow], null));
        Assert.Equal(new LightState(AlertLevel.Red, true), AlertLight.Show([AlertLevel.Yellow, AlertLevel.Red], AlertLevel.Yellow));
        // An event flashes yellow even over a red stretch.
        Assert.Equal(new LightState(AlertLevel.Yellow, true), AlertLight.Show([AlertLevel.Yellow], AlertLevel.Red));
        Assert.Equal(new LightState(null, false), AlertLight.Show([], null));
        Assert.Equal(new LightState(AlertLevel.Red, false), AlertLight.Show([], AlertLevel.Red));
    }

    /// <summary>Drives in 100 ms frames at the given time scale (x20: 3 real seconds a game minute).</summary>
    static void Drive(DriveStatus status, ref DateTime now, TimeSpan gameTime, double scale = 20, float speedMs = 20)
    {
        var real = gameTime / scale;
        for (var t = TimeSpan.Zero; t < real; t += TimeSpan.FromMilliseconds(100))
        {
            now += TimeSpan.FromMilliseconds(100);
            status.Step(now, speedMs, scale, []);
        }
    }

    static DrivingEvent Event(DriveStatus status, DateTime now, AlertLevel level, bool ended = true)
    {
        var e = new DrivingEvent { Kind = DrivingEventKind.Braking, Started = now };
        typeof(DrivingEvent).GetProperty(nameof(DrivingEvent.Level))!.SetValue(e, level);
        status.Step(now, 20, 20, [e]);
        if (ended) typeof(DrivingEvent).GetProperty(nameof(DrivingEvent.Ended))!.SetValue(e, now);
        return e;
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(120)]
    public void OneEventWeighsTheSameInEveryWindow(int window)
    {
        foreach (var strictness in Enum.GetValues<LightStrictness>())
        {
            var yellow = new DriveStatus { WindowMinutes = window, Strictness = strictness };
            Event(yellow, T0, AlertLevel.Yellow);
            Assert.Null(yellow.Level); // one yellow never lights the light on its own

            var red = new DriveStatus { WindowMinutes = window, Strictness = strictness };
            Event(red, T0, AlertLevel.Red);
            Assert.Equal(strictness == LightStrictness.Realistic ? AlertLevel.Yellow : null, red.Level);
        }
    }

    [Theory]
    [InlineData(LightStrictness.Realistic, 2, 4)]
    [InlineData(LightStrictness.Normal, 4, 8)]
    [InlineData(LightStrictness.Relaxed, 8, 16)]
    public void EachStrictnessDoublesTheEventsItTakes(LightStrictness strictness, int yellowFrom, int redFrom)
    {
        foreach (var window in new[] { 30, 60, 120 })
        {
            var status = new DriveStatus { WindowMinutes = window, Strictness = strictness };
            Assert.Equal(yellowFrom, status.YellowFrom);
            Assert.Equal(redFrom, status.RedFrom);
            var now = T0;
            for (var points = 1; points <= redFrom; points++)
            {
                now += TimeSpan.FromSeconds(1);
                Event(status, now, AlertLevel.Yellow);
                Assert.Equal(points >= redFrom ? AlertLevel.Red : points >= yellowFrom ? AlertLevel.Yellow : null, status.Level);
            }
        }
    }

    [Fact]
    public void NormalIsTheDefault() => Assert.Equal(LightStrictness.Normal, new DriveStatus().Strictness);

    [Fact]
    public void ARunOfEventsTurnsItRedAndItEasesBackAsTheyAreDrivenPast()
    {
        var status = new DriveStatus { WindowMinutes = 60, Strictness = LightStrictness.Realistic };
        var now = T0;
        Drive(status, ref now, TimeSpan.FromMinutes(10));
        Event(status, now, AlertLevel.Red);
        Assert.Equal(AlertLevel.Yellow, status.Level); // 2 points: 20
        Drive(status, ref now, TimeSpan.FromMinutes(20));
        Event(status, now, AlertLevel.Red);
        Assert.Equal(AlertLevel.Red, status.Level); // 4 points: 40

        // 40 game minutes on, the first red (at 10) is 60 minutes back: dropped, yellow again.
        Drive(status, ref now, TimeSpan.FromMinutes(42));
        Assert.Equal(2, status.Points);
        Assert.Equal(AlertLevel.Yellow, status.Level);
        Assert.InRange(status.Driven.TotalMinutes, 59, 61);
        // And then the second: green.
        Drive(status, ref now, TimeSpan.FromMinutes(20));
        Assert.Equal(0, status.Points);
        Assert.Null(status.Level);
    }

    [Fact]
    public void AYellowThatTurnsRedCountsTwoInAll()
    {
        var detector = new DrivingEventDetector { Speeding = false };
        var status = new DriveStatus { WindowMinutes = 60 };
        var now = T0;
        // Coach defaults: yellow from 0.35 g, red from 0.7 g.
        foreach (var g in new[] { 0f, 0.4f, 0.5f, 0.8f, 0.8f, 0f })
        {
            now += TimeSpan.FromMilliseconds(100);
            status.Step(now, 20, 20, detector.Update(now, -g, 0, 20, 0));
        }
        Assert.Equal(2, status.Points);
    }

    [Fact]
    public void StandingStillOrPausedDoesntAgeTheWindow()
    {
        var status = new DriveStatus { WindowMinutes = 30, Strictness = LightStrictness.Realistic };
        var now = T0;
        Drive(status, ref now, TimeSpan.FromMinutes(5));
        Event(status, now, AlertLevel.Red);
        Event(status, now, AlertLevel.Red);
        Drive(status, ref now, TimeSpan.FromMinutes(60), speedMs: 0); // a break at a stop
        for (var i = 0; i < 100; i++)
        {
            now += TimeSpan.FromSeconds(1);
            status.Step(now, null, 20, []); // paused
        }
        Assert.Equal(4, status.Points);
        Assert.Equal(AlertLevel.Red, status.Level);
    }

    /// <summary>The game's clock: Wednesday 14:00.</summary>
    const uint Wed1400 = 2 * 1440 + 14 * 60;

    [Fact]
    public void EventsAreDatedByTheGameClockAndShownWithBothTimes()
    {
        Assert.Equal("Wed 14:00", GameClock.Format(Wed1400));
        Assert.Equal("Sun 23:59", GameClock.Format(6 * 1440 + 23 * 60 + 59));
        Assert.Equal("Mon 00:05", GameClock.Format(7 * 1440 + 5));

        var detector = new DrivingEventDetector { Speeding = false };
        var e = Assert.Single(detector.Update(T0, -0.5f, 0, 20, 0, Wed1400 + 32, 19));
        Assert.Equal(Wed1400 + 32, e.GameStarted);
        Assert.Equal(19, e.Scale);

        var ev = new TripEvent(DrivingEventKind.Braking, AlertLevel.Yellow, T0, T0 + TimeSpan.FromSeconds(4), "Braking", "",
            "0.50 g", 0.5, 60, 50, false, Wed1400 + 32, 19);
        var real = T0.ToLocalTime().ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal($"Wed 14:32 in game · {real} real", ev.TimeText());
        Assert.Equal("1 min 16 s in game · 4.0 s real", ev.DurationText(T0));
        Assert.Equal("1 min 16 s in game · 4.0 s real so far", (ev with { Ended = null }).DurationText(T0 + TimeSpan.FromSeconds(4)));
        // Saved before the game's clock was known: the real time only.
        Assert.Equal(real, (ev with { GameStarted = null }).TimeText());
        Assert.Equal("4.0 s", (ev with { Scale = null }).DurationText(T0));
    }

    [Fact]
    public void TheTripShowsTheGamesDistanceOnly()
    {
        var trip = new TripSummary(T0, T0, TimeSpan.FromHours(1), 97, 80, false, true, [], TimeSpan.FromMinutes(3), 6);
        Assert.Equal("97.0 km", trip.DistanceText);
        Assert.Equal("1 h 00 min driving (3 min 00 s real)", trip.DrivingText);
    }
}

public class JobRouteTests
{
    static Dictionary<string, string> Stages(int count, params string[] stops)
    {
        var job = new Dictionary<string, string> { ["bus.stages.count"] = count.ToString() };
        for (var i = 0; i + 1 < stops.Length; i++)
        {
            job[$"source_stop.name[{i}]"] = stops[i];
            job[$"destination_stop.name[{i}]"] = stops[i + 1];
        }
        return job;
    }

    [Fact]
    public void ACompleteCoachJobRunsFromFirstToLastStop() =>
        Assert.Equal("Barcelona → León", JobText.Route(Stages(3, "Barcelona", "Toulouse", "Clermont", "León")));

    [Fact]
    public void AJobCutShortByTheOldPluginSaysSo()
    {
        // Saved by a plugin that passed jobs in 1 KB: the third stage never arrived.
        Assert.Equal("Barcelona → Clermont (+1 stop not recorded)", JobText.Route(Stages(3, "Barcelona", "Toulouse", "Clermont")));
        Assert.Equal("Barcelona → Toulouse (+2 stops not recorded)", JobText.Route(Stages(3, "Barcelona", "Toulouse")));
    }

    [Fact]
    public void ACoachJobsProgressIsItsCurrentStage()
    {
        var job = Stages(3, "Barcelona", "Toulouse", "Clermont", "León");
        job["bus.stages.current"] = "1";
        job["destination_stop.arrival_time.planned[1]"] = "60838";
        var progress = JobText.Progress(job);
        Assert.Equal(new JobProgress(2, 3, "Clermont", 60838), progress with { Start = null, End = null });
        Assert.Equal("Due in 1 h 12 min", progress.DueText(60838 - 72));
        Assert.Equal("Late by 5 min", progress.DueText(60838 + 5));
        Assert.Null(progress.DueText(null));
    }

    [Fact]
    public void ATruckJobIsOneStageDueAtItsDeliveryTime() =>
        Assert.Equal(new JobProgress(1, 1, "Brno", 5000, null, 5000),
            JobText.Progress(new Dictionary<string, string> { ["destination_city"] = "Brno", ["delivery.time"] = "5000" }));

    [Fact]
    public void ACoachJobsScheduleRunsFromTheFirstDepartureToTheLastArrival()
    {
        var job = Stages(3, "Barcelona", "Toulouse", "Clermont", "León");
        job["source_stop.departure_time.planned[0]"] = "60000";
        job["destination_stop.arrival_time.planned[2]"] = "61200";
        var progress = JobText.Progress(job);
        Assert.Equal(60000u, progress.Start);
        Assert.Equal(61200u, progress.End);
    }

    [Fact]
    public void TheEtaIsOnlyGivenForTheLastStop()
    {
        var job = Stages(3, "Barcelona", "Toulouse", "Clermont", "León");
        job["bus.stages.current"] = "1";
        // On the way: the route advisor is routed to León, not Clermont, so there's no honest figure.
        Assert.Null(JobText.Progress(job).Eta(60000, 3600, 50_000));
        job["bus.stages.current"] = "2";
        var last = JobText.Progress(job);
        Assert.True(last.NextIsLast);
        Assert.Equal(60060u, last.Eta(60000, 3600, 50_000));
        Assert.Null(last.Eta(60000, 0, 0)); // no route set
        Assert.Null(last.Eta(null, 3600, 50_000)); // no clock
        // A truck job has one stop: always the last.
        var truck = JobText.Progress(new Dictionary<string, string> { ["destination_city"] = "Brno", ["delivery.time"] = "5000" });
        Assert.Equal(4090u, truck.Eta(4000, 5400, 90_000));
    }
}
