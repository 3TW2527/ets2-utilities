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
/// What the coach's front destination display shows. Three layers, each over the one before:
/// the static display (the fallback, baked into the mod), the display during a trip, and an
/// override picture sent from the app or another program until it's washed off.
/// </summary>
public sealed class BusDisplaySettings
{
    public bool Enabled { get; set; }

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

    // ---------- during a trip ----------

    /// <summary>What the display shows during a trip (a job), over the static display.</summary>
    public TripMode Trip { get; set; } = TripMode.CustomText;

    /// <summary>Custom text: the route number when <see cref="RouteKind"/> is Fixed, e.g. "X42". Optional.</summary>
    public string Route { get; set; } = "";

    /// <summary>Custom text: a fixed route number, or a new random 3-digit one for each trip.</summary>
    public RouteKind RouteKind { get; set; } = RouteKind.Fixed;

    /// <summary>Custom text: the route number before or after the text.</summary>
    public RouteSide RouteSide { get; set; } = RouteSide.Left;

    /// <summary>Custom text: {destination} is replaced by the game's own destination.</summary>
    public string Text { get; set; } = BusDisplay.DestinationToken;

    /// <summary>Custom text: the game's font (baked in), or drawn as LED dots during a trip (live).</summary>
    public TextLook CustomLook { get; set; } = TextLook.GameFont;

    /// <summary>Custom text in the game's font: the colour.</summary>
    public DisplayColor Color { get; set; } = DisplayColor.Amber;

    /// <summary>Custom text in the game's font: 1 = the game's letter size; smaller fits longer text.</summary>
    public double Size { get; set; } = 1;

    /// <summary>Custom text as LED dots: how it becomes the sign (it fills the display).</summary>
    public SignStyle CustomStyle { get; set; } = new();

    /// <summary>Next stop: the label before the second row's stop.</summary>
    public string NextStopLabel { get; set; } = "Next Stop:";

    /// <summary>Next stop: drawn as LED dots, or in the game's font.</summary>
    public TextLook NextStopLook { get; set; } = TextLook.LedDots;

    /// <summary>Next stop in the game's font: the colour.</summary>
    public DisplayColor NextStopColor { get; set; } = DisplayColor.Amber;

    /// <summary>Next stop in the game's font: 1 = the usual letter size.</summary>
    public double NextStopSize { get; set; } = 1;

    /// <summary>Next stop as LED dots: how the rows become the sign (they always fill the display).</summary>
    public SignStyle NextStopStyle { get; set; } = new();

    // ---------- override ----------

    /// <summary>The override pictures, each with a nickname: built into the mod, to put on the display at any time.</summary>
    public List<DisplayPreset> Presets { get; set; } = [];

    /// <summary>How override pictures become the sign.</summary>
    public SignStyle OverrideStyle { get; set; } = new();

    /// <summary>
    /// What the mod file on disk carries, set when the app writes it. The gallery and its look are
    /// saved as you edit them, so they can be ahead of the mod until the next Apply.
    /// </summary>
    public BuiltOverrides? Built { get; set; }

    // Destination pictures are on hold: no pictures are planned for now.
    // /// <summary>Show a picture from the destination library when the trip goes to that city.</summary>
    // public bool DestinationPictures { get; set; }

    /// <summary>Let other programs on this PC send pictures and text (http://127.0.0.1:port).</summary>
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

/// <summary>What the display shows during a trip.</summary>
public enum TripMode
{
    /// <summary>Nothing changes: the static display shows during trips too.</summary>
    Off,

    /// <summary>The game's own display.</summary>
    GameDefault,

    /// <summary>The game's own display, with the destination in English (live).</summary>
    GameEnglish,

    /// <summary>Your text with {destination} and a route number.</summary>
    CustomText,

    /// <summary>Two rows in English, destination and next stop, drawn over the whole display (live).</summary>
    NextStop,
}

public enum RouteKind { Fixed, Random }

/// <summary>How a trip text is drawn: the game's own font, or LED dots like a picture.</summary>
public enum TextLook { GameFont, LedDots }

public enum RouteSide { Left, Right }

/// <summary>The override pictures as the mod was built with them.</summary>
public sealed class BuiltOverrides
{
    /// <summary>The files, in order: the i-th is built in as <see cref="BusDisplay.PresetName"/>(i).</summary>
    public List<string> Paths { get; set; } = [];

