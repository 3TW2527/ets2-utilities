using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Ets2u.Core.Display;
using Ets2u.Core.Extract;
using Ets2u.Core.Mods;
using Ets2u.Core.Sii;

namespace Ets2u.Core.Features;

/// <summary>The colour of the destination display's LEDs.</summary>
public enum DisplayColor { Amber, Orange, Yellow, White, Green }

/// <summary>
/// What the coaches' destination displays show. The static display (the fallback) is shared. During a
/// trip, the game's own display and the LED signs (<see cref="ModelSigns"/>) are set apart: the game's
/// display can only be changed through its template (off, its own, or your text with a route number);
/// the LED signs are drawn by the app at any moment, so they also take two rows and override pictures.
/// </summary>
public sealed class BusDisplaySettings
{
    /// <summary>Changes the game's own destination display (the "standard destination display" upgrade).</summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Adds LED signs at real sign sizes (128×32, 144×19, 160×24) to the coaches' upgrade shop, drawn
    /// live by the app (<see cref="Display.ModelSigns"/>).
    /// </summary>
    public bool ModelSigns { get; set; }

    /// <summary>The LED signs' gaps between lit LEDs glow dimly, so they stay sharp from afar.</summary>
    public bool ModelSignGlow { get; set; } = true;

    // ---------- static: the fallback ----------

    public StaticDisplay Static { get; set; } = StaticDisplay.None;

    /// <summary>The fixed text for <see cref="StaticDisplay.Text"/>.</summary>
    public string StaticText { get; set; } = "";

    /// <summary>The picture for <see cref="StaticDisplay.Picture"/>.</summary>
    public string StaticPicturePath { get; set; } = "";

    /// <summary>The static text's LED colour.</summary>
    public DisplayColor StaticColor { get; set; } = DisplayColor.Amber;

    /// <summary>The static text's letter size: 1 = the game's.</summary>
    public double StaticSize { get; set; } = 1;

    /// <summary>How the static picture becomes the sign.</summary>
    public SignStyle StaticStyle { get; set; } = new();

    // ---------- the game's display during a trip ----------

    /// <summary>What the game's display shows during a trip (a job), over the static display.</summary>
    public TripMode Trip { get; set; } = TripMode.CustomText;

    /// <summary>Custom text: the route number when <see cref="RouteKind"/> is Fixed, e.g. "X42". Optional.</summary>
    public string Route { get; set; } = "";

    /// <summary>Custom text: a fixed route number, or a new random 3-digit one for each trip.</summary>
    public RouteKind RouteKind { get; set; } = RouteKind.Fixed;

    /// <summary>Custom text: the route number before or after the text.</summary>
    public RouteSide RouteSide { get; set; } = RouteSide.Left;

    /// <summary>Custom text: {destination} is replaced by the game's own destination.</summary>
    public string Text { get; set; } = BusDisplay.DestinationToken;

    /// <summary>Custom text in the game's font: the colour.</summary>
    public DisplayColor Color { get; set; } = DisplayColor.Amber;

    /// <summary>Custom text in the game's font: 1 = the game's letter size; smaller fits longer text.</summary>
    public double Size { get; set; } = 1;

    // ---------- the LED signs' static displays (live, no Apply) ----------

    /// <summary>
    /// Each LED sign size's own static display, in the order of <see cref="Display.ModelSigns.Sizes"/>:
    /// a 128 × 32 picture doesn't suit a 160 × 24 sign.
    /// </summary>
    public List<SignStatic> SignStatics { get; set; } = [];

    /// <summary>The static display of the LED sign size at <paramref name="slot"/> (an empty one if never set).</summary>
    public SignStatic SignStaticFor(int slot)
    {
        while (SignStatics.Count <= slot) SignStatics.Add(new SignStatic());
        return SignStatics[slot];
    }

    // ---------- the LED signs during a trip (live, no Apply) ----------

    /// <summary>What the LED signs show during a trip, over the static display.</summary>
    public SignTripMode SignTrip { get; set; } = SignTripMode.Destination;

    /// <summary>My text: {destination} is replaced by the trip's destination.</summary>
    public string SignText { get; set; } = BusDisplay.DestinationToken;

    /// <summary>My text: a fixed route number (empty for none) when <see cref="SignRouteKind"/> is Fixed.</summary>
    public string SignRoute { get; set; } = "";

