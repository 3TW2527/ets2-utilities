using System.Diagnostics;
using System.IO;
using System.Windows;
using Ets2u.Core;
using Ets2u.Core.Display;
using Ets2u.Core.Features;
using Ets2u.Core.Telemetry;

namespace Ets2u.App;

/// <summary>
/// Changes the coaches' destination displays while the game runs. Once a second (or at once when
/// asked) it reads the trip from the plugin, then:
/// <list type="bullet">
/// <item><b>The LED signs</b> (<see cref="ModelSigns"/>): works out what they show (an override picture
/// or text, else the trip display, else the static display), draws it one pixel per LED and hands it
/// to the plugin, which writes it into the signs' texture on the graphics card. No redraw, no limits:
/// any trip, the first one included, and without one.</item>
/// <item><b>The game's own display</b> (<see cref="LivePanel"/>): it only switches its template. Without
/// a trip the template holds the static display, which the game draws when you spawn, load a save, or
/// start or end a trip. During a trip, when the trip display differs from what the game drew, it
/// writes that and makes the game redraw (not on the first trip after the game starts: the game
/// ignores it then and shows it at the trip's end instead), then puts the static display back.</item>
/// </list>
/// Off with TruckersMP; undoes its changes to the game's memory when it stops.
/// </summary>
public sealed class LiveDisplay : IDisposable
{
    readonly AppServices _app;
    readonly TelemetryReader _telemetry = new();
    readonly CancellationTokenSource _stop = new();
    readonly object _gate = new();

    // The game's display
    GameMemory? _memory;
    LivePanel? _panel;
    string? _template;     // what the template holds now
    string? _shown;        // what the panel last redrew with during this trip
    string? _jobKey;       // which trip and stage _shown belongs to
    string? _stock;        // the game's template markup, with %0
    string? _noTrip;       // the static display (or, with none, the armed trip display)
    string? _armed;        // the trip display as known before a trip
    string? _route;        // custom text: this trip's random route number
    bool _hadJob;
    DateTime _settleUntil;  // the game may still be redrawing from the template until then: don't change it
    bool? _redrawWorks;     // a trip has ended this game session, so the game redraws when nudged (null: not seen yet)
    string? _lastLog;

    // The LED signs
    SignFeed? _signs;
    readonly SignSource?[] _sentSigns = new SignSource?[ModelSigns.Sizes.Length]; // overrides, per sign size, until washed off
    readonly string?[] _signKeys = new string?[ModelSigns.Sizes.Length];          // what each size shows now
    readonly string[] _signWhy = new string[ModelSigns.Sizes.Length];
    int _signPid;           // the game session it was sent to
    string? _signRoute;     // my text: this trip's random route number
    bool _signHadJob;
    long _nextPageAt = long.MaxValue; // when an override's next page is due (Environment.TickCount64)

    /// <summary>How long the game may take to redraw after a nudge or a trip's end, reading the template as it goes.</summary>
    static readonly TimeSpan Settle = TimeSpan.FromSeconds(2.5);

    /// <summary>The game's display.</summary>
    public event Action<string>? StatusChanged;
    public string Status { get; private set; } = "Off.";

    /// <summary>The LED signs.</summary>
    public event Action<string>? SignStatusChanged;
    public string SignStatus { get; private set; } = "Off.";

    public LiveDisplay(AppServices app)
    {
        _app = app;
        _ = Task.Run(Loop);
    }

    BusDisplaySettings Settings => _app.Settings.BusDisplay;

    /// <summary>Something here needs the engine: the game's display or the LED signs.</summary>
    public bool Wanted => BusDisplay.Wanted(Settings);

    // ---------- LED signs: overrides ----------

    /// <summary>Puts one of the override pictures on the LED signs of its size until <see cref="Clear"/>.</summary>
    public string ShowPreset(DisplayPreset preset, SignStyle style)
    {
        if (!File.Exists(preset.Path)) throw new FileNotFoundException($"The picture \"{preset.Name}\" isn't there any more: {preset.Path}");
        var picture = Application.Current.Dispatcher.Invoke(() => DisplayPictures.Load(preset.Path));
        var slot = SlotFor(picture, $"\"{preset.Name}\"");
        SetSign(slot, SignSource.FromFile(preset.Path, style, $"\"{preset.Name}\""));
        return $"\"{preset.Name}\" is on the {ModelSigns.Sizes[slot].W} × {ModelSigns.Sizes[slot].H} LED signs until you press Wash.";
    }

    /// <summary>Puts any picture on the LED signs of its size until <see cref="Clear"/>.</summary>
    public string ShowPicture(SignBitmap picture, SignStyle? style = null)
    {
        var slot = SlotFor(picture, "The picture");
        SetSign(slot, SignSource.FromPicture(picture, style ?? Settings.OverrideStyle, "your picture"));
        return $"Shown on the {ModelSigns.Sizes[slot].W} × {ModelSigns.Sizes[slot].H} LED signs.";
    }

