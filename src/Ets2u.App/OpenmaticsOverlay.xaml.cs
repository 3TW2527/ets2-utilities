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
/// The Openmatics-style driver panel from the OMSI Volvo/Wright buses: four icons that light red while
/// the engine revs high, you're speeding, the engine has idled too long, or you brake hard
/// (<see cref="OpenmaticsPanel"/>), with a beep. Click-through; hidden while the game is paused or closed,
/// and in a vehicle it's off for.
/// </summary>
public partial class OpenmaticsOverlay : Window
{
    static readonly Brush Lit = Frozen(0xFF, 0x1A, 0x14), Dark = Frozen(0x3A, 0x3D, 0x44);
    /// <summary>While a light is on, the "while lit" beep repeats this often (the original beeps without a break).</summary>
    static readonly TimeSpan BeepEvery = TimeSpan.FromSeconds(1);

    readonly TelemetryHub _hub;
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    readonly SoundPlayer _beep = new(new MemoryStream(Tone(2400, 0.12)));
    AppSettings _settings;
    OpenmaticsLights? _shown;
    OpenmaticsLights _heard;
    DateTime _lastBeep;

    public OpenmaticsOverlay(AppSettings settings, TelemetryHub hub)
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

    public void Apply(AppSettings settings)
    {
        _settings = settings;
        Scale.ScaleX = Scale.ScaleY = Math.Clamp(settings.Openmatics.Scale, 0.6, 3);
        Place();
    }

    static SolidColorBrush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    void Place()
    {
        var screenW = SystemParameters.PrimaryScreenWidth;
        var screenH = SystemParameters.PrimaryScreenHeight;
        const double margin = 24;
        (Left, Top) = _settings.Openmatics.Corner switch
        {
            OverlayCorner.TopLeft => (margin, margin),
            OverlayCorner.TopCenter => ((screenW - ActualWidth) / 2, margin),
            OverlayCorner.TopRight => (screenW - ActualWidth - margin, margin),
            OverlayCorner.BottomLeft => (margin, screenH - ActualHeight - margin * 4),
            _ => (screenW - ActualWidth - margin, screenH - ActualHeight - margin * 4),
        };
    }

    void Tick()
    {
        if (_hub.Openmatics is not { } lights)
        {
            if (IsVisible) Hide();
            _shown = null;
            _heard = default;
            return;
        }
        if (_shown != lights)
        {
            // Only on a change, so a steady panel redraws nothing.
            Set(RevsIcon, lights.Revs);
            Set(SpeedIcon, lights.Speeding);
            Set(IdleIcon, lights.Idling);
            Set(BrakeIcon, lights.Braking);
            _shown = lights;
        }
        var now = DateTime.UtcNow;
        var beep = _settings.Openmatics.Beep switch
        {
            OpenmaticsBeep.NewLight => lights.NewSince(_heard),
            OpenmaticsBeep.WhileLit => lights.Any && (lights.NewSince(_heard) || now - _lastBeep >= BeepEvery),
            _ => false,
        };
        _heard = lights;
        if (beep)
        {
            _lastBeep = now;
            try { _beep.Play(); }
            catch (Exception ex) when (ex is InvalidOperationException or IOException) { AppDirs.Log("Openmatics beep: " + ex.Message); }
        }
        if (!IsVisible) Show();
    }

    static void Set(Shape icon, bool on)
    {
        var fill = on ? Lit : Dark;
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