    public SignStyle Style { get; set; } = new();

    /// <summary>When the mod was written: a game started before that still has the older mod.</summary>
    public DateTime WrittenUtc { get; set; }
}

/// <summary>An override picture: its nickname (also its name in the API) and its file.</summary>
public sealed class DisplayPreset
{
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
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
/// files when it starts, so a change to the mod needs a restart.
/// </summary>
public static class BusDisplay
{
    public const string GamePath = "ui/template/dashboard_text.dlc_bus.sii";
    public const string TemplateName = "txt.dlc_bus.bus_panel";
    public const string DestinationToken = "{destination}";
    public const int MaxLength = 60;

    /// <summary>
    /// One folder mod: the template, the panel window, the static and override pictures, and the live
    /// picture slots the app fills while the game runs (<see cref="LiveFiles"/>), which only a folder
    /// mod can load.
    /// </summary>
    public static readonly ModSpec Mod = new(
        "ets2u_busdisplay", "ETS2 Utilities: Destination display", "ui",
        "Generated by ETS2 Utilities. Shows your own text or pictures on the coaches' front destination display.\n" +
        "Change it from the app, not by hand.") { Folder = true };

    /// <summary>The live picture slots' files, inside the mod folder: the app's, not rebuilt or removed by Apply.</summary>
    public static bool IsLiveFile(string pathInMod) =>
        pathInMod.Replace('\\', '/').TrimStart('/').StartsWith($"material/ui/{LiveFiles.Folder}/", StringComparison.OrdinalIgnoreCase);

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
    /// The trip modes offered now. English names (2) and next stop (4) are off for this release: they
    /// need a redraw on every trip, which the game refuses on the first trip of a session.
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
    /// The mod ships a live slot whenever it's on: the app can then draw the trip display and
    /// override pictures. Without the app the slot shows <see cref="NoTripContent"/>, as a baked
    /// template would.
    /// </summary>
    public static bool UsesLiveSlot(BusDisplaySettings s) => s.Enabled;

    /// <summary>Whether the trip display needs the app (it differs from the static display, or depends on the trip).</summary>
    public static bool TripNeedsApp(BusDisplaySettings s) =>
        s.Enabled && (s.Trip is TripMode.GameEnglish or TripMode.NextStop ||
                      s.Trip == TripMode.CustomText && (s.RouteKind == RouteKind.Random || s.CustomLook == TextLook.LedDots) ||
                      s.Trip != TripMode.Off && s.Static != StaticDisplay.None);

    /// <summary>
    /// The LED-dot look carries its own dots, so the game's LED grid comes off when anything in use
    /// is drawn as LED dots: the static picture, the next-stop rows, or override pictures.
    /// </summary>
    public static bool RemovesGrid(BusDisplaySettings s) =>
        s.Enabled &&
        (s.Static == StaticDisplay.Picture && s.StaticStyle.Look == SignLook.LedDots ||
         s.Trip == TripMode.NextStop && s.NextStopLook == TextLook.LedDots ||
         s.Trip == TripMode.CustomText && s.CustomLook == TextLook.LedDots ||
         (s.Presets.Count > 0 || s.Api) && s.OverrideStyle.Look == SignLook.LedDots);

    /// <summary>What the mod carries for the current gallery, as written at <paramref name="writtenUtc"/>.</summary>
    public static BuiltOverrides BuiltNow(BusDisplaySettings s, DateTime writtenUtc) => new()
    {
        Paths = s.Presets.Select(p => p.Path).ToList(),
        Style = s.OverrideStyle.Clone(),
        WrittenUtc = writtenUtc,
    };