    /// <summary>
    /// Puts pages of pictures, all of one sign size, on the LED signs of that size until <see cref="Clear"/>:
    /// each shows for its own number of seconds, then the next, round and round.
    /// </summary>
    public string ShowPages(SignBitmap[] pages, double[] seconds, SignStyle? style = null)
    {
        if (pages.Length == 0) throw new ArgumentException("Send at least one page.");
        if (seconds.Length != pages.Length) throw new ArgumentException("Give each page its seconds.");
        if (seconds.Any(s => !(s >= 0.1 && s <= 3600))) throw new ArgumentException("Each page's seconds must be from 0.1 to 3600.");
        var slot = SlotFor(pages[0], "The first page");
        for (var i = 1; i < pages.Length; i++)
            if (SlotFor(pages[i], $"Page {i + 1}") != slot) throw new ArgumentException("All the pages must be the same size.");
        SetSign(slot, SignSource.FromPages(pages, seconds, style ?? Settings.OverrideStyle,
            pages.Length == 1 ? "your picture" : $"your {pages.Length} pages"));
        var size = ModelSigns.Sizes[slot];
        return $"{(pages.Length == 1 ? "Shown" : $"{pages.Length} pages take turns")} on the {size.W} × {size.H} LED signs.";
    }

    /// <summary>Puts one or two rows of text on every LED sign until <see cref="Clear"/>.</summary>
    public void ShowText(string top, string? bottom)
    {
        var colour = SignRender.ParseColor(Settings.OverrideStyle.LedColor) ?? BusDisplay.Argb(Settings.SignColor);
        var text = SignSource.FromText(top, bottom, colour, "your text");
        for (var i = 0; i < ModelSigns.Sizes.Length; i++) SetSign(i, text);
    }

    /// <summary>Washes the overrides off every LED sign: back to the trip display and the static displays.</summary>
    public void Clear()
    {
        for (var i = 0; i < ModelSigns.Sizes.Length; i++) SetSign(i, null);
    }

    /// <summary>Washes the override off the LED signs of one size only, e.g. "128x32".</summary>
    public string Clear(string sizeTag)
    {
        var slot = Array.FindIndex(ModelSigns.Sizes, s => string.Equals(s.Tag, sizeTag.Trim(), StringComparison.OrdinalIgnoreCase));
        if (slot < 0) throw new ArgumentException($"No LED sign is {sizeTag}. Sizes: {string.Join(", ", ModelSigns.Sizes.Select(s => s.Tag))}.");
        SetSign(slot, null);
        return $"Washed off the {ModelSigns.Sizes[slot].W} × {ModelSigns.Sizes[slot].H} LED signs.";
    }

    /// <summary>LED signs show pictures pixel for pixel: one goes only to the signs of its own size.</summary>
    static int SlotFor(SignBitmap picture, string what)
    {
        var slot = BusDisplay.SignSlotFor(picture.Width, picture.Height);
        if (slot < 0)
            throw new InvalidOperationException($"{what} is {picture.Width} × {picture.Height}: no LED sign is that size. " +
                                                $"Pictures for the signs must be {BusDisplay.SignSizesText}.");
        return slot;
    }

