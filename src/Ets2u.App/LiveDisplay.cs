using System.Diagnostics;
using System.IO;
using System.Windows;
using Ets2u.Core;
using Ets2u.Core.Display;
using Ets2u.Core.Features;
using Ets2u.Core.Telemetry;

namespace Ets2u.App;

/// <summary>
/// Changes the coach destination display while the game runs (see <see cref="LivePanel"/>). Once a
/// second it reads the trip from the plugin and decides what the display should show
/// (<see cref="DisplayDirector"/>):
/// <list type="bullet">
/// <item>Without a trip the template holds the static display, which the game draws when you
/// spawn, load a save, or start or end a trip.</item>
/// <item>During a trip, when what should show differs from what the game drew, it writes that and
/// makes the game redraw (not on the first trip after the game starts: the game ignores it then,
/// and shows it at the trip's end instead). A moment later it puts the static display back, so
/// that's what the game draws when the trip ends.</item>
/// <item>An override picture beats both until it's washed off.</item>
/// </list>
/// Off with TruckersMP; undoes its changes when it stops.
/// </summary>
public sealed class LiveDisplay : IDisposable
{
    readonly AppServices _app;
    readonly TelemetryReader _telemetry = new();
    readonly CancellationTokenSource _stop = new();
    readonly object _gate = new();
    readonly Dictionary<string, string> _textCache = new();

    GameMemory? _memory;
    LivePanel? _panel;
    string? _template;     // what the template holds now
    string? _shown;        // what the panel last redrew with during this trip
    string? _jobKey;       // which trip and stage _shown belongs to
    string? _sent;         // the override picture, until washed off
    GameLocale? _english;
    string? _stock;        // the game's template markup, with %0
    string? _noTrip;       // the static display (or, with none, the armed trip display)
    string? _armed;        // the trip display as known before a trip
    string? _route;        // custom text: this trip's random route number
    bool _hadJob;
    DateTime _settleUntil;  // the game may still be redrawing from the template until then: don't change it
    bool? _redrawWorks;     // a trip has ended this game session, so the game redraws when nudged (null: not seen yet)
    string? _lastLog;
    bool? _filesLoaded;     // whether the running game loaded the display mod as a folder, with its slots (null: can't tell yet)
    DateTime _filesCheckedAt;

    /// <summary>How long the game may take to redraw after a nudge or a trip's end, reading the template as it goes.</summary>
    static readonly TimeSpan Settle = TimeSpan.FromSeconds(2.5);

    public event Action<string>? StatusChanged;
    public string Status { get; private set; } = "Off.";

    public LiveDisplay(AppServices app)
    {
        _app = app;
        _ = Task.Run(Loop);
    }

    BusDisplaySettings Settings => _app.Settings.BusDisplay;

    /// <summary>The mod is on with its live slot.</summary>
    public bool Wanted => BusDisplay.UsesLiveSlot(Settings);

    /// <summary>Whether an override picture is on the display (or waiting for the next redraw).</summary>
    public bool Overriding
    {
        get { lock (_gate) return _sent is not null; }
    }

    /// <summary>Shows a gallery picture (built into the mod) until <see cref="Clear"/>.</summary>
    public void ShowBuiltIn(string name) => Send(BusDisplay.PictureMarkup(name));

    /// <summary>Shows any picture until <see cref="Clear"/> (it takes one of this game session's picture slots).</summary>
    public string ShowPicture(SignBitmap picture, SignStyle? style = null)
    {
        if (_filesLoaded == false) throw new InvalidOperationException(FilesOff);
        var texture = SignRender.Render(picture, style ?? Settings.OverrideStyle);
        lock (_gate)
        {
            if (_memory is null) throw new InvalidOperationException("The game isn't running (or the app can't reach it yet).");
            var markup = Files.Put(texture, _memory.ProcessId)
                         ?? throw new InvalidOperationException($"All {LiveFiles.Slots} picture slots are used this game session; restart the game to reuse them.");
            _sent = markup;
        }
        Kick();
        return "Shown.";
    }

