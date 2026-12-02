using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Ets2u.Core;
using Ets2u.Core.Telemetry;

namespace Ets2u.App;

/// <summary>The Driver panel page: the Openmatics-style four-light panel's switches, place and rules.</summary>
public partial class MainWindow
{
    OpenmaticsOverlay? _openmatics;

    static readonly KeyValuePair<OpenmaticsBeep, string>[] BeepNames =
    [
        new(OpenmaticsBeep.NewLight, "Once when a light comes on"),
        new(OpenmaticsBeep.WhileLit, "Every second while one is lit (as the original)"),
        new(OpenmaticsBeep.Off, "Never"),
    ];

    void RefreshOpenmatics()
    {
        var o = _app.Settings.Openmatics;
        OpenmaticsPluginStatus.Text = DescribePlugin();
        OpenmaticsCoachBox.IsChecked = o.Coaches;
        OpenmaticsTruckBox.IsChecked = o.Trucks;
        OpenmaticsCornerBox.ItemsSource = CornerNames;
        OpenmaticsCornerBox.DisplayMemberPath = "Value";
        OpenmaticsCornerBox.SelectedValuePath = "Key";
        OpenmaticsCornerBox.SelectedValue = o.Corner;
        OpenmaticsScaleSlider.Value = o.Scale;
        OpenmaticsBeepBox.ItemsSource = BeepNames;
        OpenmaticsBeepBox.DisplayMemberPath = "Value";
        OpenmaticsBeepBox.SelectedValuePath = "Key";
        OpenmaticsBeepBox.SelectedValue = o.Beep;
        ShowOpenmaticsRules(o);
        OpenmaticsStatus.Text = DescribeOpenmatics(o);
    }

    static string DescribeOpenmatics(OpenmaticsSettings o) => (o.Coaches, o.Trucks) switch
    {
        (true, true) => "Panel on in coaches and trucks. It shows while you drive, and hides while the game is paused or closed.",
        (true, false) => "Panel on in coaches only.",
        (false, true) => "Panel on in trucks only.",
        _ => "Panel off.",
    };

    static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    void ShowOpenmaticsRules(OpenmaticsSettings o)
    {
        OmRevsBox.Text = N(o.RevsRpm);
        OmRevsThrottleBox.Text = N(o.RevsThrottle * 100);
        OmRevsOffBox.Text = N(o.RevsOffRpm);
        OmSpeedBox.Text = N(o.SpeedKmh);
        OmSpeedRoadBox.IsChecked = o.SpeedFromRoad;
        OmIdleBox.Text = N(o.IdleMinutes);
        OmIdleStoppedBox.IsChecked = o.IdleOnlyStopped;
        OmBrakeBox.Text = N(o.BrakeOn * 100);
        OmBrakeSpeedBox.Text = N(o.BrakeMinKmh);
        OmBrakeOffBox.Text = N(o.BrakeOff * 100);
    }

    static double ReadNumber(TextBox box, string name) =>
        double.TryParse(box.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
            ? v
            : throw new FormatException($"{name}: \"{box.Text}\" isn't a number.");

    void OpenmaticsDefaults_Click(object sender, RoutedEventArgs e)
    {
        var o = new OpenmaticsSettings();
        ShowOpenmaticsRules(o);
    }

    void ApplyOpenmatics_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        var s = _app.Settings;
        var o = new OpenmaticsSettings
        {
            Coaches = OpenmaticsCoachBox.IsChecked == true,
            Trucks = OpenmaticsTruckBox.IsChecked == true,
            Corner = OpenmaticsCornerBox.SelectedValue is OverlayCorner c ? c : OverlayCorner.BottomRight,
            Scale = Math.Round(OpenmaticsScaleSlider.Value, 1),
            Beep = OpenmaticsBeepBox.SelectedValue is OpenmaticsBeep b ? b : OpenmaticsBeep.NewLight,
            RevsRpm = ReadNumber(OmRevsBox, "High revs"),
            RevsThrottle = ReadNumber(OmRevsThrottleBox, "High revs throttle") / 100,
            RevsOffRpm = ReadNumber(OmRevsOffBox, "High revs, off below"),
            SpeedKmh = ReadNumber(OmSpeedBox, "Speeding"),
            SpeedFromRoad = OmSpeedRoadBox.IsChecked == true,
            IdleMinutes = ReadNumber(OmIdleBox, "Idling"),
            IdleOnlyStopped = OmIdleStoppedBox.IsChecked == true,
            BrakeOn = ReadNumber(OmBrakeBox, "Hard braking") / 100,
            BrakeMinKmh = ReadNumber(OmBrakeSpeedBox, "Hard braking speed"),
            BrakeOff = ReadNumber(OmBrakeOffBox, "Hard braking, off below") / 100,
        }.Validated();
        s.Openmatics = o;
        s.Save();
        UpdateOverlay();
        return DescribeOpenmatics(o);
    });

    void UpdateOpenmaticsOverlay()
    {
        var s = _app.Settings;
        if (s.Openmatics.Wanted)
        {
            _openmatics ??= new OpenmaticsOverlay(s, Hub);
            _openmatics.Apply(s);
        }
        else
        {
            _openmatics?.Close();
            _openmatics = null;
        }
    }
}