    public RouteKind SignRouteKind { get; set; } = RouteKind.Fixed;

    public RouteSide SignRouteSide { get; set; } = RouteSide.Left;

    /// <summary>Two rows: the label before the next stop.</summary>
    public string NextStopLabel { get; set; } = "Next Stop:";

    /// <summary>The LED colour of the signs' text during a trip.</summary>
    public DisplayColor SignColor { get; set; } = DisplayColor.Amber;

    // ---------- LED signs: override pictures ----------

    /// <summary>
    /// The override pictures, each with a nickname, to put on the LED signs at any time. Each goes to the
    /// signs of its own size, pixel for pixel.
    /// </summary>
    public List<DisplayPreset> Presets { get; set; } = [];

    /// <summary>How override pictures light the signs: one LED colour, or empty for the picture's own colours.</summary>
    public SignStyle OverrideStyle { get; set; } = new();

    // Destination pictures are on hold: no pictures are planned for now.
    // /// <summary>Show a picture from the destination library when the trip goes to that city.</summary>
    // public bool DestinationPictures { get; set; }

    /// <summary>Let other programs on this PC send pictures and text to the LED signs (http://127.0.0.1:port).</summary>
    public bool Api { get; set; }

    public int ApiPort { get; set; } = 4127;
}

/// <summary>The fallback, baked into the mod.</summary>
public enum StaticDisplay
{
    /// <summary>No fallback: the display during a trip stays on (the game's own display when that needs a trip).</summary>
    None,
    Text,
    Picture,
}

/// <summary>What the game's display shows during a trip.</summary>
public enum TripMode
{
    /// <summary>Nothing changes: the static display shows during trips too.</summary>
    Off,

    /// <summary>The game's own display.</summary>
    GameDefault,

    /// <summary>No longer offered (settings from 0.15 and before): read as <see cref="GameDefault"/>.</summary>
    GameEnglish,

    /// <summary>Your text with {destination} and a route number, in the game's font.</summary>
    CustomText,

    /// <summary>No longer offered for the game's display (the LED signs have it): read as <see cref="GameDefault"/>.</summary>
    NextStop,
}

/// <summary>What the LED signs show during a trip.</summary>
public enum SignTripMode
{
    /// <summary>The static display stays on.</summary>
    Off,

    /// <summary>The trip's destination.</summary>
    Destination,

    /// <summary>Your text with {destination} and a route number.</summary>
    CustomText,

    /// <summary>Two rows: the destination, and the next stop below it (one row on the last leg).</summary>
    NextStop,
}

public enum RouteKind { Fixed, Random }

public enum RouteSide { Left, Right }

/// <summary>An override picture: its nickname (also its name in the API) and its file.</summary>
public sealed class DisplayPreset
{
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";

    /// <summary>The picture's size as the app last read it, e.g. "128 × 32" (shown in the list, not saved).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string SizeText { get; set; } = "";
}

/// <summary>One LED sign size's static display: nothing, a text, or a picture of exactly that size.</summary>
public sealed class SignStatic
{
    public StaticDisplay Kind { get; set; } = StaticDisplay.None;
    public string Text { get; set; } = "";
    public DisplayColor Color { get; set; } = DisplayColor.Amber;
    public string PicturePath { get; set; } = "";

    /// <summary>One LED colour for the picture (hex), or empty for its own colours.</summary>
    public string LedColor { get; set; } = "";

    public SignStatic Clone() => (SignStatic)MemberwiseClone();
}

/// <summary>
/// Changes the coaches' front destination display (the "standard destination display" upgrade).
/// How the game draws it, from dlc_bus.scs:
/// <list type="bullet">
/// <item>ui/dashboard/bus_panel_generic.sii is a 512x85 UI window with one text element (id 10) that the
/// game fills with the job's destination, laid out by the template <c>txt.dlc_bus.bus_panel</c>.</item>
/// <item>That template, in ui/template/dashboard_text.dlc_bus.sii, is one line of markup: font, size,
/// colour and <c>%0</c>, where the game's text goes.</item>
/// </list>
/// The mod ships that template as a live slot holding what shows without a trip: the static
/// display, or (with none) the trip display where it doesn't need a trip. Without the app that's
/// all there is. With it, the app rewrites the slot in the game's memory (<see cref="LivePanel"/>):
/// during a trip it writes the trip display and makes the game redraw, then puts the static display
/// back, so that's what the game draws when the trip ends (and when you spawn). The game reads UI
/// files when it starts, so a change to the mod needs a restart. The same mod carries the LED signs
/// (<see cref="Display.ModelSigns"/>), which the app draws without any of that.
/// </summary>
public static class BusDisplay
{
    public const string GamePath = "ui/template/dashboard_text.dlc_bus.sii";
    public const string TemplateName = "txt.dlc_bus.bus_panel";
    public const string DestinationToken = "{destination}";
    public const int MaxLength = 60;