    /// <summary>
    /// Shows one of the override pictures until <see cref="Clear"/>: its copy built into the mod when
    /// the running game has it drawn this way, otherwise a fresh copy in a picture slot.
    /// </summary>
    public string ShowPreset(DisplayPreset preset, SignStyle style)
    {
        DateTime? started = null;
        lock (_gate)
            if (_memory is { } memory)
                try { started = Process.GetProcessById(memory.ProcessId).StartTime.ToUniversalTime(); }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
        var built = BusDisplay.BuiltIndex(Settings, preset.Path, style, started);
        if (built >= 0)
        {
            ShowBuiltIn(BusDisplay.PresetName(built));
            return $"Showing \"{preset.Name}\" until you press Wash.";
        }
        if (!File.Exists(preset.Path)) throw new FileNotFoundException($"The picture \"{preset.Name}\" isn't there any more: {preset.Path}");
        var picture = Application.Current.Dispatcher.Invoke(() => DisplayPictures.Load(preset.Path));
        ShowPicture(picture, style);
        return $"Showing \"{preset.Name}\" until you press Wash. The game hasn't loaded it built in like this (Apply, then restart the game), so it took one of this game session's picture slots.";
    }

    /// <summary>Shows text in two rows (as LEDs when it can) until <see cref="Clear"/>.</summary>
    public void ShowText(string top, string? bottom)
    {
        var style = Settings.OverrideStyle;
        Send(RenderRows(top, bottom, style.Look == SignLook.LedDots, style, BusDisplay.ColorValue(DisplayColor.Amber), 1));
    }

    public void Send(string markup)
    {
        PanelMarkup.CheckContent(markup);
        lock (_gate) _sent = markup;
        Kick();
    }

    /// <summary>Washes the override off: back to the static display and the trip display.</summary>
    public void Clear()
    {
        lock (_gate) _sent = null;
        Kick();
    }

    LiveFiles Files => new(_app.Paths.ModDir, _app.Mine(BusDisplay.Mod));

    string FilesOff =>
        $"The game loaded an older Destination display mod without its live pictures, so pictures drawn while you drive " +
        $"would show pink. Apply on this page, check \"{BusDisplay.Mod.DisplayName}\" is on in the Mod Manager, then restart the game.";

    /// <summary>
    /// Reads the game's log to see whether it loaded the display mod as a folder (with its live
    /// picture slots) rather than an older packed copy: once per game session, rechecking every few
    /// seconds until the profile's mods have loaded.
    /// </summary>
    void CheckFiles()
    {
        if (_filesLoaded is not null || DateTime.UtcNow - _filesCheckedAt < TimeSpan.FromSeconds(5)) return;
        _filesCheckedAt = DateTime.UtcNow;
        var documents = Path.GetDirectoryName(_app.Paths.ModDir);
        if (documents is null) return;
        _filesLoaded = GameLog.LoadedFile(documents, _app.Mine(BusDisplay.Mod).FileName);
        if (_filesLoaded == false) _textCache.Clear();
    }

    readonly SemaphoreSlim _kick = new(0);
    void Kick() => _kick.Release();

