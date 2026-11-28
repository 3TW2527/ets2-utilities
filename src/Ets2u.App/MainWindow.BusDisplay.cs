using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Ets2u.Core;
using Ets2u.Core.Display;
using Ets2u.Core.Features;

namespace Ets2u.App;

/// <summary>
/// The coach destination display page. Three layers, each over the one before: the static display
/// (the fallback, baked into the mod), the display during a trip, and an override picture until
/// it's washed off. Each part has its own look and its own preview.
/// </summary>
public partial class MainWindow
{
    /// <summary>Saved display texts, one per line ("route | text"). Kept out of settings.json: it can be huge.</summary>
    static string BusListPath => Path.Combine(AppDirs.Settings, "destination_texts.txt");

    const int BusListShown = 1000;

    sealed record Choice<T>(T Value, string Label)
    {
        public override string ToString() => Label;
    }

    // English names and next stop are off for this release (BusDisplay.Offered).
    static readonly Choice<TripMode>[] TripChoices =
    [
        new(TripMode.Off, "Off (the static display stays on)"),
        new(TripMode.GameDefault, "The game's own display"),
        new(TripMode.CustomText, "My text, with {destination} and a route number"),
    ];

    LiveDisplay? _live;
    DisplayApi? _api;
    readonly ObservableCollection<DisplayPreset> _presets = [];
    (string Path, SignBitmap Picture)? _busPicture;

    void RefreshBusDisplay()
    {
        BusDisplay.LoadPicture ??= DisplayPictures.Load;
        BusDisplay.Normalize(_app.Settings.BusDisplay);
        if (BusTripBox.ItemsSource is null)
        {
            BusTripBox.ItemsSource = TripChoices;
            BusPresetList.ItemsSource = _presets;
            BusPresetList.SelectionChanged += (_, _) => UpdateOverridePreview();
            BusStaticLook.Changed += UpdateStaticPreview;
            BusStaticStyle.Changed += UpdateStaticPreview;
            BusTripLook.Changed += UpdateTripPreview;
            BusRowStyle.Changed += UpdateRowPreview;
            BusRowLook.Changed += UpdateRowPreview;
            BusCustomStyle.Changed += UpdateTripPreview;
            BusOverrideStyle.Changed += () => { UpdateOverridePreview(); SaveGallery(); };
        }
        var d = _app.Settings.BusDisplay;
        BusDisplayBox.IsChecked = d.Enabled;

        BusStaticNone.IsChecked = d.Static == StaticDisplay.None;
        BusStaticText.IsChecked = d.Static == StaticDisplay.Text;
        BusStaticPicture.IsChecked = d.Static == StaticDisplay.Picture;
        BusStaticTextBox.Text = d.StaticText;
        BusStaticLook.Color = d.StaticColor;
        BusStaticLook.LetterSize = d.StaticSize;
        BusStaticPicturePath.Text = d.StaticPicturePath;
        BusStaticStyle.Value = d.StaticStyle;

        BusTripBox.SelectedItem = TripChoices.First(c => c.Value == d.Trip);
        BusRouteFixed.IsChecked = d.RouteKind == RouteKind.Fixed;
        BusRouteRandom.IsChecked = d.RouteKind == RouteKind.Random;
        BusRouteLeft.IsChecked = d.RouteSide == RouteSide.Left;
        BusRouteRight.IsChecked = d.RouteSide == RouteSide.Right;
        BusRouteBox.Text = d.Route;
        BusTextBox.Text = d.Text;
        BusTripLook.Color = d.Color;
        BusTripLook.LetterSize = d.Size;
        BusCustomFont.IsChecked = d.CustomLook == TextLook.GameFont;
        BusCustomLed.IsChecked = d.CustomLook == TextLook.LedDots;
        BusCustomStyle.Value = d.CustomStyle;
        BusNextStopLabel.Text = d.NextStopLabel;
        BusRowFont.IsChecked = d.NextStopLook == TextLook.GameFont;
        BusRowLed.IsChecked = d.NextStopLook == TextLook.LedDots;
        BusRowLook.Color = d.NextStopColor;
        BusRowLook.LetterSize = d.NextStopSize;
        BusRowStyle.Value = d.NextStopStyle;

        _presets.Clear();
        foreach (var p in d.Presets) _presets.Add(new DisplayPreset { Name = p.Name, Path = p.Path });
        BusOverrideStyle.Value = d.OverrideStyle;
        BusApiBox.IsChecked = d.Api;
        BusApiPort.Text = d.ApiPort.ToString();

        var hasDlc = _app.Game?.TryRead(BusDisplay.GamePath) is not null;
        BusDisplayStatus.Text = !hasDlc && _app.Game is not null
            ? "The display's template wasn't found in the game's files: this needs the coaches DLC."
            : DescribeMod(BusDisplay.Mod);
        ShowBusParts();
        UpdateOverridePreview();
        UpdateApiHelp();
        if (BusList.ItemsSource is null) FilterBusList();
        StartLive();
    }