    /// <summary>One folder mod: the template, the static picture and the LED signs.</summary>
    public static readonly ModSpec Mod = new(
        "ets2u_busdisplay", "ETS2 Utilities: Destination display", "ui",
        "Generated by ETS2 Utilities. Shows your own text or pictures on the coaches' front destination display.\n" +
        "Change it from the app, not by hand.") { Folder = true };

    /// <summary>The live picture slots' files, inside the mod folder: the app's, not rebuilt or removed by Apply.</summary>
    public static bool IsLiveFile(string pathInMod) =>
        pathInMod.Replace('\\', '/').TrimStart('/').StartsWith($"material/ui/{LiveFiles.Folder}/", StringComparison.OrdinalIgnoreCase);

    /// <summary>A display colour as 0xAARRGGBB, for the LED signs.</summary>
    public static uint Argb(DisplayColor color)
    {
        var v = Convert.ToUInt32(ColorValue(color), 16); // AABBGGRR
        return (v & 0xFF00FF00) | ((v >> 16) & 0xFF) | ((v & 0xFF) << 16);
    }

    /// <summary>LED colours as the game writes them: AABBGGRR. Amber is the game's own.</summary>
    public static string ColorValue(DisplayColor color) => color switch
    {
        DisplayColor.Orange => "FF0070FF",
        DisplayColor.Yellow => "FF00E6FF",
        DisplayColor.White => "FFF0F0F0",
        DisplayColor.Green => "FF40FF60",
        _ => "FF03B0FA",
    };

    /// <summary>
    /// The modes offered for the game's display: off, its own, your text with a route number. (English
    /// names and next stop needed a redraw on every trip, which the game refuses on a session's first;
    /// the LED signs have next stop instead.)
    /// </summary>
    public static bool Offered(TripMode mode) => mode is not (TripMode.GameEnglish or TripMode.NextStop);

    /// <summary>Settings saved with a mode that's off now use the game's own display. True if it changed.</summary>
    public static bool Normalize(BusDisplaySettings s)
    {
        if (Offered(s.Trip)) return false;
        s.Trip = TripMode.GameDefault;
        return true;
    }

    /// <summary>Keeps markup out of display text: the display would read it as tags, or the SII string can't hold it.</summary>
    public static string Clean(string s) =>
        new(s.Where(c => c is not ('<' or '>' or '"' or '\\' or '%') && !char.IsControl(c)).ToArray());

    /// <summary>
    /// What goes between the template's &lt;nowrap&gt; tags: the text with {destination} as <c>%0</c>,
    /// and the route number before or after it.
    /// </summary>
    public static string Content(string route, string text, RouteSide side = RouteSide.Left)
    {
        var body = string.Join("%0", text.Split(DestinationToken, StringSplitOptions.None).Select(Clean)).Trim();
        var r = Clean(route).Trim();
        var all = r.Length == 0 ? body : body.Length == 0 ? r : side == RouteSide.Left ? r + "  " + body : body + "  " + r;
        if (all.Replace("%0", "").Length > MaxLength)
            throw new FormatException($"The display holds one line: keep it to {MaxLength} characters.");
        return all;
    }

    /// <summary>The custom text as it reads during a trip: route number and the destination filled in.</summary>
    public static string TripText(BusDisplaySettings s, string route, string destination) =>
        Content(route, s.Text, s.RouteSide).Replace("%0", Clean(destination));

    /// <summary>A static text: no {destination}, it doesn't depend on the trip.</summary>
    public static string StaticContent(string text) => Content("", text.Replace(DestinationToken, ""));

    /// <summary>A new route number: three digits.</summary>
    public static string RandomRoute() => Random.Shared.Next(100, 1000).ToString(CultureInfo.InvariantCulture);

