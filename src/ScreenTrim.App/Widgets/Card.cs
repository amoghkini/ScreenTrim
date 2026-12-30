using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ScreenTrim.App.Widgets;

/// <summary>
/// One item on the strip: a caption, a large value and a detail line, one below the other.
/// Sizes are design units; the strip scales cards to its thickness.
/// </summary>
internal sealed class Card : Border
{
    public const double DesignHeight = 100;
    private static readonly FontFamily Icons = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    private readonly TextBlock _caption = Text(11, 0.6);
    private readonly Grid _bar = new() { Height = 3, Width = 64, Margin = new Thickness(0, 5, 0, 0), Visibility = Visibility.Collapsed };
    private readonly Rectangle _fill = new() { RadiusX = 1.5, RadiusY = 1.5, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };

    public TextBlock Value { get; } = Text(28);
    public TextBlock Detail { get; } = Text(12, 0.65);
    public StackPanel Buttons { get; } = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };

    public Card(Color ink, double width, string icon = "", string caption = "")
    {
        Width = width;
        Height = DesignHeight;
        CornerRadius = new CornerRadius(14);
        Background = Tint(ink, 16);
        BorderBrush = Tint(ink, 22);
        BorderThickness = new Thickness(1);
        Padding = new Thickness(10, 0, 10, 0);

        var header = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        if (icon.Length > 0)
        {
            var glyph = Text(11);
            glyph.FontFamily = Icons;
            glyph.Text = icon;
            glyph.Margin = new Thickness(0, 0, 5, 0);
            glyph.Foreground = Accent;
            header.Children.Add(glyph);
        }
        _caption.FontWeight = FontWeights.SemiBold;
        _caption.MaxWidth = width - 40;
        header.Children.Add(_caption);
        Caption = caption;

        Value.FontWeight = FontWeight.FromOpenTypeWeight(350);
        _bar.Children.Add(new Rectangle { Fill = Tint(ink, 40), RadiusX = 1.5, RadiusY = 1.5 });
        _fill.Fill = Accent;
        _bar.Children.Add(_fill);

        // Captioned cards fill from the top, so that captions and values line up from card to card.
        var captioned = icon.Length > 0 || caption.Length > 0;
        var column = new StackPanel { VerticalAlignment = captioned ? VerticalAlignment.Top : VerticalAlignment.Center };
        if (captioned)
        {
            column.Margin = new Thickness(0, 10, 0, 0);
            Value.Height = 36;
        }
        if (captioned) column.Children.Add(header);
        column.Children.Add(Value);
        column.Children.Add(Detail);
        column.Children.Add(_bar);
        column.Children.Add(Buttons);
        Child = column;
        Detail.Visibility = Visibility.Collapsed;
    }

    public static Brush Accent { get; } = Frozen(Color.FromRgb(0xFF, 0x7A, 0x1A));

    public string Caption
    {
        set => _caption.Text = value.ToUpperInvariant();
    }

    public void Show(string value, string detail = "")
    {
        Value.Text = value;
        Detail.Text = detail;
        Detail.Visibility = detail.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>A level from 0 to 1 under the value.</summary>
    public void Level(double share)
    {
        _bar.Visibility = Visibility.Visible;
        _fill.Width = _bar.Width * Math.Clamp(share, 0, 1);
    }

    public void NoLevel() => _bar.Visibility = Visibility.Collapsed;

    public static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    public static SolidColorBrush Tint(Color color, byte alpha) => Frozen(Color.FromArgb(alpha, color.R, color.G, color.B));

    public static TextBlock Text(double size, double opacity = 1) => new()
    {
        FontSize = size,
        Opacity = opacity,
        HorizontalAlignment = HorizontalAlignment.Center,
        TextAlignment = TextAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };

    /// <summary>A round button holding an icon (a Segoe MDL2 code point) or a short word.</summary>
    public static Border Button(string label, Action click, string tip)
    {
        var icon = label.Length == 1 && label[0] >= '\uE000';
        var text = Text(icon ? 12 : 11);
        text.Text = label;
        text.VerticalAlignment = VerticalAlignment.Center;
        if (icon) text.FontFamily = Icons;
        var button = new Border
        {
            Child = text,
            MinWidth = 26,
            Height = 24,
            Padding = new Thickness(5, 0, 5, 0),
            Margin = new Thickness(2, 3, 2, 0),
            CornerRadius = new CornerRadius(12),
            Cursor = Cursors.Hand,
            ToolTip = tip,
            Background = Frozen(Color.FromArgb(48, 128, 128, 128)),
        };
        button.MouseEnter += (_, _) => { button.Background = Accent; TextElement.SetForeground(button, Brushes.Black); };
        button.MouseLeave += (_, _) =>
        {
            button.Background = Frozen(Color.FromArgb(48, 128, 128, 128));
            button.ClearValue(TextElement.ForegroundProperty);
        };
        button.MouseLeftButtonUp += (_, _) => click();
        return button;
    }
}