    StaticDisplay ReadStatic() =>
        BusStaticText.IsChecked == true ? StaticDisplay.Text : BusStaticPicture.IsChecked == true ? StaticDisplay.Picture : StaticDisplay.None;

    TripMode ReadTrip() => BusTripBox.SelectedItem is Choice<TripMode> c ? c.Value : TripMode.Off;

    BusDisplaySettings ReadBusDisplay()
    {
        var old = _app.Settings.BusDisplay;
        return new BusDisplaySettings
        {
            Enabled = BusDisplayBox.IsChecked == true,
            Static = ReadStatic(),
            StaticText = BusStaticTextBox.Text,
            StaticColor = BusStaticLook.Color,
            StaticSize = BusStaticLook.LetterSize,
            StaticPicturePath = BusStaticPicturePath.Text,
            StaticStyle = BusStaticStyle.Value,
            Trip = ReadTrip(),
            Route = BusRouteBox.Text,
            RouteKind = BusRouteRandom.IsChecked == true ? RouteKind.Random : RouteKind.Fixed,
            RouteSide = BusRouteRight.IsChecked == true ? RouteSide.Right : RouteSide.Left,
            Text = BusTextBox.Text,
            CustomLook = BusCustomLed.IsChecked == true ? TextLook.LedDots : TextLook.GameFont,
            Color = BusTripLook.Color,
            Size = BusTripLook.LetterSize,
            CustomStyle = BusCustomStyle.Value,
            NextStopLabel = BusNextStopLabel.Text,
            NextStopLook = BusRowFont.IsChecked == true ? TextLook.GameFont : TextLook.LedDots,
            NextStopColor = BusRowLook.Color,
            NextStopSize = BusRowLook.LetterSize,
            NextStopStyle = BusRowStyle.Value,
            Presets = _presets.Select(p => new DisplayPreset { Name = p.Name.Trim(), Path = p.Path }).ToList(),
            OverrideStyle = BusOverrideStyle.Value,
            Api = BusApiBox.IsChecked == true,
            ApiPort = int.TryParse(BusApiPort.Text, out var port) && port is > 1024 and < 65536 ? port : old.ApiPort,
            Built = old.Built,
        };
    }

    static Visibility Show(bool on) => on ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Shows the parts the static choice and the trip mode use.</summary>
    void ShowBusParts()
    {
        if (BusTripBox?.ItemsSource is null) return;
        var stat = ReadStatic();
        var trip = ReadTrip();
        var random = BusRouteRandom.IsChecked == true;

        BusStaticTextPanel.Visibility = Show(stat == StaticDisplay.Text);
        BusStaticPicturePanel.Visibility = Show(stat == StaticDisplay.Picture);

        var needsApp = trip != TripMode.Off && stat != StaticDisplay.None
            ? " With a static display, the app switches to this during a trip: it has to be running, and the first trip after starting the game keeps the static display."
            : "";
        BusTripInfo.Text = trip switch
        {
            TripMode.Off => stat == StaticDisplay.None
                ? "Nothing changes during a trip. With no static display, that's the game's own display."
                : "The static display stays on during trips too. Works without the app.",
            TripMode.GameDefault => "The destination as the game shows it, in the game's language." + needsApp,
            TripMode.GameEnglish => "The game's own display, with the destination in English whatever the game's language. Needs the app running.",
            TripMode.CustomText => (BusCustomLed.IsChecked == true
                                       ? "Your text drawn as LED dots during a trip, with {destination} filled in. Needs the app running, and shows from the second trip after starting the game."
                                       : "Your text in the game's font, baked into the mod (Apply and restart to change it); the game fills in {destination}.") +
                                   (random ? " The random route number needs the app running; it changes for each trip." : "") + needsApp,
            TripMode.NextStop => "Live, always in English: the destination large on top, the next stop below, over the whole display. " +
                                 "On the last leg, when the next stop is the destination, it's one row. Needs the app running.",
            _ => "",
        };

        BusCustomPanel.Visibility = Show(trip == TripMode.CustomText);
        BusNextStopPanel.Visibility = Show(trip == TripMode.NextStop);
        var customLed = BusCustomLed.IsChecked == true;
        BusCustomFontPanel.Visibility = Show(!customLed);
        BusCustomLedPanel.Visibility = Show(customLed);
        var rowLed = BusRowFont.IsChecked != true;
        BusRowFontPanel.Visibility = Show(!rowLed);
        BusRowLedPanel.Visibility = Show(rowLed);
        BusRouteBox.IsEnabled = !random;

        UpdateStaticPreview();
        UpdateTripPreview();
        UpdateRowPreview();
    }