    /// <summary>The custom text's route: the fixed one, or <paramref name="random"/> (a new one if null).</summary>
    public static string RouteFor(BusDisplaySettings s, string? random = null) =>
        s.RouteKind == RouteKind.Random ? random ?? RandomRoute() : s.Route;

    public static bool ShowsGameDestination(BusDisplaySettings s) => s.Text.Contains(DestinationToken, StringComparison.Ordinal);

    /// <summary>
    /// Whether a picture of <paramref name="width"/> × <paramref name="height"/> fits a sign size: LED signs
    /// show pictures pixel for pixel, so only an exact match, as the slot index, or -1.
    /// </summary>
    public static int SignSlotFor(int width, int height) =>
        Array.FindIndex(Display.ModelSigns.Sizes, s => s.W == width && s.H == height);

    /// <summary>"128 × 32, 144 × 19 or 160 × 24": the sizes a picture for the LED signs can be.</summary>
    public static string SignSizesText =>
        string.Join(", ", Display.ModelSigns.Sizes[..^1].Select(s => $"{s.W} × {s.H}")) + $" or {Display.ModelSigns.Sizes[^1].W} × {Display.ModelSigns.Sizes[^1].H}";

    /// <summary>The LED signs' text as it reads during a trip.</summary>
    public static string SignTripText(BusDisplaySettings s, string route, string destination) =>
        Regex.Replace(Content(route, s.SignText, s.SignRouteSide).Replace("%0", Clean(destination)), " {3,}", "  ").Trim();

    /// <summary>The LED signs' route number: the fixed one, or <paramref name="random"/>.</summary>
    public static string SignRouteFor(BusDisplaySettings s, string random) =>
        s.SignRouteKind == RouteKind.Random ? random : s.SignRoute;

    // ---------- what the slot holds ----------

    /// <summary>The static display's markup (unquoted), or null with none.</summary>
    public static string? StaticMarkup(BusDisplaySettings s, string stockMarkup) => s.Static switch
    {
        StaticDisplay.Text => TextMarkup(stockMarkup, StaticContent(s.StaticText), s.StaticColor, s.StaticSize).Trim('"'),
        StaticDisplay.Picture => PictureMarkup(StaticPictureName),
        _ => null,
    };

    /// <summary>
    /// What the slot holds before a trip, so the game draws it when the trip starts: the trip
    /// display where it doesn't depend on the trip (the custom text, the game's own markup), else the
    /// game's own markup until the app draws the rest. With the trip display off: the no-trip content.
    /// </summary>
    public static string ArmedContent(BusDisplaySettings s, string stockMarkup, string? route = null) => s.Trip switch
    {
        TripMode.Off => StaticMarkup(s, stockMarkup) ?? stockMarkup.Trim('"'),
        TripMode.CustomText => TextMarkup(stockMarkup, Content(RouteFor(s, route), s.Text, s.RouteSide), s.Color, s.Size).Trim('"'),
        _ => stockMarkup.Trim('"'),
    };

    /// <summary>What shows without a trip (and what the mod ships): the static display, or with none the armed trip display.</summary>
    public static string NoTripContent(BusDisplaySettings s, string stockMarkup, string? route = null) =>
        StaticMarkup(s, stockMarkup) ?? ArmedContent(s, stockMarkup, route);

    /// <summary>The template file without a live slot: what shows without the app.</summary>
    public static byte[] Build(byte[] stock, BusDisplaySettings s)
    {
        if (!s.Enabled) return stock;
        var (doc, unit, markup) = Template(stock);
        doc.SetValue(unit, "text", "\"" + NoTripContent(s, markup) + "\"");
        return doc.ToBytes();
    }

    static (SiiDocument Doc, SiiUnit Unit, string Markup) Template(byte[] stock)
    {
        var doc = SiiDocument.Parse(stock);
        var unit = doc.Units.FirstOrDefault(u => u.Name == TemplateName)
                   ?? throw new FormatException($"No {TemplateName} template in {GamePath}: the game changed.");
        var markup = doc.GetValue(unit, "text") ?? throw new FormatException($"The {TemplateName} template has no text.");
        return (doc, unit, markup);
    }

    /// <summary>The game's own markup, unquoted, from its template file.</summary>
    public static string StockMarkup(byte[] stock) => Template(stock).Markup.Trim('"');

