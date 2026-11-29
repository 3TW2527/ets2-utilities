using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Ets2u.Core.Display;
using Ets2u.Core.Features;

namespace Ets2u.App;

/// <summary>A label column and a control, as the destination display page lays out its settings.</summary>
static class DisplayRows
{
    public const double LabelWidth = 110;

    public static Grid Row(string label, UIElement control, string? info = null)
    {
        var grid = new Grid { Margin = new Thickness(0, 3, 0, 3) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(LabelWidth) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(control, 1);
        grid.Children.Add(control);
        if (info is not null)
        {
            var tip = new InfoTip { Text = info };
            Grid.SetColumn(tip, 2);
            tip.HorizontalAlignment = HorizontalAlignment.Left;
            grid.Children.Add(tip);
        }
        return grid;
    }
}

/// <summary>How a picture becomes the sign: LED dots or plain pixels, one LED colour, sign size, keeping its shape.</summary>
public sealed class SignStyleBox : StackPanel
{
    sealed record LookChoice(SignLook Value, string Label)
    {
        public override string ToString() => Label;
    }

    static readonly LookChoice[] Looks = [new(SignLook.LedDots, "LED dots"), new(SignLook.Plain, "Plain pixels")];

    readonly ComboBox _look = new() { Width = 200, ItemsSource = Looks, SelectedIndex = 0 };
    readonly TextBox _led = new() { Width = 80 };
    readonly TextBox _size = new() { Width = 80 };
    readonly CheckBox _keep = new() { Content = "Keep the sign's shape (black either side)", IsChecked = true };
    readonly Grid _keepRow;
    bool _setting;

    /// <summary>Any setting changed.</summary>
    public event Action? Changed;

    readonly InfoTip _sizeTip = new() { HorizontalAlignment = HorizontalAlignment.Left };

    /// <summary>What "Sign size" means when it's left empty.</summary>
    public string EmptySize
    {
        get => _emptySize;
        set
        {
            _emptySize = value;
            _sizeTip.Text = $"LEDs across x down, e.g. 160x24. Signs up to 160 × 32 show every LED; bigger ones are scaled down. Empty: {value}.";
        }
    }

    string _emptySize = "";

    readonly Grid _lookRow;

