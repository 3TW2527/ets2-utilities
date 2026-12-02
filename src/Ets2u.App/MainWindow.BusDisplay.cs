using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Ets2u.Core;
using Ets2u.Core.Display;
using Ets2u.Core.Features;
using Ets2u.Core.Telemetry;

namespace Ets2u.App;

/// <summary>
/// The coach destination display page, in three tabs. Static display: one for the game's display
/// (baked into the mod) and one for each LED sign size (live). During a trip: the game's own display
/// (off, its own, your text with a route number) and the LED signs (off, the destination, your text,
/// two rows; live). Override: pictures for the LED signs, each sent to the signs of its own size, and the API.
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

    static readonly Choice<TripMode>[] TripChoices =
    [
        new(TripMode.Off, "Off (the static display stays on)"),
        new(TripMode.GameDefault, "The game's own display"),
        new(TripMode.CustomText, "The game's display with a route number (my text, with {destination})"),
    ];

    static readonly Choice<SignTripMode>[] SignTripChoices =
    [
        new(SignTripMode.Off, "Off (the static display stays on)"),
        new(SignTripMode.Destination, "The destination"),
        new(SignTripMode.CustomText, "My text, with {destination} and a route number"),
        new(SignTripMode.NextStop, "Two rows: the destination and the next stop"),
    ];

    static readonly Choice<DisplayColor>[] ColorChoices =
        Enum.GetValues<DisplayColor>().Select(c => new Choice<DisplayColor>(c, c.ToString())).ToArray();

    SignStaticBox[] SignStaticBoxes => [BusSignStatic0, BusSignStatic1, BusSignStatic2];

    SignPreview[] SignPreviews => [BusSignPreview0, BusSignPreview1, BusSignPreview2];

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
            BusSignTripBox.ItemsSource = SignTripChoices;
            BusSignColorBox.ItemsSource = ColorChoices;
            BusPresetList.ItemsSource = _presets;
            BusPresetList.SelectionChanged += (_, _) => UpdateOverridePreview();
            BusStaticLook.Changed += UpdateStaticPreview;
            BusStaticStyle.Changed += UpdateStaticPreview;
            BusTripLook.Changed += UpdateTripPreview;
            BusOverrideStyle.Changed += () => { UpdateOverridePreview(); SaveGallery(); };
            foreach (var box in SignStaticBoxes) box.Changed += () => { UpdateSignPreview(); SaveLiveSettings(); };
        }
        var d = _app.Settings.BusDisplay;
        BusDisplayBox.IsChecked = d.Enabled;
        BusModelSignsBox.IsChecked = d.ModelSigns;
        BusModelGlowBox.IsChecked = d.ModelSignGlow;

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

        BusSignTripBox.SelectedItem = SignTripChoices.First(c => c.Value == d.SignTrip);
        BusSignRouteFixed.IsChecked = d.SignRouteKind == RouteKind.Fixed;
        BusSignRouteRandom.IsChecked = d.SignRouteKind == RouteKind.Random;
        BusSignRouteLeft.IsChecked = d.SignRouteSide == RouteSide.Left;
        BusSignRouteRight.IsChecked = d.SignRouteSide == RouteSide.Right;
        BusSignRouteBox.Text = d.SignRoute;
        BusSignTextBox.Text = d.SignText;
        BusNextStopLabel.Text = d.NextStopLabel;
        BusSignColorBox.SelectedItem = ColorChoices.First(c => c.Value == d.SignColor);

        for (var i = 0; i < SignStaticBoxes.Length; i++) SignStaticBoxes[i].Value = d.SignStaticFor(i).Clone();

        _presets.Clear();
        foreach (var p in d.Presets) _presets.Add(new DisplayPreset { Name = p.Name, Path = p.Path, SizeText = PictureSize(p.Path) });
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

    SignTripMode ReadSignTrip() => BusSignTripBox.SelectedItem is Choice<SignTripMode> c ? c.Value : SignTripMode.Off;

    BusDisplaySettings ReadBusDisplay()
    {
        var old = _app.Settings.BusDisplay;
        return new BusDisplaySettings
        {
            Enabled = BusDisplayBox.IsChecked == true,
            ModelSigns = BusModelSignsBox.IsChecked == true,
            ModelSignGlow = BusModelGlowBox.IsChecked == true,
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
            Color = BusTripLook.Color,
            Size = BusTripLook.LetterSize,
            SignTrip = ReadSignTrip(),
            SignText = BusSignTextBox.Text,
            SignRoute = BusSignRouteBox.Text,
            SignRouteKind = BusSignRouteRandom.IsChecked == true ? RouteKind.Random : RouteKind.Fixed,
            SignRouteSide = BusSignRouteRight.IsChecked == true ? RouteSide.Right : RouteSide.Left,
            NextStopLabel = BusNextStopLabel.Text,
            SignColor = BusSignColorBox.SelectedItem is Choice<DisplayColor> c ? c.Value : DisplayColor.Amber,
            SignStatics = SignStaticBoxes.Select(b => b.Value).ToList(),
            Presets = _presets.Select(p => new DisplayPreset { Name = p.Name.Trim(), Path = p.Path }).ToList(),
            OverrideStyle = BusOverrideStyle.Value,
            Api = BusApiBox.IsChecked == true,
            ApiPort = int.TryParse(BusApiPort.Text, out var port) && port is > 1024 and < 65536 ? port : old.ApiPort,
        };
    }

    static Visibility Show(bool on) => on ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Shows the parts the static choice and the two trip modes use.</summary>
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
            TripMode.CustomText => "Your text in the game's font, baked into the mod (Apply and restart to change it); the game fills in {destination}." +
                                   (random ? " The random route number needs the app running; it changes for each trip." : "") + needsApp,
            _ => "",
        };
        BusCustomPanel.Visibility = Show(trip == TripMode.CustomText);
        BusRouteBox.IsEnabled = !random;

        var signs = BusModelSignsBox.IsChecked == true;
        BusPluginRow.Visibility = BusGlowRow.Visibility = Show(signs);
        var install = _app.Paths.InstallDir;
        var current = PluginInstaller.IsCurrent(install);
        BusPluginNote.Text = current
            ? "The LED signs are drawn by the app's plugin (ets2u_telemetry.dll, the same one as the speed overlay and driving alerts): installed and up to date."
            : PluginInstaller.IsInstalled(install)
                ? "The LED signs are drawn by the app's plugin (ets2u_telemetry.dll, the same one as the speed overlay and driving alerts): the game has an older copy without them. Install this one (with the game closed)."
                : "The LED signs are drawn by the app's plugin (ets2u_telemetry.dll, the same one as the speed overlay and driving alerts): not installed yet.";
        BusInstallPluginButton.Visibility = Show(!current && install is not null && PluginInstaller.FindSource() is not null);
        BusSignTripPanel.Visibility = BusSignOverridePanel.Visibility = Show(signs);
        BusSignTripOff.Visibility = BusSignOverrideOff.Visibility = Show(!signs);
        BusStaticSign0Tab.Visibility = BusStaticSign1Tab.Visibility = BusStaticSign2Tab.Visibility = Show(signs);
        var signTrip = ReadSignTrip();
        BusSignCustomPanel.Visibility = Show(signTrip == SignTripMode.CustomText);
        BusSignRowsPanel.Visibility = Show(signTrip == SignTripMode.NextStop);
        BusSignColorPanel.Visibility = Show(signTrip != SignTripMode.Off);
        BusSignRouteBox.IsEnabled = BusSignRouteRandom.IsChecked != true;

        UpdateStaticPreview();
        UpdateTripPreview();
        UpdateSignPreview();
    }

    void BusStatic_Changed(object sender, RoutedEventArgs e) => ShowBusParts();

    void BusTrip_Changed(object sender, SelectionChangedEventArgs e) => ShowBusParts();

    void BusDisplay_Changed(object sender, RoutedEventArgs e)
    {
        if (sender == BusRouteFixed || sender == BusRouteRandom || sender == BusModelSignsBox) ShowBusParts();
        else if (sender == BusStaticTextBox) UpdateStaticPreview();
        else UpdateTripPreview();
    }

    // ---------- the LED signs' trip settings: live, saved as you change them ----------

    void BusSignTrip_Changed(object sender, SelectionChangedEventArgs e)
    {
        ShowBusParts();
        SaveLiveSettings();
    }

    void BusSign_Changed(object sender, RoutedEventArgs e)
    {
        ShowBusParts();
        SaveLiveSettings();
    }

    void BusSignText_Changed(object sender, TextChangedEventArgs e)
    {
        UpdateSignPreview();
        SaveLiveSettings();
    }

    void InsertSignDestination_Click(object sender, RoutedEventArgs e)
    {
        var at = BusSignTextBox.CaretIndex;
        BusSignTextBox.Text = BusSignTextBox.Text.Insert(at, BusDisplay.DestinationToken);
        BusSignTextBox.CaretIndex = at + BusDisplay.DestinationToken.Length;
        BusSignTextBox.Focus();
    }

    // ---------- previews ----------

    /// <summary>The static text, or the static picture as the game's display draws it.</summary>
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
                ShowPicturePreview(BusStaticPicturePreview, BusStaticPicturePath.Text, BusDisplay.StaticPictureStyle(BusStaticStyle.Value),
                    "Choose or paste a picture to see it here.");
                break;
        }
    }

    /// <summary>The game's display's trip text with a sample destination and route number.</summary>
    void UpdateTripPreview()
    {
        if (BusTripBox?.ItemsSource is null || ReadTrip() != TripMode.CustomText) return;
        var d = ReadBusDisplay();
        var about = (BusDisplay.ShowsGameDestination(d)
                        ? "{destination} is the trip's destination (\"Klagenfurt\" here)."
                        : "No {destination}: the text is the same on every trip.") +
                    (d.RouteKind == RouteKind.Random ? " The route number (472 here) changes for each trip." : "");
        try
        {
            BusTripTextPreview.Show(BusDisplay.TripText(d, BusDisplay.RouteFor(d, "472"), "Klagenfurt"), d.Color, d.Size,
                "Roughly as it looks (the game's font differs). " + about);
        }
        catch (FormatException ex)
        {
            BusTripTextPreview.Show("", d.Color, d.Size, "", ex.Message);
        }
    }

    /// <summary>The LED signs' trip display on a sample trip, on every sign size (with the mode Off, each size's static display).</summary>
    void UpdateSignPreview()
    {
        if (BusSignTripBox?.ItemsSource is null || BusSignTripPanel.Visibility != Visibility.Visible) return;
        var d = ReadBusDisplay();
        var job = new JobPlaces("Venice", "venezia", "Verona", "verona");
        for (var i = 0; i < ModelSigns.Sizes.Length; i++)
        {
            var size = ModelSigns.Sizes[i];
            var caption = $"The {size.W} × {size.H} sign";
            try
            {
                var source = SignPlan.For(d, job, "472", i);
                var dots = SignPlan.Draw(source, size, out var error);
                SignPreviews[i].Show(error is null ? DisplayPictures.SignLooks(dots) : null, caption,
                    error is null ? $"Shows {source.Why}." : $"Shows nothing: {source.Why}: {error}.");
            }
            catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException or ArgumentException or FormatException)
            {
                SignPreviews[i].Show(null, caption, ex.Message);
            }
        }
    }

    /// <summary>The selected override picture on the sign of its size; Send only when there is one.</summary>
    void UpdateOverridePreview()
    {
        if (BusTripBox?.ItemsSource is null) return;
        BusSendButton.IsEnabled = false;
        if (BusPresetList.SelectedItem is not DisplayPreset p)
        {
            BusOverridePreview.Show(null, "Preview", _presets.Count == 0 ? "Add or paste a picture above." : "Select a picture above.");
            BusSendTarget.Text = _presets.Count == 0 ? "" : "Select a picture above.";
            return;
        }
        try
        {
            var picture = Picture(p.Path);
            var slot = BusDisplay.SignSlotFor(picture.Width, picture.Height);
            if (slot < 0)
            {
                BusOverridePreview.Show(null, $"Can't be sent: {picture.Width} × {picture.Height}",
                    $"No LED sign is {picture.Width} × {picture.Height}. The signs show pictures pixel for pixel: make it {BusDisplay.SignSizesText}.");
                BusSendTarget.Text = $"\"{p.Name}\" fits no sign.";
                return;
            }
            var size = ModelSigns.Sizes[slot];
            var dots = SignPlan.Draw(SignSource.FromPicture(picture, BusOverrideStyle.Value, ""), size, out _);
            BusOverridePreview.Show(DisplayPictures.SignLooks(dots), $"Preview (the {size.W} × {size.H} sign)",
                $"Goes to the {size.W} × {size.H} signs only.");
            BusSendTarget.Text = $"\"{p.Name}\" to the {size.W} × {size.H} signs";
            BusSendButton.IsEnabled = true;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException or ArgumentException or InvalidOperationException)
        {
            BusOverridePreview.Show(null, "Preview: can't read that picture", ex.Message);
            BusSendTarget.Text = "";
        }
    }

    /// <summary>"128 × 32", for the override list; empty if it can't be read.</summary>
    static string PictureSize(string path)
    {
        try
        {
            if (!File.Exists(path)) return "missing";
            using var stream = File.OpenRead(path);
            var b = System.Windows.Media.Imaging.BitmapDecoder.Create(stream, System.Windows.Media.Imaging.BitmapCreateOptions.DelayCreation,
                System.Windows.Media.Imaging.BitmapCacheOption.None).Frames[0];
            var text = $"{b.PixelWidth} × {b.PixelHeight}";
            return BusDisplay.SignSlotFor(b.PixelWidth, b.PixelHeight) < 0 ? text + " (no sign)" : text;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException or ArgumentException or UriFormatException)
        {
            return "";
        }
    }

    void ShowPicturePreview(SignPreview preview, string path, SignStyle style, string empty)
    {
        if (path.Length == 0) { preview.Show(null, "Preview", empty); return; }
        try
        {
            var picture = Picture(path);
            preview.Show(SignRender.Render(picture, style), "Preview (as the game's display draws it)", SignRender.SizeHint(picture, style));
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

    // ---------- LED signs: override pictures, Send, Wash ----------

    void AddPreset(string file, string? nickname = null)
    {
        var name = nickname ?? Path.GetFileNameWithoutExtension(file);
        var unique = name;
        for (var n = 2; _presets.Any(p => p.Name.Equals(unique, StringComparison.OrdinalIgnoreCase)); n++) unique = $"{name} {n}";
        var preset = new DisplayPreset { Name = unique, Path = file, SizeText = PictureSize(file) };
        _presets.Add(preset);
        BusPresetList.SelectedItem = preset;
        SaveGallery();
    }

    /// <summary>The override pictures, their nicknames and their look are saved as you edit them: nothing to apply.</summary>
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
        _app.Status("Added. Give each a nickname; Send puts the selected one on the LED signs of its size.");
    }

    void BusPresetPaste_Click(object sender, RoutedEventArgs e)
    {
        if (Pasted() is not { } picture) return;
        AddPreset(DisplayPictures.SavePasted(picture), "pasted");
        _app.Status("Pasted. Give it a nickname; Send puts it on the LED signs.");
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

    /// <summary>Puts the selected picture on the LED signs until Wash.</summary>
    void BusSend_Click(object sender, RoutedEventArgs e)
    {
        if (BusPresetList.SelectedItem is not DisplayPreset p) { _app.Status("Select a picture to send first."); return; }
        if (Live() is not { } live) return;
        Run(() => live.ShowPreset(p, BusOverrideStyle.Value));
    }

    void BusLiveClear_Click(object sender, RoutedEventArgs e)
    {
        if (Live() is not { } live) return;
        Run(() =>
        {
            live.Clear();
            return "Washed off: the LED signs are back to the display during a trip and the static display.";
        });
    }

    /// <summary>The live engine, once the LED signs are applied.</summary>
    LiveDisplay? Live()
    {
        if (_live is { Wanted: true } && _app.Settings.BusDisplay.ModelSigns) return _live;
        _app.Status("Turn on Add LED signs in real sign sizes and Apply (then restart the game once) first.");
        return null;
    }

    // ---------- live settings ----------

    void BusLive_Changed(object sender, RoutedEventArgs e) => SaveLiveSettings();

    void BusLiveText_Changed(object sender, TextChangedEventArgs e)
    {
        if (!_loading) SaveLiveSettings();
    }

    /// <summary>The LED signs' static displays, their trip settings and the API take effect at once: saved without rebuilding the mod.</summary>
    void SaveLiveSettings()
    {
        if (_loading || BusApiBox is null || BusSignTripBox?.ItemsSource is null) return;
        var now = ReadBusDisplay();
        var s = _app.Settings.BusDisplay;
        (s.SignTrip, s.SignText, s.SignRoute, s.SignRouteKind, s.SignRouteSide, s.NextStopLabel, s.SignColor, s.SignStatics) =
            (now.SignTrip, now.SignText, now.SignRoute, now.SignRouteKind, now.SignRouteSide, now.NextStopLabel, now.SignColor, now.SignStatics);
        (s.Api, s.ApiPort) = (now.Api, now.ApiPort);
        try { _app.Settings.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { AppDirs.Log("settings.json: " + ex.Message); }
        StartLive();
        _live?.SettingsChanged();
        UpdateApiHelp();
    }

    void UpdateApiHelp()
    {
        var port = _app.Settings.BusDisplay.ApiPort;
        BusApiInfo.Text = $"For the LED signs. Only programs on this PC can reach it. One of your pictures: POST http://127.0.0.1:{port}/display/preset/{{nickname}}. " +
                          $"Any picture: POST /display/image with the picture as the body, {BusDisplay.SignSizesText} (it goes to the signs of its size; optional ?led=FFCC00). " +
                          "Text: POST /display/text (a second line is the smaller row). Wash: DELETE /display. State: GET /status. " +
                          "A ready-made example in Python: examples\\display_api.py, in the app's folder.";
    }

    /// <summary>Starts or stops the live engine and the API to match the applied settings.</summary>
    void StartLive()
    {
        var s = _app.Settings.BusDisplay;
        if (_live is null && BusDisplay.Wanted(s))
        {
            _live = new LiveDisplay(_app);
            _live.StatusChanged += status => Dispatcher.BeginInvoke(() => BusLiveStatus.Text = status);
            _live.SignStatusChanged += status => Dispatcher.BeginInvoke(() => BusSignStatus.Text = "LED signs: " + status);
        }
        BusLiveStatus.Text = _live is { Wanted: true } && s.Enabled ? _live.Status : "Off: turn on Change the game's own destination display and Apply.";
        BusSignStatus.Text = "LED signs: " + (_live is { Wanted: true } && s.ModelSigns ? _live.SignStatus : "off until you Apply.");

        var wantApi = s.Api && s.ModelSigns && _live is { Wanted: true };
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
        if (BusDisplay.Wanted(d) && _app.Game?.TryRead(BusDisplay.GamePath) is null)
            throw new InvalidOperationException("The display's template isn't in the game's files: the destination display needs the coaches DLC.");
        _app.Settings.BusDisplay = d;
        var said = _app.ApplyMods();
        var mod = _app.Mine(BusDisplay.Mod);
        if (BusDisplay.Wanted(d) && Path.GetDirectoryName(_app.Paths.ModDir) is { } documents && GameLog.LoadedFile(documents, mod.FileName) == false)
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
