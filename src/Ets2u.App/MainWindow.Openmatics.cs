using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Ets2u.Core.Telemetry;

namespace Ets2u.App;

/// <summary>The Driving alerts page's Openmatics-style tab: its switches, beep and rules (saved by the page's Apply).</summary>
public partial class MainWindow
{
    static readonly KeyValuePair<OpenmaticsBeep, string>[] BeepNames =
    [
        new(OpenmaticsBeep.NewLight, "Once when an icon lights up"),
        new(OpenmaticsBeep.WhileLit, "Every second while one is lit"),
        new(OpenmaticsBeep.Off, "Never"),
    ];

    void RefreshOpenmatics()
    {
        var o = _app.Settings.Openmatics;
        OpenmaticsCoachBox.IsChecked = o.Coaches;
        OpenmaticsTruckBox.IsChecked = o.Trucks;
        OpenmaticsBeepBox.ItemsSource = BeepNames;
        OpenmaticsBeepBox.DisplayMemberPath = "Value";
        OpenmaticsBeepBox.SelectedValuePath = "Key";
        OpenmaticsBeepBox.SelectedValue = o.Beep;
        ShowOpenmaticsRules(o);
    }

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

    void OpenmaticsDefaults_Click(object sender, RoutedEventArgs e) => ShowOpenmaticsRules(new OpenmaticsSettings());

    /// <summary>The tab's settings, checked; throws a FormatException naming what's wrong.</summary>
    OpenmaticsSettings ReadOpenmatics() => new OpenmaticsSettings
    {
        Coaches = OpenmaticsCoachBox.IsChecked == true,
        Trucks = OpenmaticsTruckBox.IsChecked == true,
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
}
