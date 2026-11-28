using System.IO.Compression;
using System.Text;
using Ets2u.Core.Display;
using Ets2u.Core.Extract;
using Ets2u.Core.Features;
using Ets2u.Core.Mods;

namespace Ets2u.Core.Tests;

public class DisplayPictureTests
{
    // The game's files, as in dlc_bus.scs (1.62).
    const string Template = """
        SiiNunit
        {

        ui::text_template : txt.dlc_bus.bus_panel
        {
        	name: "Bus generic destination panel"
        	text: "<offset vshift=-12><align hstyle=center vstyle=center><font face=/font/normal_bold.font xscale=5 yscale=5.5 spacing=1><color value=FF03B0FA><nowrap>%0</nowrap></font></align>"
        }

        }
        """;

    const string Window = """
        ui::text : _nameless._.grid {
         text: "<color value=FFFFFFFF><img src=/material/ui/dashboard/share/bus_panel_grid.mat xscale=stretch yscale=stretch left=0 right=120 top=16 bottom=0>"
        }
        """;

    static InMemoryGameFiles Game() => new(new Dictionary<string, byte[]>
    {
        [BusDisplay.GamePath] = Encoding.UTF8.GetBytes(Template),
        [PanelMarkup.PanelWindowPath] = Encoding.UTF8.GetBytes(Window),
    });

    /// <summary>A 128 x 32 one-colour sign with a lit block, as the user's KMB BMPs are.</summary>
    static SignBitmap Kmb() => new(128, 32, (x, y) => x is >= 10 and < 20 && y is >= 5 and < 25 ? 0xFFFFFFFFu : 0xFF000000u);

    [Fact]
    public void LedDotsFollowTheGeneratorsTile()
    {
        var dots = new SignBitmap(2, 1);
        dots[0, 0] = 0xFFFFFFFF;
        var led = LedDots.Render(dots, 3, 3, colour: false, mono: 0xFFC6FF00);
        Assert.Equal((7, 4), (led.Width, led.Height)); // dcgen: W*3+1 x H*3+1
        Assert.Equal(0xFFC6FF00, led[1, 1]); // core
        Assert.Equal(0xFF81A600, led[0, 1]); // halo at 65 %
        Assert.Equal(0xFF4C6200, led[0, 0]); // corner at 38 %
        Assert.Equal(LedDots.Unlit, led[4, 1]); // the unlit LED next to it
        Assert.Equal(0xFF000000, led[6, 0]); // gap
    }

    [Fact]
    public void SignsKeepTheirSizeUpToTheLimitAndShrinkAbove()
    {
        var style = new SignStyle();
        Assert.Equal((128, 32), SignRender.Dots(Kmb(), style));
        Assert.Equal((160, 24), SignRender.Dots(new SignBitmap(160, 24), style));
        Assert.Equal((128, 32), SignRender.Dots(new SignBitmap(256, 64), style)); // halved: fits 160 x 32
        Assert.Equal((96, 16), SignRender.Dots(new SignBitmap(300, 50), new SignStyle { Width = 96, Height = 16 }));
        Assert.Contains("one pixel per LED", SignRender.SizeHint(Kmb(), style));
        Assert.Contains("bigger than 160 × 32", SignRender.SizeHint(new SignBitmap(256, 64), style));
    }

    [Fact]
    public void RenderKeepsTheSignsShapeOnThePanel()
    {
        var led = SignRender.Render(Kmb(), new SignStyle { LedColor = "FFCC00" });
        // 385 x 97 of LEDs, padded with black to the panel's 512 : 85.
        Assert.Equal(97, led.Height);
        Assert.InRange((double)led.Width / led.Height, 5.95, 6.1);
        Assert.Equal(0xFF000000, led[0, 50]); // black margin
        var plain = SignRender.Render(Kmb(), new SignStyle { Look = SignLook.Plain, KeepShape = false });
        Assert.Equal(0, plain.Width % 128); // whole-pixel enlargement
        Assert.Equal(SignRender.ParseColor("#ffcc00"), 0xFFFFCC00);
        Assert.Null(SignRender.ParseColor(""));
    }