    void BusStatic_Changed(object sender, RoutedEventArgs e) => ShowBusParts();

    void BusTrip_Changed(object sender, SelectionChangedEventArgs e) => ShowBusParts();

    void BusTripLook_Changed(object sender, RoutedEventArgs e) => ShowBusParts();

    void BusDisplay_Changed(object sender, RoutedEventArgs e)
    {
        if (sender == BusRouteFixed || sender == BusRouteRandom) ShowBusParts();
        else if (sender == BusStaticTextBox) UpdateStaticPreview();
        else UpdateTripPreview();
    }

    // ---------- previews ----------

    /// <summary>The static text, or the static picture as the display draws it.</summary>
    void UpdateStaticPreview()
    {
        if (BusTripBox?.ItemsSource is null) return;
        switch (ReadStatic())
        {
            case StaticDisplay.Text:
                try
                {
                    BusStaticTextPreview.Show(BusDisplay.StaticContent(BusStaticTextBox.Text), BusStaticLook.Color, BusStaticLook.LetterSize,
                        "Roughly as it looks (the game's font differs). It doesn't follow the trip, so {destination} is left out.");
                }
                catch (FormatException ex)
                {
                    BusStaticTextPreview.Show("", BusStaticLook.Color, BusStaticLook.LetterSize, "", ex.Message);
                }
                break;
            case StaticDisplay.Picture:
                ShowPicturePreview(BusStaticPicturePreview, BusStaticPicturePath.Text, BusStaticStyle.Value, "Choose or paste a picture to see it here.");
                break;
        }
    }

    /// <summary>The trip text with a sample destination and route number, in the game's font or as LED dots.</summary>
    void UpdateTripPreview()
    {
        if (BusTripBox?.ItemsSource is null || ReadTrip() != TripMode.CustomText) return;
        var d = ReadBusDisplay();
        var about = (BusDisplay.ShowsGameDestination(d)
                        ? "{destination} is the trip's destination (\"Klagenfurt\" here)."
                        : "No {destination}: the text is the same on every trip.") +
                    (d.RouteKind == RouteKind.Random ? " The route number (472 here) changes for each trip." : "");
        string content;
        try
        {
            content = BusDisplay.TripText(d, BusDisplay.RouteFor(d, "472"), "Klagenfurt");
        }
        catch (FormatException ex)
        {
            BusTripTextPreview.Show("", d.Color, d.Size, "", ex.Message);
            BusCustomLedPreview.Show(null, "Preview", ex.Message);
            return;
        }
        if (d.CustomLook == TextLook.GameFont)
        {
            BusTripTextPreview.Show(content, d.Color, d.Size, "Roughly as it looks (the game's font differs). " + about);
            return;
        }
        var style = BusDisplay.RowStyle(d.CustomStyle);
        BusCustomLedPreview.Show(SignRender.Render(DisplayPictures.TextSign(content, null, style.Width, style.Height), style),
            "Preview (a sample)", $"On a {style.Width} × {style.Height} LED sign that fills the display. " + about);
    }

