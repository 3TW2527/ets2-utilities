using System.IO;
using System.Windows;
using System.Windows.Controls;
using Ets2u.Core.Display;
using Ets2u.Core.Features;

namespace Ets2u.App;

/// <summary>
/// One LED sign size's static display: nothing, a fixed text in an LED colour, or a picture of exactly
/// the sign's size (pixel for pixel), with a preview on that sign.
/// </summary>
public sealed class SignStaticBox : StackPanel
{
    readonly RadioButton _none = new() { Content = "Nothing", Margin = new Thickness(0, 0, 16, 0) };
    readonly RadioButton _text = new() { Content = "A fixed text", Margin = new Thickness(0, 0, 16, 0) };
    readonly RadioButton _picture = new() { Content = "A picture" };
    readonly TextBox _textBox = new() { Margin = new Thickness(0, 3, 0, 3), MinWidth = 300 };
    readonly ComboBox _color = new() { Width = 140, ItemsSource = Enum.GetValues<DisplayColor>() };
    readonly TextBox _path = new() { IsReadOnly = true, MinWidth = 300 };
    readonly TextBox _led = new() { Width = 80 };
    readonly StackPanel _textPanel = new();
    readonly StackPanel _picturePanel = new();
    readonly SignPreview _preview = new() { Natural = true };
    bool _setting;
    int _slot;

    /// <summary>Any setting changed.</summary>
    public event Action? Changed;

    /// <summary>Which sign size, as an index into <see cref="ModelSigns.Sizes"/>.</summary>
    public int Slot
    {
        get => _slot;
        set { _slot = value; UpdatePreview(); }
    }

    ModelSigns.Size Size => ModelSigns.Sizes[_slot];

    public SignStaticBox()
    {
        var group = "SignStatic" + Guid.NewGuid().ToString("N");
        foreach (var r in new[] { _none, _text, _picture })
        {
            r.GroupName = group;
            r.Checked += (_, _) => Raise();
        }
        var kinds = new StackPanel { Orientation = Orientation.Horizontal };
        kinds.Children.Add(_none);
        kinds.Children.Add(_text);
        kinds.Children.Add(_picture);
        Children.Add(DisplayRows.Row("Show", kinds));

        _textPanel.Children.Add(DisplayRows.Row("Text", _textBox));
        _textPanel.Children.Add(DisplayRows.Row("LED colour", _color));
        Children.Add(_textPanel);

        var file = new StackPanel { Orientation = Orientation.Horizontal };
        file.Children.Add(_path);
        var choose = new Button { Content = "Choose…", Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(8, 2, 8, 2) };
        choose.Click += (_, _) => Choose();
        var paste = new Button { Content = "Paste", Margin = new Thickness(4, 0, 0, 0), Padding = new Thickness(8, 2, 8, 2),
                                 ToolTip = "Use the picture on the clipboard. It's kept in the app's settings folder." };
        paste.Click += (_, _) => Paste();
        file.Children.Add(choose);
        file.Children.Add(paste);
        _picturePanel.Children.Add(DisplayRows.Row("Picture", file,
            "Exactly the sign's size: the sign shows it pixel for pixel, one pixel per LED."));
        var led = new StackPanel { Orientation = Orientation.Horizontal };
        led.Children.Add(_led);
        foreach (var (name, hex) in new[] { ("Amber", "FFCC00"), ("Green", "C6FF00"), ("White", "F0F0F0"), ("Picture's colours", "") })
        {
            var button = new Button { Content = name, Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(name == "Amber" ? 8 : 4, 0, 0, 0) };
            button.Click += (_, _) => _led.Text = hex;
            led.Children.Add(button);
        }
        _picturePanel.Children.Add(DisplayRows.Row("LED colour", led,
            "Hex like FFCC00: every lit pixel in that colour (for a one-colour sign such as a 1-bit BMP). Empty: the picture's own colours."));
        Children.Add(_picturePanel);
        Children.Add(_preview);

        _textBox.TextChanged += (_, _) => Raise();
        _color.SelectionChanged += (_, _) => Raise();
        _led.TextChanged += (_, _) => Raise();
        Value = new SignStatic();
    }

