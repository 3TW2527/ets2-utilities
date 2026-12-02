using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Ets2u.Core;
using Ets2u.Core.Telemetry;

namespace Ets2u.App;

/// <summary>
/// The Driving alerts page's on-screen panel, holding either or both of:
/// - The GreenRoad-style traffic light: green, yellow and red lamps in a row, green on the left. An event
///   shows on its lamp (flashing, steady or not at all, as set) while it's on and for a while after it.
///   Between events one lamp stays lit, steady, for how the recent driving has gone: the safety score of the
///   last 30, 60 or 120 game minutes of driving (<see cref="DriveStatus"/>).
/// - The Openmatics-style icons: high revs, speeding, idling and hard braking, lit red
///   (<see cref="OpenmaticsPanel"/>), with a beep.
/// Click-through; hidden while the game is paused or closed, and in a vehicle where neither is on.
/// </summary>
public partial class AlertPanelOverlay : Window
{
    static readonly Brush GreenOn = Frozen(0x2E, 0xC4, 0x5B), YellowOn = Frozen(0xF2, 0xB7, 0x05), RedOn = Frozen(0xE0, 0x3A, 0x2F);
    static readonly Brush GreenOff = Frozen(0x2E, 0xC4, 0x5B, 0x38), YellowOff = Frozen(0xF2, 0xB7, 0x05, 0x38), RedOff = Frozen(0xE0, 0x3A, 0x2F, 0x38);
    static readonly Brush IconLit = Frozen(0xFF, 0x1A, 0x14), IconDark = Frozen(0x3A, 0x3D, 0x44);
    /// <summary>While an icon is lit, the "while lit" beep repeats this often.</summary>
    static readonly TimeSpan BeepEvery = TimeSpan.FromSeconds(1);