    void SetSign(int slot, SignSource? source)
    {
        if (!Settings.ModelSigns) throw new InvalidOperationException("Turn on the LED signs (Add LED signs in real sign sizes) and Apply first.");
        lock (_gate) _sentSigns[slot] = source;
        Kick();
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
            // Once a second, sooner when a page of an override is due to turn.
            var wait = (int)Math.Clamp(Interlocked.Read(ref _nextPageAt) - Environment.TickCount64, 10, 1000);
            try { await _kick.WaitAsync(wait, _stop.Token); }
            catch (OperationCanceledException) { break; }
        }
    }

    readonly object _tickGate = new();

    void Tick()
    {
        if (!Wanted) { Release("Off."); ReportSign("Off."); return; }
        if (TruckersMpRunning())
        {
            const string tmp = "Off while TruckersMP runs: its anti-cheat may object.";
            Release(tmp);
            ReportSign(tmp);
            return;
        }
        var process = Process.GetProcessesByName(GameMemory.ProcessName).FirstOrDefault();
        if (process is null) { Release("Waiting for the game."); ReportSign("Waiting for the game."); return; }

        var frame = _telemetry.Read();
        var job = frame is { JobKind: > 0 } f ? JobPlaces.From(JobText.Parse(f.JobInfo)) : null;

        if (Settings.ModelSigns)
        {
            try { FeedSigns(process.Id, job); }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or FormatException or NotSupportedException or ArgumentException)
            {
                ReportSign(ex.Message);
            }
        }
        else ReportSign("Off.");

        if (Settings.Enabled) TickPanel(process, job);
        else Release("Off: the game's own display isn't changed.");
    }

    // ---------- the game's display ----------

    void TickPanel(Process process, JobPlaces? job)
    {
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
        string armed, noTrip;
        lock (_gate)
        {
            if (_armed is null || _noTrip is null) Prepare();
            (armed, noTrip) = (_armed!, _noTrip!);
        }

        var plan = DisplayDirector.Plan(Settings, job, noTrip, armed, _stock!);
        string Name(string? markup) =>
            markup is null ? "nothing yet" : markup == noTrip ? "the static display"
            : markup == armed ? "the trip display as armed" : plan.Why;

        if (job is null)
        {
            // Without a trip the template always holds the static display: the game builds the display
            // from it when you spawn, load a save, or start or end a trip.
            if (DateTime.UtcNow >= _settleUntil) WriteTemplate(noTrip, "without a trip: " + Name(noTrip));
            _shown = null;
            _jobKey = null;
            Report("No trip: ready for the next one.");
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
            // shows up when the trip ends, in place of the static display. So leave it.
            _shown = drawn;
            if (DateTime.UtcNow >= _settleUntil) WriteTemplate(noTrip, "for the trip's end: " + Name(noTrip));
            Report("First trip since the game started: the game can't redraw its display until a trip has ended, so it stays as it is. " +
                   "The static display shows when this trip ends.");
            return;
        }

        var content = plan.Content;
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
        if (DateTime.UtcNow >= _settleUntil) WriteTemplate(noTrip, "for the trip's end: " + Name(noTrip));
        Report(nudged > 0
            ? $"Showing: {plan.Why}."
            : $"Couldn't make the display redraw (\"{job.Final}\" not found in memory); it updates when the trip ends.");
    }

    /// <summary>What the live display did, in the app's log (once per change), so a test leaves a record.</summary>
    void Log(string what)
    {
        if (what == _lastLog) return;
        _lastLog = what;
        AppDirs.Log("Display: " + what);
    }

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

    // ---------- the LED signs ----------

    /// <summary>
    /// Puts what each LED sign size should show into the plugin's shared memory, when it changes (and
    /// once for each game session). The plugin uploads it to the signs' texture on the next frame.
    /// </summary>
    void FeedSigns(int pid, JobPlaces? job)
    {
        if (pid != _signPid)
        {
            _signPid = pid;
            Array.Clear(_signKeys);
        }
        if (job is null && _signHadJob) _signRoute = null; // a new random route number for the next trip
        _signHadJob = job is not null;
        _signRoute ??= BusDisplay.RandomRoute();

        _signs ??= new SignFeed();
        var now = Environment.TickCount64;
        var nextPage = long.MaxValue;
        for (var i = 0; i < ModelSigns.Sizes.Length; i++)
        {
            SignSource source;
            lock (_gate) source = _sentSigns[i] ?? SignPlan.For(Settings, job, _signRoute, i);
            (source, var due) = source.PageAt(now);
            nextPage = Math.Min(nextPage, due);
            if (source.Key == _signKeys[i]) continue;
            var size = ModelSigns.Sizes[i];
            string? error = null;
            var dots = Application.Current.Dispatcher.Invoke(() => SignPlan.Draw(source, size, out error));
            _signs.Show(i, dots);
            _signKeys[i] = source.Key;
            var why = error is null ? source.Why : $"nothing ({source.Why}: {error})";
            if (why != _signWhy[i]) AppDirs.Log($"Display: {size.Tag} LED signs show {why}"); // not every page turn
            _signWhy[i] = why;
        }
        Interlocked.Exchange(ref _nextPageAt, nextPage);
        var what = string.Join("; ", ModelSigns.Sizes.Select((s, i) => $"{s.W} × {s.H}: {_signWhy[i]}"));
        ReportSign(_signs.Caught
            ? what
            : $"Ready ({what}). It shows once the game has a coach with an LED sign loaded (needs the app's plugin installed; DirectX 11 or OpenGL).");
    }

    // ---------- common ----------

    static bool TruckersMpRunning() =>
        Process.GetProcesses().Any(p => p.ProcessName.Contains("truckersmp", StringComparison.OrdinalIgnoreCase));

    void Report(string status)
    {
        if (status == Status) return;
        Status = status;
        StatusChanged?.Invoke(status);
    }

    void ReportSign(string status)
    {
        if (status == SignStatus) return;
        SignStatus = status;
        SignStatusChanged?.Invoke(status);
    }

    /// <summary>Puts the game's template back and lets go of the game's memory.</summary>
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
        _redrawWorks = null;
        if (status is not null) Report(status);
    }

    /// <summary>Settings changed: rebuild what's derived from them.</summary>
    public void SettingsChanged()
    {
        lock (_gate) { _armed = _noTrip = null; _shown = null; Array.Clear(_signKeys); }
        Kick();
    }

    /// <summary>Stops and puts the game's template back before the app exits.</summary>
    public void Dispose()
    {
        _stop.Cancel();
        _kick.Release();
        // A tick may be waiting on this (UI) thread to draw: don't wait for it forever.
        if (Monitor.TryEnter(_tickGate, 2000))
            try { Release(); }
            finally { Monitor.Exit(_tickGate); }
        _telemetry.Dispose();
        _signs?.Dispose();
    }
}