    void Raise()
    {
        if (_setting) return;
        Show();
        Changed?.Invoke();
    }

    public SignStatic Value
    {
        get => new()
        {
            Kind = _text.IsChecked == true ? StaticDisplay.Text : _picture.IsChecked == true ? StaticDisplay.Picture : StaticDisplay.None,
            Text = _textBox.Text,
            Color = _color.SelectedItem is DisplayColor c ? c : DisplayColor.Amber,
            PicturePath = _path.Text,
            LedColor = SignRender.ParseColor(_led.Text) is { } led ? $"{led & 0xFFFFFF:X6}" : "",
        };
        set
        {
            _setting = true;
            _none.IsChecked = value.Kind == StaticDisplay.None;
            _text.IsChecked = value.Kind == StaticDisplay.Text;
            _picture.IsChecked = value.Kind == StaticDisplay.Picture;
            _textBox.Text = value.Text;
            _color.SelectedItem = value.Color;
            _path.Text = value.PicturePath;
            _led.Text = value.LedColor;
            _setting = false;
            Show();
        }
    }

    void Show()
    {
        var kind = Value.Kind;
        _textPanel.Visibility = kind == StaticDisplay.Text ? Visibility.Visible : Visibility.Collapsed;
        _picturePanel.Visibility = kind == StaticDisplay.Picture ? Visibility.Visible : Visibility.Collapsed;
        UpdatePreview();
    }

    void UpdatePreview()
    {
        var v = Value;
        var caption = $"Preview (the {Size.W} × {Size.H} sign)";
        try
        {
            SignSource source;
            switch (v.Kind)
            {
                case StaticDisplay.Text:
                    source = SignSource.FromText(BusDisplay.StaticContent(v.Text), null, BusDisplay.Argb(v.Color), "");
                    break;
                case StaticDisplay.Picture when v.PicturePath.Length == 0:
                    _preview.Show(null, caption, $"Choose or paste a {Size.W} × {Size.H} picture.");
                    return;
                case StaticDisplay.Picture:
                    if (!File.Exists(v.PicturePath)) throw new FileNotFoundException("That picture isn't there any more: " + v.PicturePath);
                    source = SignSource.FromFile(v.PicturePath, new SignStyle { LedColor = v.LedColor }, "");
                    break;
                default:
                    _preview.Show(null, caption, "Nothing: without a trip this sign shows the LED signs' trip text with an empty destination (when that's your text), or stays dark.");
                    return;
            }
            var dots = SignPlan.Draw(source, Size, out var error);
            _preview.Show(error is null ? DisplayPictures.SignLooks(dots) : null, caption,
                error is null ? "Shows without a trip, and during one when the LED signs' trip mode is Off." : $"Can't show it: {error}.");
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException or ArgumentException or FormatException)
        {
            _preview.Show(null, caption, ex.Message);
        }
    }

    void Choose()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = $"Choose a {Size.W} × {Size.H} picture",
            Filter = "Pictures (*.png;*.bmp;*.jpg;*.jpeg;*.gif)|*.png;*.bmp;*.jpg;*.jpeg;*.gif|All files (*.*)|*.*",
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true) SetPicture(dialog.FileName);
    }

    void Paste()
    {
        try
        {
            if (DisplayPictures.FromClipboard() is { } picture) SetPicture(DisplayPictures.SavePasted(picture));
            else _preview.Show(null, "Preview", "There's no picture on the clipboard: copy an image (or a picture file) first.");
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException or ArgumentException or System.Runtime.InteropServices.ExternalException)
        {
            _preview.Show(null, "Preview", "Couldn't read the clipboard's picture: " + ex.Message);
        }
    }

    void SetPicture(string file)
    {
        _path.Text = file;
        _picture.IsChecked = true;
        Raise();
    }
}