    /// <summary>Sample next-stop rows, in the game's font or as LED dots over the whole display.</summary>
    void UpdateRowPreview()
    {
        if (BusTripBox?.ItemsSource is null || ReadTrip() != TripMode.NextStop) return;
        var label = BusNextStopLabel.Text.Trim();
        if (BusRowFont.IsChecked == true)
        {
            BusRowTextPreview.ShowRows("Venice", (label + " Verona").Trim(), BusRowLook.Color, BusRowLook.LetterSize,
                "A sample: a coach trip to Venice, next stop Verona, roughly as the game's font draws it. On the last leg it's one larger row.");
            return;
        }
        var rows = BusDisplay.RowStyle(BusRowStyle.Value);
        var sign = DisplayPictures.TextSign("Venice", (label + " Verona").Trim(), rows.Width, rows.Height);
        BusRowPreview.Show(SignRender.Render(sign, rows), "Preview (a sample)",
            $"A coach trip to Venice, next stop Verona, on a {rows.Width} × {rows.Height} LED sign that fills the display.");
    }

    /// <summary>The selected override picture as the display will draw it.</summary>
    void UpdateOverridePreview()
    {
        if (BusTripBox?.ItemsSource is null) return;
        if (BusPresetList.SelectedItem is DisplayPreset p)
        {
            ShowPicturePreview(BusOverridePreview, p.Path, BusOverrideStyle.Value, "");
            BusSendTarget.Text = $"\"{p.Name}\"";
        }
        else
        {
            BusOverridePreview.Show(null, "Preview", _presets.Count == 0 ? "Add or paste a picture above." : "Select a picture above.");
            BusSendTarget.Text = _presets.Count == 0 ? "" : "Select a picture above.";
        }
    }

    void ShowPicturePreview(SignPreview preview, string path, SignStyle style, string empty)
    {
        if (path.Length == 0) { preview.Show(null, "Preview", empty); return; }
        try
        {
            var picture = Picture(path);
            preview.Show(SignRender.Render(picture, style), "Preview (as the display draws it)", SignRender.SizeHint(picture, style));
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException or ArgumentException or InvalidOperationException)
        {
            preview.Show(null, "Preview: can't read that picture", ex.Message);
        }
    }

    SignBitmap Picture(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("That picture isn't there any more: " + path);
        if (_busPicture?.Path != path) _busPicture = (path, DisplayPictures.Load(path));
        return _busPicture!.Value.Picture;
    }

    // ---------- static picture ----------

    void BusStaticPictureBrowse_Click(object sender, RoutedEventArgs e)
    {
        if (PickPictures(multiple: false) is [var file]) SetStaticPicture(file);
    }

    void BusStaticPicturePaste_Click(object sender, RoutedEventArgs e)
    {
        if (Pasted() is { } picture) SetStaticPicture(DisplayPictures.SavePasted(picture));
    }

    void SetStaticPicture(string file)
    {
        BusStaticPicturePath.Text = file;
        UpdateStaticPreview();
        _app.Status("Press Apply (and restart the game) to bake it into the mod.");
    }

    /// <summary>The clipboard's picture, or null (with a status saying why).</summary>
    SignBitmap? Pasted()
    {
        try
        {
            if (DisplayPictures.FromClipboard() is { } picture) return picture;
            _app.Status("There's no picture on the clipboard: copy an image (or a picture file) first.");
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException or ArgumentException or System.Runtime.InteropServices.ExternalException)
        {
            _app.Status("Couldn't read the clipboard's picture: " + ex.Message);
        }
        return null;
    }