    [Fact]
    public void FitAndFillAndStretch()
    {
        var wide = new SignBitmap(200, 20, 0xFFFFFFFF);
        var size = new SignStyle { Width = 100, Height = 20 };
        Assert.Equal(0xFF000000, SignRender.ToDots(wide, size)[50, 0]); // fit: 100 x 10, black above
        size.Fit = SignFit.Fill;
        Assert.Equal(0xFFFFFFFF, SignRender.ToDots(wide, size)[50, 0]);
        size.Fit = SignFit.Stretch;
        Assert.Equal((100, 20), (SignRender.ToDots(wide, size).Width, SignRender.ToDots(wide, size).Height));
    }

    [Fact]
    public void LiveSlotHasTheMarkerAndOneLiteralDestination()
    {
        var slot = PanelMarkup.LiveSlot(BusDisplay.PictureMarkup("main"), BusDisplay.SlotBytes);
        Assert.Equal(BusDisplay.SlotBytes, Encoding.UTF8.GetByteCount(slot));
        Assert.StartsWith(PanelMarkup.Marker, slot);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(slot, "%0"));
        Assert.Contains("/material/ui/ets2u_disp/main.mat", slot);
    }

    static ZipArchive Mod(BusDisplaySettings s) => new(new MemoryStream(BusDisplay.BuildMod(Game(), s)));

    static string Entry(ZipArchive mod, string path) => new StreamReader(mod.GetEntry(path)!.Open()).ReadToEnd();

    static string Here => typeof(DisplayPictureTests).Assembly.Location;

    const string Stock = "<offset vshift=-12><align hstyle=center vstyle=center><font face=/font/normal_bold.font xscale=5 yscale=5.5 spacing=1><color value=FF03B0FA><nowrap>%0</nowrap></font></align>";

    [Fact]
    public void StaticPictureShipsAsTheFallbackWithTheGallery()
    {
        BusDisplay.LoadPicture = _ => Kmb();
        var s = new BusDisplaySettings
        {
            Enabled = true, Static = StaticDisplay.Picture, StaticPicturePath = Here, Trip = TripMode.NextStop,
            Presets = [new DisplayPreset { Name = "a", Path = Here }],
        };
        Assert.True(BusDisplay.UsesLiveSlot(s));
        Assert.True(BusDisplay.TripNeedsApp(s));
        var mod = Mod(s);
        // Without the app the static picture is all there is.
        Assert.Contains(PanelMarkup.Marker + "<color value=FFFFFFFF><img src=/material/ui/ets2u_disp/static.mat", Entry(mod, BusDisplay.GamePath));
        Assert.DoesNotContain("bus_panel_grid", Entry(mod, PanelMarkup.PanelWindowPath));
        Assert.NotNull(mod.GetEntry("material/ui/ets2u_disp/static.dds"));
        Assert.NotNull(mod.GetEntry("material/ui/ets2u_disp/p0.mat"));
        Assert.Contains("mag_filter : nearest", Entry(mod, "material/ui/ets2u_disp/p0.mat"));

        // Plain pixels keep the game's grid.
        // Each part has its own look: the grid stays only when none of them uses LED dots.
        s.StaticStyle.Look = SignLook.Plain;
        Assert.NotNull(Mod(s).GetEntry(PanelMarkup.PanelWindowPath));
        s.NextStopLook = TextLook.GameFont;
        s.OverrideStyle.Look = SignLook.Plain;
        Assert.Null(Mod(s).GetEntry(PanelMarkup.PanelWindowPath));
        Assert.True(BusDisplay.SameStyle(s.OverrideStyle, s.OverrideStyle.Clone()));
        Assert.False(BusDisplay.SameStyle(s.OverrideStyle, new SignStyle()));

        // Nicknames: needed, and one per picture.
        BusDisplay.Check(s);
        s.Presets.Add(new DisplayPreset { Name = "A ", Path = Here });
        Assert.Throws<InvalidOperationException>(() => BusDisplay.Check(s));
        s.Presets[1].Name = " ";
        Assert.Throws<InvalidOperationException>(() => BusDisplay.Check(s));
        // Text alone keeps it too, even with LED dots.
        Assert.Null(Mod(new BusDisplaySettings { Enabled = true, Trip = TripMode.GameEnglish }).GetEntry(PanelMarkup.PanelWindowPath));
    }

    [Fact]
    public void StaticIsTheFallbackAndTheTripGoesOverIt()
    {
        var s = new BusDisplaySettings
        {
            Enabled = true, Static = StaticDisplay.Text, StaticText = "Private {destination}", StaticColor = DisplayColor.Green, StaticSize = 0.8,
            Trip = TripMode.CustomText, Text = "To {destination}",
        };
        // Each text has its own colour and size.
        Assert.Contains("color value=" + BusDisplay.ColorValue(DisplayColor.Green), BusDisplay.NoTripContent(s, Stock));
        Assert.Contains("xscale=4 yscale=4.4", BusDisplay.NoTripContent(s, Stock));
        Assert.Contains("color value=" + BusDisplay.ColorValue(DisplayColor.Amber), BusDisplay.ArmedContent(s, Stock));
        Assert.Contains("xscale=5 yscale=5.5", BusDisplay.ArmedContent(s, Stock));
        // The static text is shipped and shows without a trip: no destination in it.
        var noTrip = BusDisplay.NoTripContent(s, Stock);
        Assert.Contains("<nowrap>Private</nowrap>", noTrip);
        Assert.DoesNotContain("%0", noTrip);
        Assert.Contains("<nowrap>Private</nowrap>", Entry(Mod(s), BusDisplay.GamePath));
        // Before a trip the app arms the trip display, which the game fills in.
        Assert.Contains("<nowrap>To %0</nowrap>", BusDisplay.ArmedContent(s, Stock));
        Assert.True(BusDisplay.TripNeedsApp(s));

        // Off: the static display during trips too, no app needed.
        s.Trip = TripMode.Off;
        Assert.Equal(noTrip, BusDisplay.ArmedContent(s, Stock));
        Assert.False(BusDisplay.TripNeedsApp(s));

        Assert.Throws<InvalidOperationException>(() => BusDisplay.Check(new BusDisplaySettings { Enabled = true, Static = StaticDisplay.Text }));
    }

    [Fact]
    public void WithoutStaticTheTripDisplayStaysOn()
    {
        // The old single text: shows with or without a trip, baked in, no app needed.
        var s = new BusDisplaySettings { Enabled = true, Trip = TripMode.CustomText, Route = "E23", Text = "To {destination}" };
        Assert.False(BusDisplay.TripNeedsApp(s));
        Assert.Contains("<nowrap>E23  To %0</nowrap>", Entry(Mod(s), BusDisplay.GamePath));
        s.RouteSide = RouteSide.Right;
        Assert.Contains("<nowrap>To %0  E23</nowrap>", Entry(Mod(s), BusDisplay.GamePath));

        // Live modes start as the game's own display.
        foreach (var mode in new[] { TripMode.Off, TripMode.GameDefault, TripMode.GameEnglish, TripMode.NextStop })
        {
            var live = new BusDisplaySettings { Enabled = true, Trip = mode };
            Assert.Contains(PanelMarkup.Marker + Stock, Entry(Mod(live), BusDisplay.GamePath));
            Assert.Equal(mode is TripMode.GameEnglish or TripMode.NextStop, BusDisplay.TripNeedsApp(live));
        }
        Assert.Equal(Template, Entry(Mod(new BusDisplaySettings { Trip = TripMode.NextStop }), BusDisplay.GamePath)); // off: the game's file
    }

    [Fact]
    public void RandomRouteIsThreeDigitsAndNeedsTheApp()
    {
        var s = new BusDisplaySettings { Enabled = true, Trip = TripMode.CustomText, RouteKind = RouteKind.Random, Text = "To {destination}", RouteSide = RouteSide.Right };
        Assert.True(BusDisplay.TripNeedsApp(s));
        Assert.Matches(@"<nowrap>To %0  [1-9]\d\d</nowrap>", Entry(Mod(s), BusDisplay.GamePath));
        Assert.Contains("<nowrap>To %0  345</nowrap>", BusDisplay.ArmedContent(s, Stock, "345"));
        Assert.All(Enumerable.Range(0, 200), _ => Assert.InRange(int.Parse(BusDisplay.RandomRoute()), 100, 999));
    }

    [Fact]
    public void BuiltInCopiesOnlyWhenTheRunningGameHasThem()
    {
        var at = new DateTime(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);
        var s = new BusDisplaySettings { Presets = [new() { Name = "a", Path = "C:/p/a.png" }, new() { Name = "b", Path = "C:/p/b.png" }] };
        Assert.Equal(-1, BusDisplay.BuiltIndex(s, "C:/p/b.png", s.OverrideStyle, null)); // never built
        s.Built = BusDisplay.BuiltNow(s, at);

        Assert.Equal(1, BusDisplay.BuiltIndex(s, "C:/p/b.png", s.OverrideStyle, at.AddMinutes(1)));
        Assert.Equal(1, BusDisplay.BuiltIndex(s, "C:/p/b.png", s.OverrideStyle, null));
        Assert.Equal(-1, BusDisplay.BuiltIndex(s, "C:/p/b.png", s.OverrideStyle, at.AddMinutes(-1))); // the game has the older mod
        Assert.Equal(-1, BusDisplay.BuiltIndex(s, "C:/p/b.png", new SignStyle { Look = SignLook.Plain }, null)); // drawn another way
        // The gallery saved ahead of the mod doesn't move what's built in.
        s.Presets.RemoveAt(0);
        Assert.Equal(1, BusDisplay.BuiltIndex(s, "C:/p/b.png", s.OverrideStyle, null));
        Assert.Equal(-1, BusDisplay.BuiltIndex(s, "C:/p/new.png", s.OverrideStyle, null));
    }

    [Fact]
    public void TripTextsComeInTheGamesFontOrAsLedDots()
    {
        var job = new JobPlaces("Venedig", "venezia", null, null);
        var s = new BusDisplaySettings { Enabled = true, Trip = TripMode.CustomText, Route = "E23", Text = "To {destination}" };
        // The game's font: baked in, the game fills in the destination; no app, no grid change.
        Assert.False(BusDisplay.TripNeedsApp(s));
        Assert.Equal("armed", DisplayDirector.Plan(s, job, null, _ => null, "static", "armed", Stock).Content);
        Assert.Null(Mod(s).GetEntry(PanelMarkup.PanelWindowPath));

        // LED dots: the app draws the text with the destination as the game names it, over the whole display.
        s.CustomLook = TextLook.LedDots;
        Assert.True(BusDisplay.TripNeedsApp(s));
        Assert.Equal(("E23  To Venedig", null), DisplayDirector.Plan(s, job, null, _ => null, "static", "armed", Stock).Rows);
        Assert.DoesNotContain("bus_panel_grid", Entry(Mod(s), PanelMarkup.PanelWindowPath));
        s.RouteKind = RouteKind.Random;
        Assert.Equal(("E23  To Venedig".Replace("E23", "481"), null), DisplayDirector.Plan(s, job, null, _ => null, "static", "armed", Stock, "481").Rows);

        // Next stop in the game's font keeps the game's grid; its letters follow the size.
        var rows = new BusDisplaySettings { Enabled = true, Trip = TripMode.NextStop, NextStopLook = TextLook.GameFont };
        Assert.Null(Mod(rows).GetEntry(PanelMarkup.PanelWindowPath));
        Assert.Contains("xscale=1.3 yscale=1.45", DisplayDirector.TextRows("Venice", "Next Stop: Verona", size: 0.5));
        Assert.Contains("xscale=3.4 yscale=3.7", DisplayDirector.TextRows("Venice", null));
        // Text as LEDs is always LED dots, whatever the look was.
        Assert.Equal(SignLook.LedDots, BusDisplay.RowStyle(new SignStyle { Look = SignLook.Plain }).Look);
    }

    [Fact]
    public void GameLogNamesTheModsItLoaded()
    {
        // Lines as ETS2 1.62 writes them (game.log.txt, 2026-11-28): the live folder mod is missing.
        const string log = """
            00:00:04.878 : [zipfs] ets2u_busdisplay_ac092d.scs: Created, 8 entries
            00:00:04.886 : [zipfs] ets2u_displaylab.scs: Created, 84 entries
            00:00:38.077 : [mods] Active local mod ets2u_busdisplay_ac092d (name: ETS2 Utilities: Destination display, version: 1.0, author: ETS2 Utilities)
            00:00:38.078 : [fs] device C:/Users/Desktop/Documents/Euro Truck Simulator 2/mod/ets2u_ui_ac092d.scs mounted to mod pool.
            00:00:38.078 : [mod_package_manager] Mod "ETS2 Utilities: HUD" has been mounted. (package_name: ets2u_ui_ac092d, version: 1.0, source: User mods)
            00:00:38.093 : [fs] device C:/Users/Desktop/Documents/Euro Truck Simulator 2/mod/ets2u_busdisplay_ac092d.scs mounted to mod pool.
            00:00:38.093 : [mod_package_manager] Mod "ETS2 Utilities: Destination display" has been mounted. (package_name: ets2u_busdisplay_ac092d, version: 1.0, source: User mods)
            00:00:33.115 : [fs] device C:/Users/Desktop/Documents/Euro Truck Simulator 2/mod/prestal.zip mounted to mod pool.
            00:00:38.119 : [mod_package_manager] Mod "Real Coaches Companies HD Plus Custom Parts" has been mounted. (package_name: mod_workshop_package.00000000E4CC24A1, version: 1.1, source: Steam Workshop)
            00:00:40.000 : [fs] device C:/Users/Desktop/Documents/Euro Truck Simulator 2/mod/ets2u_folder_test mounted to mod pool.
            01:30.582 : <ERROR> [resource_task] Can not open '/material/ui/ets2u_dlive/s00.mat'
            """;
        var loaded = GameLog.LoadedMods(log);
        Assert.Contains("ets2u_busdisplay_ac092d", loaded);
        Assert.Contains("ets2u_ui_ac092d", loaded);
        Assert.Contains("prestal", loaded);
        Assert.Contains("ets2u_folder_test", loaded); // a folder mod, by its device line
        Assert.Contains("mod_workshop_package.00000000E4CC24A1", loaded);
        Assert.DoesNotContain("ets2u_displaylab", loaded); // in the mod folder, but off
        Assert.DoesNotContain("ets2u_busdisplay_live_ac092d", loaded);

        using var dir = new TempDir();
        Assert.Null(GameLog.IsActive(dir.Path, "x")); // no log
        File.WriteAllText(Path.Combine(dir.Path, GameLog.FileName), "00:00:01.000 : [sys] starting");
        Assert.Null(GameLog.IsActive(dir.Path, "x")); // mods not loaded yet
        File.WriteAllText(Path.Combine(dir.Path, GameLog.FileName), log);
        Assert.False(GameLog.IsActive(dir.Path, "ets2u_busdisplay_live_ac092d"));
        Assert.True(GameLog.IsActive(dir.Path, "ets2u_busdisplay_ac092d"));
        // Packed or a folder: the old packed copy isn't the folder mod.
        Assert.False(GameLog.LoadedFile(dir.Path, "ets2u_busdisplay_ac092d"));
        Assert.True(GameLog.LoadedFile(dir.Path, "ets2u_busdisplay_ac092d.scs"));
        Assert.True(GameLog.LoadedFile(dir.Path, "ets2u_folder_test"));
    }

    [Fact]
    public void TheDisplayModIsOneFolder()
    {
        var mod = BusDisplay.Mod.ForPlayer("ac092d");
        Assert.True(mod.Folder);
        Assert.Equal("ets2u_busdisplay_ac092d", mod.FileName);
        Assert.Equal("ets2u_busdisplay_ac092d", mod.PackageName); // the same package as the old .scs, so it stays enabled
        Assert.Equal("ets2u_coach_ac092d.scs", CoachComfort.Mod.ForPlayer("ac092d").FileName);

        var settings = new AppSettings { ModTag = "ac092d", BusDisplay = { Enabled = true, Static = StaticDisplay.Text, StaticText = "Hi" } };
        var built = GeneratedMods.Build(Game(), settings, _ => false);
        Assert.Contains("ets2u_busdisplay_ac092d/manifest.sii", built.Keys);
        Assert.Contains("ets2u_busdisplay_ac092d/description.txt", built.Keys);
        Assert.Contains("ets2u_busdisplay_ac092d/" + BusDisplay.GamePath, built.Keys);
        Assert.DoesNotContain(built.Keys, k => k.EndsWith(".scs"));

        // On disk: an old gallery picture and the panel window go; the live slots stay.
        using var dir = new TempDir();
        void Put(string path) { var full = Path.Combine(dir.Path, path); Directory.CreateDirectory(Path.GetDirectoryName(full)!); File.WriteAllText(full, "x"); }
        Put("ets2u_busdisplay_ac092d/manifest.sii");
        Put("ets2u_busdisplay_ac092d/material/ui/ets2u_disp/p0.dds");
        Put("ets2u_busdisplay_ac092d/ui/dashboard/bus_panel_generic.sii");
        Put("ets2u_busdisplay_ac092d/material/ui/ets2u_dlive/s00.dds");
        Put("ets2u_busdisplay_ac092d/material/ui/ets2u_dlive/used.json");
        Put("prestal.zip");
        var stale = GeneratedMods.StaleFolderFiles(dir.Path, settings, built)
            .Select(f => Path.GetRelativePath(dir.Path, f).Replace('\\', '/')).Order().ToList();
        Assert.Equal(["ets2u_busdisplay_ac092d/material/ui/ets2u_disp/p0.dds", "ets2u_busdisplay_ac092d/ui/dashboard/bus_panel_generic.sii"], stale);
        Assert.True(BusDisplay.IsLiveFile("material/ui/ets2u_dlive/s63.tobj"));
        Assert.False(BusDisplay.IsLiveFile("material/ui/ets2u_disp/static.dds"));

        // Not built (off and never made): nothing in it is touched.
        Assert.Empty(GeneratedMods.StaleFolderFiles(dir.Path, settings, new Dictionary<string, byte[]>()));
    }

    [Fact]
    public void EnglishAndNextStopAreOffForNow()
    {
        Assert.False(BusDisplay.Offered(TripMode.GameEnglish));
        Assert.False(BusDisplay.Offered(TripMode.NextStop));
        Assert.All(new[] { TripMode.Off, TripMode.GameDefault, TripMode.CustomText }, m => Assert.True(BusDisplay.Offered(m)));

        // Saved with a mode that's off now: the game's own display, and the mod is built that way.
        var s = new AppSettings { BusDisplay = { Enabled = true, Static = StaticDisplay.Text, StaticText = "Logo", Trip = TripMode.NextStop } };
        Assert.True(BusDisplay.Normalize(new BusDisplaySettings { Trip = TripMode.GameEnglish }));
        Assert.False(BusDisplay.Normalize(new BusDisplaySettings { Trip = TripMode.CustomText }));
        var built = GeneratedMods.Build(Game(), s, _ => false);
        Assert.Equal(TripMode.GameDefault, s.BusDisplay.Trip);
        Assert.Null(built.Keys.FirstOrDefault(k => k.EndsWith(PanelMarkup.PanelWindowPath))); // no LED rows, so the game's grid stays
        // The static display is what ships, so it's what shows without a trip and at each trip's end.
        Assert.Contains("<nowrap>Logo</nowrap>", Encoding.UTF8.GetString(built.Single(k => k.Key.EndsWith(BusDisplay.GamePath)).Value));
    }

    [Fact]
    public void NextStopRowsFillTheWholeDisplay()
    {
        var rows = BusDisplay.RowStyle(new SignStyle { KeepShape = true });
        Assert.False(rows.KeepShape);
        Assert.Equal((160, 27), (rows.Width, rows.Height));
        Assert.Equal("FFCC00", rows.LedColor);
        var texture = SignRender.Render(new SignBitmap(rows.Width, rows.Height), rows);
        // LED dots at pitch 3: the texture is the sign itself, no black sides added.
        Assert.Equal((160 * SignRender.Pitch + 1, 27 * SignRender.Pitch + 1), (texture.Width, texture.Height));
        Assert.Equal((128, 32), (BusDisplay.RowStyle(new SignStyle { Width = 128, Height = 32 }).Width, 32));
    }

    [Fact]
    public void JobPlacesForCoachAndTruckJobs()
    {
        var coach = JobPlaces.From(new Dictionary<string, string>
        {
            ["bus.stages.count"] = "2", ["bus.stages.current"] = "0",
            ["destination_stop.name[0]"] = "Verona", ["destination_stop.id[0]"] = "verona",
            ["destination_stop.name[1]"] = "Venedig", ["destination_stop.id[1]"] = "venezia",
        })!;
        Assert.Equal(new JobPlaces("Venedig", "venezia", "Verona", "verona"), coach);
        var last = JobPlaces.From(new Dictionary<string, string>
        {
            ["bus.stages.count"] = "1", ["bus.stages.current"] = "0", ["destination_stop.name[0]"] = "Ancona",
        })!;
        Assert.Null(last.Next); // the next stop is the destination: one row
        Assert.Equal("Wien", JobPlaces.From(new Dictionary<string, string> { ["destination_city"] = "Wien" })!.Final);
        Assert.Null(JobPlaces.From(new Dictionary<string, string>()));
    }

    [Fact]
    public void PlanFollowsTheTripModeUnderTheOverride()
    {
        const string stock = "<nowrap>%0</nowrap>";
        var job = new JobPlaces("Venedig", "venezia", "Verona", "verona");
        string? English(string id) => id switch { "venezia" => "Venice", "verona" => "Verona", _ => null };
        DisplayPlan Plan(TripMode mode, JobPlaces? j, string? sent = null) =>
            DisplayDirector.Plan(new BusDisplaySettings { Enabled = true, Trip = mode }, j, sent, English, "static", "armed", stock);

        // The override beats everything, with or without a trip.
        Assert.Equal("X", Plan(TripMode.NextStop, job, sent: "X").Content);
        Assert.Equal("X", Plan(TripMode.Off, null, sent: "X").Content);
        // Without a trip the slot holds the armed trip display.
        Assert.Equal("armed", Plan(TripMode.GameEnglish, null).Content);

        Assert.Equal("static", Plan(TripMode.Off, job).Content);
        Assert.Equal("<nowrap>%0</nowrap>", Plan(TripMode.GameDefault, job).Content);
        Assert.Equal("<nowrap>Venice</nowrap>", Plan(TripMode.GameEnglish, job).Content);
        Assert.Equal("armed", Plan(TripMode.CustomText, job).Content);

        // Two English rows; one row when the next stop is the destination.
        Assert.Equal(("Venice", "Next Stop: Verona"), Plan(TripMode.NextStop, job).Rows);
        Assert.Equal(("Venice", null), Plan(TripMode.NextStop, job with { Next = null, NextId = null }).Rows);
        Assert.Equal(("Venice", null), Plan(TripMode.NextStop, job with { Next = "Venedig", NextId = "venezia" }).Rows);
        Assert.Equal(("Graz", null), Plan(TripMode.NextStop, new JobPlaces("Graz", null, "Graz", null)).Rows);
        Assert.Contains("<br>", DisplayDirector.TextRows("Berlin", "Next Stop: Stuttgart"));
    }

    [Fact]
    public void PictureSlotsAreUsedOncePerGameSession()
    {
        using var dir = new TempDir();
        var files = new LiveFiles(dir.Path, BusDisplay.Mod.ForPlayer("abc123"));
        Assert.False(files.Exists);
        Directory.CreateDirectory(files.Dir);
        File.WriteAllText(Path.Combine(files.Dir, "manifest.sii"), "");
        files.Create();
        // The slots live in the display mod's own folder.
        Assert.Equal(Path.Combine(dir.Path, "ets2u_busdisplay_abc123"), files.Dir);
        Assert.True(File.Exists(Path.Combine(files.Dir, "material", "ui", LiveFiles.Folder, "s00.mat")));
        Assert.True(files.Exists);
        Assert.Equal(LiveFiles.Slots, files.Left(42));
        var first = files.Put(new SignBitmap(8, 8), 42);
        var second = files.Put(new SignBitmap(8, 8), 42);
        Assert.Contains("/s00.mat", first);
        Assert.Contains("/s01.mat", second);
        Assert.Equal(LiveFiles.Slots - 2, files.Left(42));
        Assert.Equal(LiveFiles.Slots, files.Left(43)); // a new game session starts over
        Assert.Contains("/s00.mat", files.Put(new SignBitmap(8, 8), 43));
    }

    [Fact]
    public void DestinationIdsComeFromFileNames()
    {
        Assert.Equal("ceske_budejovice", BusDisplay.DestinationId("C:/x/ceske_budejovice.png"));
        Assert.Equal("berlin", BusDisplay.DestinationId("Berlin.BMP"));
        Assert.Null(BusDisplay.DestinationId("notes.txt"));
        Assert.Null(BusDisplay.DestinationId("bad name.png"));
    }
}