    readonly TelemetryHub _hub;
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(50) };
    readonly SoundPlayer _beep = new(new MemoryStream(Tone(2400, 0.12)));
    AppSettings _settings;
    (AlertLevel? Level, bool On)? _shownLight;
    OpenmaticsLights? _shownIcons;
    OpenmaticsLights _heard;
    DateTime _lastBeep;

    public AlertPanelOverlay(AppSettings settings, TelemetryHub hub)
    {
        InitializeComponent();
        _settings = settings;
        _hub = hub;
        _beep.Load();
        SourceInitialized += (_, _) => OverlayWindow.MakeClickThrough(this);
        SizeChanged += (_, _) => Place();
        _timer.Tick += (_, _) => Tick();
        Closed += (_, _) =>
        {
            _timer.Stop();
            _beep.Dispose();
        };
        Apply(settings);
        _timer.Start();
    }

    /// <summary>Whether the panel has anything to show in some vehicle.</summary>
    public static bool Wanted(AppSettings s) => ((s.CoachAlerts || s.TruckAlerts) && s.TrafficLight) || s.Openmatics.Wanted;

    public void Apply(AppSettings settings)
    {
        _settings = settings;
        Scale.ScaleX = Scale.ScaleY = Math.Clamp(settings.TrafficLightScale, 0.6, 3);
        Place();
    }

    static SolidColorBrush Frozen(byte r, byte g, byte b, byte a = 0xFF)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    void Place()
    {
        var screenW = SystemParameters.PrimaryScreenWidth;
        var screenH = SystemParameters.PrimaryScreenHeight;
        const double margin = 24;
        var w = ActualWidth;
        var h = ActualHeight;
        (Left, Top) = _settings.TrafficLightCorner switch
        {
            OverlayCorner.TopLeft => (margin, margin),
            OverlayCorner.TopRight => (screenW - w - margin, margin),
            OverlayCorner.BottomLeft => (margin, screenH - h - margin * 4),
            OverlayCorner.BottomRight => (screenW - w - margin, screenH - h - margin * 4),
            _ => ((screenW - w) / 2, margin),
        };
    }

    void Tick()
    {
        var (frame, coach) = _hub.Current;
        var light = frame is not null && (coach ? _settings.CoachAlerts : _settings.TruckAlerts) && _settings.TrafficLight;
        var icons = _hub.Openmatics;
        if (!light && icons is null)
        {
            if (IsVisible) Hide();
            _shownLight = null;
            _shownIcons = null;
            _heard = default;
            return;
        }
        Toggle(LightPart, light);
        Toggle(IconPart, icons is not null);
        Toggle(Divider, light && icons is not null);
        if (light) TickLight();
        else _shownLight = null;
        if (icons is { } lights) TickIcons(lights);
        else
        {
            _shownIcons = null;
            _heard = default;
        }
        if (!IsVisible) Show();
    }

    static void Toggle(UIElement part, bool on)
    {
        var v = on ? Visibility.Visible : Visibility.Collapsed;
        if (part.Visibility != v) part.Visibility = v;
    }

    void TickLight()
    {
        var now = DateTime.UtcNow;
        var hold = TimeSpan.FromSeconds(Math.Clamp(_settings.TrafficLightHoldSeconds, 0, 60));
        var alerts = _hub.Alerts.Where(a => AlertLight.Showing(a.Ended, now, hold)).ToList();
        var light = AlertLight.Show(alerts.Select(a => a.Level).ToList(), _hub.Recent, _settings.TrafficLightEvents);
        // A flash starts lit, from the latest event, so each new one is seen at once.
        var flashHalf = TimeSpan.FromMilliseconds(Math.Clamp(_settings.TrafficLightFlashMs, 60, 2000));
        var on = !light.Flashing || (long)((now - alerts.Max(a => a.Started)) / flashHalf) % 2 == 0;
        if (_shownLight == (light.Level, on)) return;
        // Only on a change, so a steady light redraws nothing. Null is green.
        GreenLamp.Fill = on && light.Level is null ? GreenOn : GreenOff;
        YellowLamp.Fill = on && light.Level == AlertLevel.Yellow ? YellowOn : YellowOff;
        RedLamp.Fill = on && light.Level == AlertLevel.Red ? RedOn : RedOff;
        _shownLight = (light.Level, on);
    }

    void TickIcons(OpenmaticsLights lights)
    {
        if (_shownIcons != lights)
        {
            Set(RevsIcon, lights.Revs);
            Set(SpeedIcon, lights.Speeding);
            Set(IdleIcon, lights.Idling);
            Set(BrakeIcon, lights.Braking);
            _shownIcons = lights;
        }
        var now = DateTime.UtcNow;
        var beep = _settings.Openmatics.Beep switch
        {
            OpenmaticsBeep.NewLight => lights.NewSince(_heard),
            OpenmaticsBeep.WhileLit => lights.Any && (lights.NewSince(_heard) || now - _lastBeep >= BeepEvery),
            _ => false,
        };
        _heard = lights;
        if (!beep) return;
        _lastBeep = now;
        try { _beep.Play(); }
        catch (Exception ex) when (ex is InvalidOperationException or IOException) { AppDirs.Log("Alert panel beep: " + ex.Message); }
    }

    static void Set(Shape icon, bool on)
    {
        var fill = on ? IconLit : IconDark;
        if (icon.Fill != fill) icon.Fill = fill;
    }

    /// <summary>A short sine beep as a 16-bit mono WAV, faded in and out so it doesn't click.</summary>
    static byte[] Tone(double hz, double seconds)
    {
        const int rate = 22050;
        var samples = (int)(rate * seconds);
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write("RIFF"u8);
        w.Write(36 + samples * 2);
        w.Write("WAVEfmt "u8);
        w.Write(16);
        w.Write((short)1);
        w.Write((short)1);
        w.Write(rate);
        w.Write(rate * 2);
        w.Write((short)2);
        w.Write((short)16);
        w.Write("data"u8);
        w.Write(samples * 2);
        var fade = rate * 0.01;
        for (var i = 0; i < samples; i++)
        {
            var envelope = Math.Min(1, Math.Min(i / fade, (samples - i) / fade));
            w.Write((short)(Math.Sin(2 * Math.PI * hz * i / rate) * envelope * 0.35 * short.MaxValue));
        }
        w.Flush();
        return ms.ToArray();
    }
}
