using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Ets2u.Core.Features;

namespace Ets2u.App;

/// <summary>The Speed limiter page: a limit for trucks and one for coaches, from presets or typed in km/h or mph.</summary>
public partial class MainWindow
{
    sealed record LimiterPreset(string Label, LimiterSpeed? Speed);

    static readonly LimiterPreset[] LimiterPresets =
    [
        .. SpeedLimiter.KmhPresets.Select(v => new LimiterPreset($"{v:0} km/h", new LimiterSpeed(v, SpeedUnit.Kmh))),
        .. SpeedLimiter.MphPresets.Select(v => new LimiterPreset($"{v:0} mph ({v * LimiterSpeed.KmhPerMph:0.#} km/h)", new LimiterSpeed(v, SpeedUnit.Mph))),
        new LimiterPreset("Custom", null),
    ];

    static readonly KeyValuePair<SpeedUnit, string>[] UnitNames = [new(SpeedUnit.Kmh, "km/h"), new(SpeedUnit.Mph, "mph")];

    bool _showingLimiter;

    (CheckBox On, ComboBox Preset, TextBox Value, ComboBox Unit, TextBlock Kmh) LimiterRow(bool coach) => coach
        ? (LimiterCoachBox, LimiterCoachPreset, LimiterCoachValue, LimiterCoachUnit, LimiterCoachKmh)
        : (LimiterTruckBox, LimiterTruckPreset, LimiterTruckValue, LimiterTruckUnit, LimiterTruckKmh);

    void RefreshLimiter()
    {
        var s = _app.Settings.SpeedLimiter;
        _showingLimiter = true;
        foreach (var coach in new[] { false, true })
        {
            var row = LimiterRow(coach);
            row.Preset.ItemsSource ??= LimiterPresets;
            row.Preset.DisplayMemberPath = nameof(LimiterPreset.Label);
            if (row.Unit.ItemsSource is null)
            {
                row.Unit.ItemsSource = UnitNames;
                row.Unit.DisplayMemberPath = "Value";
                row.Unit.SelectedValuePath = "Key";
            }
            row.On.IsChecked = coach ? s.CoachEnabled : s.TruckEnabled;
            ShowLimiterSpeed(coach, coach ? s.Coach : s.Truck);
        }
        _showingLimiter = false;
        LimiterStatus.Text = DescribeMod(SpeedLimiter.Mod);
    }

    void ShowLimiterSpeed(bool coach, LimiterSpeed speed)
    {
        var row = LimiterRow(coach);
        row.Value.Text = speed.Value.ToString("0.#", CultureInfo.InvariantCulture);
        row.Unit.SelectedValue = speed.Unit;
        ShowLimiterKmh(coach);
    }

    /// <summary>The km/h the game will get, and the preset that matches what's typed (else Custom).</summary>
    void ShowLimiterKmh(bool coach)
    {
        var row = LimiterRow(coach);
        var speed = ReadLimiterOrNull(coach);
        row.Kmh.Text = speed is null ? "Enter a number" : speed.Unit == SpeedUnit.Mph ? $"= {speed.Kmh:0.#} km/h" : "";
        var was = _showingLimiter;
        _showingLimiter = true;
        row.Preset.SelectedItem = LimiterPresets.FirstOrDefault(p => p.Speed == speed) ?? LimiterPresets[^1];
        _showingLimiter = was;
    }

    LimiterSpeed? ReadLimiterOrNull(bool coach)
    {
        var row = LimiterRow(coach);
        return double.TryParse(row.Value.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
            ? new LimiterSpeed(v, row.Unit.SelectedValue is SpeedUnit u ? u : SpeedUnit.Kmh)
            : null;
    }

    LimiterSpeed ReadLimiter(bool coach)
    {
        var name = coach ? "Coaches" : "Trucks";
        return (ReadLimiterOrNull(coach) ?? throw new FormatException($"{name}: enter a speed, such as 100.")).Validated(name);
    }

    void LimiterPreset_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_showingLimiter || !IsLoaded) return;
        var coach = sender == LimiterCoachPreset;
        if (((ComboBox)sender).SelectedItem is LimiterPreset { Speed: { } speed })
        {
            _showingLimiter = true;
            ShowLimiterSpeed(coach, speed);
            _showingLimiter = false;
            LimiterRow(coach).On.IsChecked = true;
        }
    }

    void LimiterValue_Changed(object sender, RoutedEventArgs e)
    {
        if (_showingLimiter || !IsLoaded) return;
        ShowLimiterKmh(sender == LimiterCoachValue || sender == LimiterCoachUnit);
    }

    void ApplyLimiter_Click(object sender, RoutedEventArgs e) => Run(() =>
    {
        var s = _app.Settings.SpeedLimiter;
        var truckOn = LimiterTruckBox.IsChecked == true;
        var coachOn = LimiterCoachBox.IsChecked == true;
        // An unticked vehicle keeps its number for next time, if it can be read.
        var truck = truckOn ? ReadLimiter(coach: false) : ReadLimiterOrNull(false) is { } t && t.Kmh is >= 30 and <= 250 ? t : s.Truck;
        var coach = coachOn ? ReadLimiter(coach: true) : ReadLimiterOrNull(true) is { } c && c.Kmh is >= 30 and <= 250 ? c : s.Coach;
        (s.TruckEnabled, s.Truck, s.CoachEnabled, s.Coach) = (truckOn, truck, coachOn, coach);
        var result = _app.ApplyMods();
        return (truckOn ? $"Trucks: {truck.Text}. " : "") + (coachOn ? $"Coaches: {coach.Text}. " : "") + result;
    });
}