    /// <summary>The stock markup (quoted, as in the file) with <paramref name="content"/>, colour and size.</summary>
    static string TextMarkup(string markup, string content, DisplayColor color, double letterSize)
    {
        var changed = Replace(markup, @"<nowrap>%0</nowrap>", "<nowrap>" + content + "</nowrap>", literal: true);
        changed = Replace(changed, @"(?<=<color value=)[0-9A-Fa-f]{8}", ColorValue(color));
        var size = Math.Clamp(letterSize, 0.3, 1.5);
        return Regex.Replace(changed, @"(?<=\b[xy]scale=)[\d.]+", m =>
            (double.Parse(m.Value, CultureInfo.InvariantCulture) * size).ToString("0.##", CultureInfo.InvariantCulture));
    }

    // ---------- pictures and the live slot ----------

    /// <summary>Folder of the mod's pictures: material/ui/ets2u_disp/.</summary>
    public const string PictureFolder = "ets2u_disp";

    /// <summary>The static picture's name in the mod.</summary>
    public const string StaticPictureName = "static";

    /// <summary>The live slot's size in the template: room for the largest markup we write.</summary>
    public const int SlotBytes = 32768;

    /// <summary>Reads a picture file (PNG, JPG, BMP, GIF). Set by the app, which has the decoders.</summary>
    public static Func<string, SignBitmap>? LoadPicture { get; set; }

    /// <summary>Destination pictures (on hold): &lt;city id&gt;.png (or .jpg/.bmp/.gif), e.g. berlin.png.</summary>
    public static string DestinationDir => Path.Combine(AppDirs.Settings, "destinations");

    static readonly string[] PictureExtensions = [".png", ".bmp", ".jpg", ".jpeg", ".gif"];

    /// <summary>
    /// The mod ships a live slot whenever the game's display is changed: the app can then switch
    /// between the static display and the trip display. Without the app the slot shows
    /// <see cref="NoTripContent"/>, as a baked template would.
    /// </summary>
    public static bool UsesLiveSlot(BusDisplaySettings s) => s.Enabled;

    /// <summary>Whether the trip display needs the app (it differs from the static display, or depends on the trip).</summary>
    public static bool TripNeedsApp(BusDisplaySettings s) =>
        s.Enabled && (s.Trip == TripMode.CustomText && s.RouteKind == RouteKind.Random ||
                      s.Trip != TripMode.Off && s.Static != StaticDisplay.None);

    /// <summary>The mod is wanted: the game's display is changed, or the LED signs are on.</summary>
    public static bool Wanted(BusDisplaySettings s) => s.Enabled || s.ModelSigns;

    /// <summary>"berlin.png" → "berlin"; ids are the game's city tokens (lowercase, digits, _).</summary>
    public static string? DestinationId(string file)
    {
        var id = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
        return PictureExtensions.Contains(Path.GetExtension(file).ToLowerInvariant()) && Regex.IsMatch(id, "^[a-z0-9_]{1,40}$") ? id : null;
    }

    public static string DestinationName(string id) => "d_" + id;

    /// <summary>The destination pictures there are, by city id.</summary>
    public static IReadOnlyDictionary<string, string> DestinationFiles()
    {
        if (!Directory.Exists(DestinationDir)) return new Dictionary<string, string>();
        return Directory.EnumerateFiles(DestinationDir)
            .Select(f => (Id: DestinationId(f), File: f))
            .Where(x => x.Id is not null)
            .GroupBy(x => x.Id!)
            .ToDictionary(g => g.Key, g => g.First().File);
    }

    /// <summary>Markup that shows a picture built into the mod.</summary>
    public static string PictureMarkup(string name) => PanelMarkup.FullPanelPicture(DisplayFiles.MatPath(PictureFolder, name));

    /// <summary>The game's display shows a picture in plain pixels under its own LED grid: no LED dots there.</summary>
    public static SignStyle StaticPictureStyle(SignStyle style)
    {
        var plain = style.Clone();
        plain.Look = SignLook.Plain;
        return plain;
    }

    static SignBitmap Load(string path, string what)
    {
        var load = LoadPicture ?? throw new InvalidOperationException("Pictures can't be read here.");
        if (!File.Exists(path)) throw new FileNotFoundException($"The {what} picture isn't there any more: {path}");
        return load(path);
    }