    /// <summary>Off for text drawn as LEDs: that's always LED dots.</summary>
    public bool ShowLook
    {
        get => _lookRow.Visibility == Visibility.Visible;
        set => _lookRow.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Off for the LED signs: each has its own size.</summary>
    public bool ShowSize
    {
        get => _sizeRow.Visibility == Visibility.Visible;
        set => _sizeRow.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    readonly Grid _sizeRow;

    public bool ShowKeepShape
    {
        get => _keepRow.Visibility == Visibility.Visible;
        set => _keepRow.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    public SignStyleBox()
    {
        var led = new StackPanel { Orientation = Orientation.Horizontal };
        led.Children.Add(_led);
        foreach (var (name, hex) in new[] { ("Amber", "FFCC00"), ("Green", "C6FF00"), ("White", "F0F0F0"), ("Picture's colours", "") })
        {
            var button = new Button { Content = name, Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(name == "Amber" ? 8 : 4, 0, 0, 0) };
            button.Click += (_, _) => _led.Text = hex;
            led.Children.Add(button);
        }
        _lookRow = DisplayRows.Row("Look", _look,
            "LED dots draws each LED round with a gap, like a real sign (the mod then removes the game's own dot pattern). Plain pixels keeps them square.");
        Children.Add(_lookRow);
        Children.Add(DisplayRows.Row("LED colour", led, "Hex like FFCC00: every lit LED in that colour (a one-colour sign such as a 1-bit BMP lights its bright pixels). Empty: each LED keeps its picture's colour."));
        _sizeRow = DisplayRows.Row("Sign size", _size);
        Grid.SetColumn(_sizeTip, 2);
        _sizeRow.Children.Add(_sizeTip);
        Children.Add(_sizeRow);
        EmptySize = "the picture's own size";
        _keepRow = DisplayRows.Row("", _keep);
        Children.Add(_keepRow);

        _look.SelectionChanged += (_, _) => Raise();
        _led.TextChanged += (_, _) => Raise();
        _size.TextChanged += (_, _) => Raise();
        _keep.Click += (_, _) => Raise();
    }

    void Raise()
    {
        if (!_setting) Changed?.Invoke();
    }

    public SignStyle Value
    {
        get
        {
            var style = new SignStyle
            {
                Look = _look.SelectedItem is LookChoice l ? l.Value : SignLook.LedDots,
                LedColor = SignRender.ParseColor(_led.Text) is { } led ? $"{led & 0xFFFFFF:X6}" : "",
                KeepShape = _keep.IsChecked == true,
            };
            try
            {
                if (_size.Text.Trim().Length > 0) (style.Width, style.Height) = PanelMarkup.ParseSize(_size.Text);
            }
            catch (FormatException) { }
            return style;
        }
        set
        {
            _setting = true;
            _look.SelectedItem = Looks.First(c => c.Value == value.Look);
            _led.Text = value.LedColor;
            _size.Text = value.Width > 0 ? $"{value.Width}x{value.Height}" : "";
            _keep.IsChecked = value.KeepShape;
            _setting = false;
        }
    }
}

/// <summary>A text's LED colour and letter size.</summary>
public sealed class TextLookBox : StackPanel
{
    readonly ComboBox _color = new() { Width = 120, ItemsSource = Enum.GetValues<DisplayColor>(), SelectedIndex = 0 };
    readonly Slider _size = new() { Minimum = 0.4, Maximum = 1.2, Width = 220, TickFrequency = 0.05, IsSnapToTickEnabled = true, Value = 1 };
    bool _setting;

    public event Action? Changed;

    public TextLookBox()
    {
        Children.Add(DisplayRows.Row("Colour", _color));
        Children.Add(DisplayRows.Row("Letter size", _size, "1 is the game's letter size; smaller fits longer text on the display."));
        _color.SelectionChanged += (_, _) => Raise();
        _size.ValueChanged += (_, _) => Raise();
    }

    void Raise()
    {
        if (!_setting) Changed?.Invoke();
    }

    public DisplayColor Color
    {
        get => _color.SelectedItem is DisplayColor c ? c : DisplayColor.Amber;
        set { _setting = true; _color.SelectedItem = value; _setting = false; }
    }

    public double LetterSize
    {
        get => Math.Round(_size.Value, 2);
        set { _setting = true; _size.Value = value; _setting = false; }
    }
}

/// <summary>A display-shaped preview with a caption and an info tip: a picture as the display draws it.</summary>
public sealed class SignPreview : StackPanel
{
    readonly TextBlock _caption = new() { Text = "Preview", Foreground = Ui.Brush(0x5A, 0x5A, 0x5A), VerticalAlignment = VerticalAlignment.Center };
    readonly InfoTip _info = new();
    readonly Image _image = new() { Stretch = Stretch.Fill };
    readonly Border _frame;

    /// <summary>
    /// Shows a picture at its own shape (an LED sign: 4 screen pixels per LED), not stretched to the game
    /// display's 6 : 1 window.
    /// </summary>
    public bool Natural { get; set; }

    public SignPreview()
    {
        Margin = new Thickness(0, 6, 0, 0);
        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
        head.Children.Add(_caption);
        head.Children.Add(_info);
        Children.Add(head);
        RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.HighQuality);
        _frame = new Border
        {
            Background = Ui.Brush(0x12, 0x13, 0x16), BorderBrush = Ui.Brush(0x4A, 0x4E, 0x58), BorderThickness = new Thickness(3),
            CornerRadius = new CornerRadius(3), Width = 518, Height = 91, HorizontalAlignment = HorizontalAlignment.Left, Child = _image,
        };
        Children.Add(_frame);
    }

    public void Show(SignBitmap? texture, string caption, string info)
    {
        _image.Source = texture is null ? null : DisplayPictures.ToSource(texture);
        if (Natural && texture is not null)
        {
            (_frame.Width, _frame.Height) = (texture.Width + 6, texture.Height + 6);
            _image.Stretch = Stretch.Uniform;
        }
        _caption.Text = caption;
        _info.Text = info;
    }
}

/// <summary>A display-shaped preview of a line of text, roughly as the game draws it.</summary>
public sealed class TextPreview : StackPanel
{
    readonly TextBlock _text = new()
    {
        FontFamily = new FontFamily("Consolas"), FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.NoWrap,
    };
    readonly InfoTip _info = new();
    readonly TextBlock _error = new() { Foreground = Ui.Brush(0xB0, 0x30, 0x30), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };

    public TextPreview()
    {
        Margin = new Thickness(0, 6, 0, 0);
        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
        head.Children.Add(new TextBlock { Text = "Preview", Foreground = Ui.Brush(0x5A, 0x5A, 0x5A), VerticalAlignment = VerticalAlignment.Center });
        head.Children.Add(_info);
        Children.Add(head);
        Children.Add(new Border
        {
            Background = Ui.Brush(0x12, 0x13, 0x16), BorderBrush = Ui.Brush(0x4A, 0x4E, 0x58), BorderThickness = new Thickness(3),
            CornerRadius = new CornerRadius(3), Width = 512, Height = 85, HorizontalAlignment = HorizontalAlignment.Left, ClipToBounds = true,
            Child = _text,
        });
        Children.Add(_error);
    }

    /// <summary>
    /// Two rows as the game's font draws the trip rows: the destination large and bold, the next
    /// stop smaller (or the destination alone, larger).
    /// </summary>
    public void ShowRows(string top, string? bottom, DisplayColor color, double size, string info)
    {
        Show("", color, size, info);
        // DisplayDirector.TextRows scales the base font by 2.6 / 1.6 (two rows) or 3.4 (one); the template's own is 5.
        _text.Inlines.Clear();
        _text.TextAlignment = TextAlignment.Center;
        _text.Inlines.Add(new System.Windows.Documents.Run(top) { FontSize = 46 * size * (bottom is null ? 3.4 : 2.6) / 5 });
        if (bottom is null) return;
        _text.Inlines.Add(new System.Windows.Documents.LineBreak());
        _text.Inlines.Add(new System.Windows.Documents.Run(bottom) { FontSize = 46 * size * 1.6 / 5, FontWeight = FontWeights.Normal });
    }

    /// <summary>Shows <paramref name="text"/>, or <paramref name="error"/> under an empty display.</summary>
    public void Show(string text, DisplayColor color, double size, string info, string? error = null)
    {
        _text.Inlines.Clear();
        _text.Text = error is null ? text : "";
        var abgr = Convert.ToUInt32(BusDisplay.ColorValue(color), 16);
        _text.Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb((byte)abgr, (byte)(abgr >> 8), (byte)(abgr >> 16)));
        // The game's letters are 5 x 5.5 times its base font on a 512 x 85 panel: roughly 46 px tall.
        _text.FontSize = 46 * size;
        _info.Text = info;
        _error.Text = error ?? "";
        _error.Visibility = error is null ? Visibility.Collapsed : Visibility.Visible;
    }
}