    async Task Loop()
    {
        while (!_stop.IsCancellationRequested)
        {
            try { lock (_tickGate) if (!_stop.IsCancellationRequested) Tick(); }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or FormatException)
            {
                Report(ex.Message);
            }
            catch (Exception ex)
            {
                AppDirs.Log("Live display: " + ex);
                Report("Stopped after an error: " + ex.Message);
            }
            try { await _kick.WaitAsync(1000, _stop.Token); }
            catch (OperationCanceledException) { break; }
        }
    }

    readonly object _tickGate = new();

    void Tick()
    {
        if (!Wanted) { Release("Off."); return; }
        if (TruckersMpRunning()) { Release("Off while TruckersMP runs: its anti-cheat may object to memory changes."); return; }

        var process = Process.GetProcessesByName(GameMemory.ProcessName).FirstOrDefault();
        if (process is null) { Release("Waiting for the game."); return; }
        if (_memory is null || _memory.ProcessId != process.Id)
        {
            Release();
            _memory = GameMemory.Open();
            if (_memory is null) return;
            _panel = new LivePanel(_memory, BusDisplay.SlotBytes);
        }
        if (!_panel!.Find())
        {
            Report("The Destination display mod isn't loaded with a live slot: apply, turn it on in the Mod Manager, and restart the game.");
            return;
        }

        CheckFiles();
        var frame = _telemetry.Read();
        var job = frame is { JobKind: > 0 } f ? JobPlaces.From(JobText.Parse(f.JobInfo)) : null;
        // Measured on 1.62: the game redraws on a nudge only once a trip has ended in this game
        // session. Attached mid-trip, there's no knowing: assume it does.
        _redrawWorks ??= job is not null;
        if (job is null && _hadJob)
        {
            // A trip ended: the game redraws from the template (the static display) now; leave it be
            // for a moment before arming the next trip. The next one gets a new route number.
            _route = null;
            _armed = _noTrip = null;
            _settleUntil = DateTime.UtcNow + Settle;
            _redrawWorks = true;
            Log("trip ended: the game draws what the template holds");
        }
        _hadJob = job is not null;
        _route ??= BusDisplay.RandomRoute();
        string? sent, armed, noTrip;
        lock (_gate)
        {
            if (_armed is null || _noTrip is null) Prepare();
            (sent, armed, noTrip) = (_sent, _armed!, _noTrip!);
        }

        var plan = DisplayDirector.Plan(Settings, job, sent, English, noTrip, armed, _stock!, _route);
        var afterTrip = sent ?? noTrip;
        string Name(string? markup) =>
            markup is null ? "nothing yet" : markup == sent ? "your picture" : markup == noTrip ? "the static display"
            : markup == armed ? "the trip display as armed" : Describe(plan);

        if (job is null)
        {
            // Without a trip the template always holds the static display (or your picture): the game
            // builds the display from it when you spawn, load a save, or start or end a trip. The trip
            // display is drawn by a redraw once a trip is on, never left in the template.
            if (DateTime.UtcNow >= _settleUntil) WriteTemplate(afterTrip, "without a trip: " + Name(afterTrip));
            _shown = null;
            _jobKey = null;
            Report(sent is null ? "No trip: ready for the next one." : "No trip: your picture shows when a trip starts or ends.");
            return;
        }

        // At a trip's start the game drew whatever the template held; after that, what was last shown.
        var starting = _jobKey is null;
        var drawn = starting ? _template : _shown;
        _jobKey = $"{job.Final}|{job.Next}";
        if (starting) Log($"trip to {job.Final}: the game drew {Name(drawn)}");

        if (_redrawWorks != true)
        {
            // The first trip since the game started can't be redrawn, and a redraw asked for now
            // shows up when the trip ends, in place of the static display. So leave it: the game
            // keeps what it drew, and the static display (or your picture) shows when the trip ends.
            _shown = drawn;
            if (DateTime.UtcNow >= _settleUntil) WriteTemplate(afterTrip, "for the trip's end: " + Name(afterTrip));
            Report("First trip since the game started: the game can't redraw the display until a trip has ended, so it stays as it is. " +
                   (sent is null ? "The static display shows when this trip ends." : "Your picture shows when this trip ends."));
            return;
        }

        var content = plan.Content ?? TripRows(plan.Rows!.Value.Top, plan.Rows.Value.Bottom);
        var nudged = 1;
        if (content != drawn)
        {
            WriteTemplate(content, "to redraw: " + Name(content));
            nudged = _panel.Nudge(job.Final);
            Log(nudged > 0 ? $"redraw asked ({nudged} copies of \"{job.Final}\" nudged)" : $"no redraw: \"{job.Final}\" not found in memory");
            // The nudge's redraws read the template after it returns: changing it now would show the
            // static display instead. Without a redraw there's nothing to wait for.
            if (nudged > 0) _settleUntil = DateTime.UtcNow + Settle;
        }
        _shown = content;
        if (DateTime.UtcNow >= _settleUntil) WriteTemplate(afterTrip, "for the trip's end: " + Name(afterTrip)); // what the game draws when the trip ends
        Report(nudged > 0
            ? $"Showing: {Describe(plan)}."
            : $"Couldn't make the display redraw (\"{job.Final}\" not found in memory); it updates when the trip ends.");
    }

    /// <summary>What the live display did, in the app's log (once per change), so a test leaves a record.</summary>
    void Log(string what)
    {
        if (what == _lastLog) return;
        _lastLog = what;
        AppDirs.Log("Display: " + what);
    }

    static string Describe(DisplayPlan plan) => plan.Rows is { } r
        ? r.Bottom is null ? $"\"{r.Top}\"" : $"\"{r.Top}\" / \"{r.Bottom}\""
        : plan.Why;

    void WriteTemplate(string content, string? why = null)
    {
        if (content == _template) return;
        _panel!.Write(content);
        _template = content;
        if (why is not null) Log("template " + why);
    }

    void Prepare()
    {
        BusDisplay.Normalize(Settings);
        var stock = _app.Game?.TryRead(BusDisplay.GamePath) ?? throw new InvalidOperationException("The display's template isn't in the game's files (coaches DLC).");
        var markup = Core.Sii.SiiDocument.Parse(stock) is var doc
            ? doc.GetValue(doc.Units.First(u => u.Name == BusDisplay.TemplateName), "text") ?? "" : "";
        _stock = markup.Trim('"');
        _noTrip = BusDisplay.NoTripContent(Settings, markup, _route);
        _armed = BusDisplay.ArmedContent(Settings, markup, _route);
    }

    string? English(string id)
    {
        if (_english is null && _app.Paths.InstallDir is { } dir)
        {
            using var locale = new Core.Extract.HashFsArchive(Path.Combine(dir, "locale.scs"));
            _english = GameLocale.Load(locale, GameLocale.English);
        }
        return _english?[id];
    }

    /// <summary>The trip display's rows, drawn the way its mode says: LED dots or the game's font.</summary>
    string TripRows(string top, string? bottom)
    {
        var s = Settings;
        return s.Trip == TripMode.CustomText
            ? RenderRows(top, bottom, s.CustomLook == TextLook.LedDots, s.CustomStyle, BusDisplay.ColorValue(s.Color), s.Size)
            : RenderRows(top, bottom, s.NextStopLook == TextLook.LedDots, s.NextStopStyle, BusDisplay.ColorValue(s.NextStopColor), s.NextStopSize);
    }

    /// <summary>
    /// One or two rows: as LEDs over the whole display, in a fresh picture slot, or in the game's
    /// font (also when the picture slots are used up).
    /// </summary>
    string RenderRows(string top, string? bottom, bool led, SignStyle ledStyle, string fontColor, double fontSize)
    {
        var style = BusDisplay.RowStyle(ledStyle);
        var key = $"{top}|{bottom}|{led}|{style.Width}x{style.Height}|{style.LedColor}|{fontColor}|{fontSize}";
        if (_textCache.TryGetValue(key, out var cached)) return cached;
        var font = DisplayDirector.TextRows(top, bottom, fontColor, fontSize);
        var markup = font;
        var files = Files;
        if (led && _filesLoaded != false && files.Exists && _memory is { } memory && files.Left(memory.ProcessId) > 0)
        {
            var sign = Application.Current.Dispatcher.Invoke(() => DisplayPictures.TextSign(top, bottom, style.Width, style.Height));
            markup = files.Put(SignRender.Render(sign, style), memory.ProcessId) ?? font;
        }
        _textCache[key] = markup;
        return markup;
    }

    static bool TruckersMpRunning() =>
        Process.GetProcesses().Any(p => p.ProcessName.Contains("truckersmp", StringComparison.OrdinalIgnoreCase));

    void Report(string status)
    {
        if (_filesLoaded == false && _memory is not null) status += " " + FilesOff;
        if (status == Status) return;
        Status = status;
        StatusChanged?.Invoke(status);
    }

    /// <summary>Puts the template back and lets go of the game.</summary>
    void Release(string? status = null)
    {
        try { _panel?.Restore(); }
        catch (Exception ex) when (ex is InvalidOperationException) { }
        _memory?.Dispose();
        _memory = null;
        _panel = null;
        _template = _shown = _jobKey = null;
        _armed = _noTrip = null;
        _hadJob = false;
        _filesLoaded = null;
        _filesCheckedAt = default;
        _redrawWorks = null;
        _textCache.Clear();
        if (status is not null) Report(status);
    }

    /// <summary>Settings changed: rebuild what's derived from them.</summary>
    public void SettingsChanged()
    {
        lock (_gate) { _armed = _noTrip = null; _textCache.Clear(); _shown = null; }
        Kick();
    }

    /// <summary>Stops and puts the game's template back before the app exits.</summary>
    public void Dispose()
    {
        _stop.Cancel();
        _kick.Release();
        // A tick may be waiting on this (UI) thread to draw text: don't wait for it forever.
        if (Monitor.TryEnter(_tickGate, 2000))
            try { Release(); }
            finally { Monitor.Exit(_tickGate); }
        _telemetry.Dispose();
    }
}