    /// <summary>Every picture the mod carries for the game's display, rendered for it, by name: the static picture.</summary>
    public static Dictionary<string, SignBitmap> Pictures(BusDisplaySettings s)
    {
        var pictures = new Dictionary<string, SignBitmap>();
        if (!s.Enabled) return pictures;
        if (s.Static == StaticDisplay.Picture)
            pictures[StaticPictureName] = SignRender.Render(Load(s.StaticPicturePath, "static"), StaticPictureStyle(s.StaticStyle));
        // Destination pictures are on hold.
        // if (s.DestinationPictures)
        //     foreach (var (id, file) in DestinationFiles())
        //         pictures[DestinationName(id)] = SignRender.Render(Load(file, id), s.OverrideStyle);
        return pictures;
    }

    /// <summary>The mod packed as one file, for checking what it holds (the app writes <see cref="ModFiles"/> as a folder).</summary>
    public static byte[] BuildMod(IGameFiles game, BusDisplaySettings s) => ScsModBuilder.Build(Mod, ModFiles(game, s));

    /// <summary>The mod's files: the template as a live slot, the static picture, and the LED signs.</summary>
    public static Dictionary<string, byte[]> ModFiles(IGameFiles game, BusDisplaySettings s)
    {
        var stock = game.Read(GamePath);
        var files = new Dictionary<string, byte[]>();
        if (UsesLiveSlot(s))
        {
            var (doc, unit, markup) = Template(stock);
            doc.SetValue(unit, "text", "\"" + PanelMarkup.LiveSlot(NoTripContent(s, markup), SlotBytes) + "\"");
            files[GamePath] = doc.ToBytes();
        }
        else files[GamePath] = stock;
        foreach (var (name, picture) in Pictures(s))
        foreach (var (path, bytes) in DisplayFiles.Picture(PictureFolder, name, picture, nearest: true))
            files[path] = bytes;
        if (s.ModelSigns)
            foreach (var (path, bytes) in Display.ModelSigns.Files(s.ModelSignGlow))
                files[path] = bytes;
        return files;
    }

    /// <summary>Reports what Apply would fail on, before anything is written.</summary>
    public static void Check(BusDisplaySettings s)
    {
        if (!Wanted(s)) return;
        switch (s.Static)
        {
            case StaticDisplay.Text when StaticContent(s.StaticText).Length == 0:
                throw new InvalidOperationException("Type the static text first.");
            case StaticDisplay.Picture when !File.Exists(s.StaticPicturePath):
                throw new InvalidOperationException("Choose the static picture first.");
        }
        if (s.Enabled && s.Trip == TripMode.CustomText) Content(RouteFor(s), s.Text, s.RouteSide);
        foreach (var p in s.Presets)
        {
            if (p.Name.Trim().Length == 0) throw new InvalidOperationException($"Give the override picture {p.Path} a nickname.");
            if (!File.Exists(p.Path)) throw new InvalidOperationException($"The override picture \"{p.Name}\" isn't there any more: {p.Path}");
        }
        if (s.Presets.GroupBy(p => p.Name.Trim(), StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1) is { } twice)
            throw new InvalidOperationException($"Two override pictures are called \"{twice.Key}\": give each its own nickname.");
    }

    static string Replace(string input, string pattern, string replacement, bool literal = false)
    {
        var regex = new Regex(literal ? Regex.Escape(pattern) : pattern);
        if (!regex.IsMatch(input)) throw new FormatException($"The display template no longer has {pattern}: the game changed.");
        return regex.Replace(input, replacement.Replace("$", "$$"), 1);
    }

    /// <summary>
    /// A list of display texts, one per line: "route | text" or just "text". Blank lines and lines
    /// starting with # are skipped. Reads lazily, so a list of millions doesn't need to fit in a list box.
    /// </summary>
    public static IEnumerable<(string Route, string Text)> ReadList(TextReader reader)
    {
        while (reader.ReadLine() is { } line)
        {
            var t = line.Trim();
            if (t.Length == 0 || t.StartsWith('#')) continue;
            var bar = t.IndexOf('|');
            yield return bar < 0 ? ("", t) : (t[..bar].Trim(), t[(bar + 1)..].Trim());
        }
    }

    public static string ListLine(string route, string text) => route.Length == 0 ? text : $"{route} | {text}";

    public static Encoding ListEncoding => new UTF8Encoding(false);
}