    /// <summary>
    /// The built-in copy of a picture drawn with <paramref name="style"/>, as an index for
    /// <see cref="PresetName"/>, or -1: not in the mod, drawn another way, or the running game
    /// (started at <paramref name="gameStartedUtc"/>) loaded an older mod.
    /// </summary>
    public static int BuiltIndex(BusDisplaySettings s, string path, SignStyle style, DateTime? gameStartedUtc)
    {
        if (s.Built is not { } built || !SameStyle(built.Style, style)) return -1;
        if (gameStartedUtc is { } started && started < built.WrittenUtc) return -1;
        return built.Paths.FindIndex(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Whether two styles draw a picture the same way (a built-in picture can then be reused).</summary>
    public static bool SameStyle(SignStyle a, SignStyle b) =>
        (a.Width, a.Height, a.Look, a.Fit, a.LedColor, a.KeepShape) == (b.Width, b.Height, b.Look, b.Fit, b.LedColor, b.KeepShape);

    /// <summary>The name a gallery picture gets in the mod.</summary>
    public static string PresetName(int index) => "p" + index;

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

    /// <summary>
    /// Text drawn as LED dots (next-stop rows, the custom text) fills the whole display: the panel's
    /// shape (160 × 27 LEDs unless a size is set), no black sides, always LED dots.
    /// </summary>
    public static SignStyle RowStyle(SignStyle style)
    {
        var rows = style.Clone();
        rows.Look = SignLook.LedDots;
        if (rows.Width <= 0 || rows.Height <= 0)
            (rows.Width, rows.Height) = (SignRender.MaxDots.Width, (int)Math.Round(SignRender.MaxDots.Width / SignRender.PanelAspect));
        rows.LedColor = SignRender.ParseColor(style.LedColor) is { } c ? $"{c & 0xFFFFFF:X6}" : "FFCC00";
        rows.KeepShape = false;
        rows.Fit = SignFit.Stretch;
        return rows;
    }

    static SignBitmap Load(string path, string what)
    {
        var load = LoadPicture ?? throw new InvalidOperationException("Pictures can't be read here.");
        if (!File.Exists(path)) throw new FileNotFoundException($"The {what} picture isn't there any more: {path}");
        return load(path);
    }

    /// <summary>Every picture the mod carries, rendered for the display, by name.</summary>
    public static Dictionary<string, SignBitmap> Pictures(BusDisplaySettings s)
    {
        var pictures = new Dictionary<string, SignBitmap>();
        if (!s.Enabled) return pictures;
        if (s.Static == StaticDisplay.Picture)
            pictures[StaticPictureName] = SignRender.Render(Load(s.StaticPicturePath, "static"), s.StaticStyle);
        for (var i = 0; i < s.Presets.Count; i++)
            pictures[PresetName(i)] = SignRender.Render(Load(s.Presets[i].Path, $"\"{s.Presets[i].Name}\""), s.OverrideStyle);
        // Destination pictures are on hold.
        // if (s.DestinationPictures)
        //     foreach (var (id, file) in DestinationFiles())
        //         pictures[DestinationName(id)] = SignRender.Render(Load(file, id), s.OverrideStyle);
        return pictures;
    }

    /// <summary>The mod packed as one file, for checking what it holds (the app writes <see cref="ModFiles"/> as a folder).</summary>
    public static byte[] BuildMod(IGameFiles game, BusDisplaySettings s) => ScsModBuilder.Build(Mod, ModFiles(game, s));

    /// <summary>The mod's files: the template as a live slot, the panel window without its grid for LED dots, and the pictures.</summary>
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
        if (RemovesGrid(s))
        {
            var window = Encoding.UTF8.GetString(game.Read(PanelMarkup.PanelWindowPath));
            files[PanelMarkup.PanelWindowPath] = Encoding.UTF8.GetBytes(PanelMarkup.WithoutGrid(window));
        }
        foreach (var (name, picture) in Pictures(s))
        foreach (var (path, bytes) in DisplayFiles.Picture(PictureFolder, name, picture, nearest: true))
            files[path] = bytes;
        return files;
    }

    /// <summary>Reports what Apply would fail on, before anything is written.</summary>
    public static void Check(BusDisplaySettings s)
    {
        if (!s.Enabled) return;
        switch (s.Static)
        {
            case StaticDisplay.Text when StaticContent(s.StaticText).Length == 0:
                throw new InvalidOperationException("Type the static text first.");
            case StaticDisplay.Picture when !File.Exists(s.StaticPicturePath):
                throw new InvalidOperationException("Choose the static picture first.");
        }
        if (s.Trip == TripMode.CustomText) Content(RouteFor(s), s.Text, s.RouteSide);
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