    string[] PickPictures(bool multiple)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Choose a sign picture",
            Filter = "Pictures (*.png;*.bmp;*.jpg;*.jpeg;*.gif)|*.png;*.bmp;*.jpg;*.jpeg;*.gif|All files (*.*)|*.*",
            Multiselect = multiple,
        };
        return dialog.ShowDialog(this) == true ? dialog.FileNames : [];
    }

    // ---------- override: pictures, Send, Wash ----------

    void AddPreset(string file, string? nickname = null)
    {
        var name = nickname ?? Path.GetFileNameWithoutExtension(file);
        var unique = name;
        for (var n = 2; _presets.Any(p => p.Name.Equals(unique, StringComparison.OrdinalIgnoreCase)); n++) unique = $"{name} {n}";
        var preset = new DisplayPreset { Name = unique, Path = file };
        _presets.Add(preset);
        BusPresetList.SelectedItem = preset;
        SaveGallery();
    }

    /// <summary>
    /// The override pictures, their nicknames and their look are saved as you edit them, so they're
    /// there when the app opens again. They're built into the mod at the next Apply.
    /// </summary>
    void SaveGallery()
    {
        if (_loading) return;
        var s = _app.Settings.BusDisplay;
        s.Presets = _presets.Select(p => new DisplayPreset { Name = p.Name.Trim(), Path = p.Path }).ToList();
        s.OverrideStyle = BusOverrideStyle.Value;
        try { _app.Settings.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { AppDirs.Log("settings.json: " + ex.Message); }
    }

    void BusPresetName_Changed(object sender, TextChangedEventArgs e)
    {
        SaveGallery();
        if (BusPresetList.SelectedItem is DisplayPreset p) BusSendTarget.Text = $"\"{p.Name}\"";
    }

    void BusPresetAdd_Click(object sender, RoutedEventArgs e)
    {
        var files = PickPictures(multiple: true);
        if (files.Length == 0) return;
        foreach (var file in files) AddPreset(file);
        _app.Status("Added. Give each a nickname, then Apply (and restart the game) to build them into the mod.");
    }

    void BusPresetPaste_Click(object sender, RoutedEventArgs e)
    {
        if (Pasted() is not { } picture) return;
        AddPreset(DisplayPictures.SavePasted(picture), "pasted");
        _app.Status("Pasted. Give it a nickname; Apply (and restart the game) builds it into the mod.");
    }

    void BusPresetItem_Focused(object sender, System.Windows.Input.KeyboardFocusChangedEventArgs e)
    {
        if (sender is ListBoxItem { IsSelected: false } item) item.IsSelected = true;
    }

    void BusPresetRemove_Click(object sender, RoutedEventArgs e)
    {
        if (BusPresetList.SelectedItem is not DisplayPreset p) return;
        _presets.Remove(p);
        SaveGallery();
        UpdateOverridePreview();
    }

    /// <summary>
    /// Puts the selected picture on the display until Wash: the copy built into the mod when it's
    /// there and drawn the same way, otherwise a fresh copy in a picture slot.
    /// </summary>
    void BusSend_Click(object sender, RoutedEventArgs e)
    {
        if (BusPresetList.SelectedItem is not DisplayPreset p) { _app.Status("Select a picture to send first."); return; }
        if (Live() is not { } live) return;
        Run(() => live.ShowPreset(p, BusOverrideStyle.Value));
    }

    void BusLiveClear_Click(object sender, RoutedEventArgs e)
    {
        if (_live is null) { _app.Status("Nothing to wash off."); return; }
        _live.Clear();
        _app.Status("Washed off: back to the static display and the display during a trip.");
    }

    /// <summary>The live engine, once the mod is applied.</summary>
    LiveDisplay? Live()
    {
        if (_live is { Wanted: true }) return _live;
        _app.Status("Turn on Use my own destination display and Apply (then restart the game once) first.");
        return null;
    }

    // ---------- live settings ----------

    void BusLive_Changed(object sender, RoutedEventArgs e) => SaveLiveSettings();

    void BusLiveText_Changed(object sender, TextChangedEventArgs e)
    {
        if (!_loading) SaveLiveSettings();
        if (sender == BusNextStopLabel) UpdateRowPreview();
    }

    /// <summary>The next-stop label and the API take effect at once: saved without rebuilding the mod.</summary>
    void SaveLiveSettings()
    {
        if (_loading || BusApiBox is null) return;
        var now = ReadBusDisplay();
        var s = _app.Settings.BusDisplay;
        (s.NextStopLabel, s.Api, s.ApiPort) = (now.NextStopLabel, now.Api, now.ApiPort);
        try { _app.Settings.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { AppDirs.Log("settings.json: " + ex.Message); }
        StartLive();
        _live?.SettingsChanged();
        UpdateApiHelp();
    }

    void UpdateApiHelp()
    {
        var port = _app.Settings.BusDisplay.ApiPort;
        BusApiInfo.Text = $"Only programs on this PC can reach it. One of your pictures: POST http://127.0.0.1:{port}/display/preset/{{nickname}}. " +
                          "Any picture: POST /display/image with the picture as the body (optional ?led=FFCC00&size=160x24&look=dots). " +
                          "Text: POST /display/text (a second line is the smaller row). Wash: DELETE /display. State: GET /status. " +
                          "A ready-made example in Python: examples\\display_api.py, in the app's folder.";
    }

    /// <summary>Starts or stops the live engine and the API to match the applied settings.</summary>
    void StartLive()
    {
        var s = _app.Settings.BusDisplay;
        if (_live is null && BusDisplay.UsesLiveSlot(s))
        {
            _live = new LiveDisplay(_app);
            _live.StatusChanged += status => Dispatcher.BeginInvoke(() => BusLiveStatus.Text = status);
        }
        BusLiveStatus.Text = _live is { Wanted: true } ? _live.Status : "Off: turn on Use my own destination display and Apply.";

        var wantApi = s.Api && _live is { Wanted: true };
        if (_api is not null && (!wantApi || _api.Port != s.ApiPort))
        {
            _api.Dispose();
            _api = null;
        }
        if (wantApi && _api is null)
        {
            try { _api = new DisplayApi(_live!, () => _app.Settings.BusDisplay, s.ApiPort); }
            catch (System.Net.Sockets.SocketException ex)
            {
                _app.Status($"Port {s.ApiPort} is in use by another program: pick another port. ({ex.Message})");
            }
        }
    }

    void StopLive()
    {
        _api?.Dispose();
        _live?.Dispose();
    }

    // Destination pictures are on hold (no pictures planned for now).
    // void BusDestFolder_Click(object sender, RoutedEventArgs e)
    // {
    //     Directory.CreateDirectory(BusDisplay.DestinationDir);
    //     Process.Start(new ProcessStartInfo(BusDisplay.DestinationDir) { UseShellExecute = true });
    // }

    // ---------- text ----------

    void InsertDestination_Click(object sender, RoutedEventArgs e)
    {
        var at = BusTextBox.CaretIndex;
        BusTextBox.Text = BusTextBox.Text.Insert(at, BusDisplay.DestinationToken);
        BusTextBox.CaretIndex = at + BusDisplay.DestinationToken.Length;
        BusTextBox.Focus();
    }

    void ApplyBusDisplay_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        var d = ReadBusDisplay();
        BusDisplay.Check(d); // reports what won't work before anything is written
        if (d.Enabled && _app.Game?.TryRead(BusDisplay.GamePath) is null)
            throw new InvalidOperationException("The display's template isn't in the game's files: the destination display needs the coaches DLC.");
        _app.Settings.BusDisplay = d;
        var said = _app.ApplyMods();
        // Pictures drawn while driving (override pictures, LED text) go into slots in the mod's own folder.
        var mod = _app.Mine(BusDisplay.Mod);
        var files = new LiveFiles(_app.Paths.ModDir, mod);
        if (d.Enabled && files.Exists && !File.Exists(Path.Combine(files.Dir, "material", "ui", LiveFiles.Folder, LiveFiles.Name(0) + ".mat"))) files.Create();
        if (d.Enabled && Path.GetDirectoryName(_app.Paths.ModDir) is { } documents && GameLog.LoadedFile(documents, mod.FileName) == false)
            said += $" The game last loaded an older copy (or none): check \"{mod.DisplayName}\" is on in the Mod Manager. It's one folder now, {mod.FileName}.";
        StartLive();
        _live?.SettingsChanged();
        return said;
    });

    // ---------- saved texts (for the trip display's text) ----------

    CancellationTokenSource? _busSearch;

    void BusListFilter_Changed(object sender, TextChangedEventArgs e) => FilterBusList();

    /// <summary>Searches the list file in the background: it may hold millions of lines.</summary>
    async void FilterBusList()
    {
        _busSearch?.Cancel();
        var cancel = _busSearch = new CancellationTokenSource();
        var find = BusListFilter.Text.Trim();
        try
        {
            var (shown, total) = await Task.Run(() =>
            {
                var found = new List<string>();
                var count = 0;
                if (!File.Exists(BusListPath)) return (found, 0);
                using var reader = new StreamReader(BusListPath, BusDisplay.ListEncoding);
                foreach (var (route, text) in BusDisplay.ReadList(reader))
                {
                    if ((count & 0xFFF) == 0) cancel.Token.ThrowIfCancellationRequested();
                    var line = BusDisplay.ListLine(route, text);
                    if (find.Length > 0 && !line.Contains(find, StringComparison.CurrentCultureIgnoreCase)) continue;
                    count++;
                    if (found.Count < BusListShown) found.Add(line);
                }
                return (found, count);
            }, cancel.Token);
            BusList.ItemsSource = shown;
            BusListInfo.Text = !File.Exists(BusListPath) ? "No saved texts yet."
                : total > shown.Count ? $"{total:N0} match(es); showing the first {shown.Count:N0}. Type to narrow it down."
                : $"{total:N0} text(s).";
        }
        catch (OperationCanceledException)
        {
        }
        catch (IOException ex)
        {
            BusListInfo.Text = "Couldn't read the list: " + ex.Message;
        }
    }

    void UseBusLine(string line)
    {
        var (route, text) = BusDisplay.ReadList(new StringReader(line)).FirstOrDefault();
        BusRouteBox.Text = route ?? "";
        BusTextBox.Text = text ?? "";
        if (!string.IsNullOrEmpty(route)) BusRouteFixed.IsChecked = true;
        BusDisplayBox.IsChecked = true;
        _app.Status("Picked \"" + line + "\". Press Apply to put it on the display.");
    }

    void BusList_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => BusUseSelected_Click(sender, e);

    void BusUseSelected_Click(object sender, RoutedEventArgs e)
    {
        if (BusList.SelectedItem is string line) UseBusLine(line);
    }

    /// <summary>One line at random from the whole list (or from the matches), read in one pass.</summary>
    async void BusRandom_Click(object sender, RoutedEventArgs e)
    {
        if (!File.Exists(BusListPath)) return;
        var find = BusListFilter.Text.Trim();
        var picked = await Task.Run(() =>
        {
            string? choice = null;
            var seen = 0;
            using var reader = new StreamReader(BusListPath, BusDisplay.ListEncoding);
            foreach (var (route, text) in BusDisplay.ReadList(reader))
            {
                var line = BusDisplay.ListLine(route, text);
                if (find.Length > 0 && !line.Contains(find, StringComparison.CurrentCultureIgnoreCase)) continue;
                if (Random.Shared.Next(++seen) == 0) choice = line; // reservoir sampling
            }
            return choice;
        });
        if (picked is not null) UseBusLine(picked);
    }

    void BusSaveCurrent_Click(object sender, RoutedEventArgs e)
    {
        var route = BusRouteRandom.IsChecked == true ? "" : BusRouteBox.Text.Trim();
        var text = BusTextBox.Text.Trim();
        if (text.Length == 0 && route.Length == 0) return;
        try
        {
            Directory.CreateDirectory(AppDirs.Settings);
            File.AppendAllText(BusListPath, BusDisplay.ListLine(route, text) + Environment.NewLine, BusDisplay.ListEncoding);
            _app.Status("Saved to the list.");
            FilterBusList();
        }
        catch (IOException ex)
        {
            _app.Status("Couldn't save to the list: " + ex.Message);
        }
    }

    void BusImport_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Import display texts (one per line: \"route | text\" or \"text\")",
            Filter = "Text files (*.txt;*.csv)|*.txt;*.csv|All files (*.*)|*.*",
        };
        if (dialog.ShowDialog(this) != true) return;
        Run(() =>
        {
            Directory.CreateDirectory(AppDirs.Settings);
            var added = 0;
            using (var reader = new StreamReader(dialog.FileName, detectEncodingFromByteOrderMarks: true))
            using (var writer = new StreamWriter(BusListPath, append: true, BusDisplay.ListEncoding))
            {
                foreach (var (route, text) in BusDisplay.ReadList(reader))
                {
                    writer.WriteLine(BusDisplay.ListLine(route, text));
                    added++;
                }
            }
            return $"Imported {added:N0} text(s) into the list.";
        });
        FilterBusList();
    }

    void BusOpenList_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(AppDirs.Settings);
        if (!File.Exists(BusListPath))
            File.WriteAllText(BusListPath, "# One display text per line: \"route | text\" or just \"text\". {destination} = the trip's destination." +
                                           Environment.NewLine, BusDisplay.ListEncoding);
        Process.Start(new ProcessStartInfo(BusListPath) { UseShellExecute = true });
    }
}
