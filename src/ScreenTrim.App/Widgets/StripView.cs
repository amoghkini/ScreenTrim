using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using ScreenTrim.Core;

namespace ScreenTrim.App.Widgets;

/// <summary>The contents of one strip: three areas of widgets on a coloured background.</summary>
internal sealed class StripView : Grid, IDisposable
{
    public static readonly IReadOnlyDictionary<string, (Color Back, Color Text)> Colors =
        new Dictionary<string, (Color, Color)>
        {
            ["Black"] = (System.Windows.Media.Colors.Black, Color.FromRgb(0xC8, 0xC8, 0xC8)),
            ["White"] = (System.Windows.Media.Colors.White, Color.FromRgb(0x20, 0x20, 0x20)),
            ["Dark grey"] = (Color.FromRgb(0x1F, 0x1F, 0x1F), Color.FromRgb(0xE0, 0xE0, 0xE0)),
            ["Navy"] = (Color.FromRgb(0x0B, 0x1B, 0x3A), Color.FromRgb(0xDC, 0xE6, 0xFF)),
            ["Forest"] = (Color.FromRgb(0x0E, 0x2A, 0x20), Color.FromRgb(0xD5, 0xF2, 0xE3)),
            ["Plum"] = (Color.FromRgb(0x2A, 0x14, 0x35), Color.FromRgb(0xF0, 0xDF, 0xFA)),
        };

    public static readonly IReadOnlyDictionary<string, double> TextSizes =
        new Dictionary<string, double> { ["Small"] = 0.75, ["Medium"] = 1, ["Large"] = 1.4 };

    private readonly WidgetContext _context;

    public StripView(string monitorId, MonitorSettings settings, bool vertical)
    {
        _context = new WidgetContext(monitorId, settings);
        var (back, text) = Colors.GetValueOrDefault(settings.Color, Colors["Black"]);
        Background = new SolidColorBrush(back);
        TextElement.SetFontFamily(this, new FontFamily("Segoe UI Variable Display, Segoe UI"));
        // Equal-width digits, so that a ticking clock does not jitter.
        Typography.SetNumeralAlignment(this, FontNumeralAlignment.Tabular);
        TextElement.SetForeground(this, new SolidColorBrush(text));

        var scale = TextSizes.GetValueOrDefault(settings.TextSize, 1);
        var widgets = settings.EffectiveWidgets();
        var areas = new[] { widgets.Left, widgets.Center, widgets.Right };
        for (var i = 0; i < areas.Length; i++)
        {
            var area = new StackPanel
            {
                Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal,
                LayoutTransform = new ScaleTransform(scale, scale),
            };
            foreach (var info in areas[i].Select(WidgetCatalog.Find).OfType<WidgetInfo>())
                area.Children.Add(new Border { Padding = new Thickness(16, 6, 16, 6), Child = info.Create(_context) });

            // Shrinks an area that does not fit, so thin strips stay readable as far as possible.
            var box = new Viewbox
            {
                Child = area,
                StretchDirection = StretchDirection.DownOnly,
                HorizontalAlignment = vertical ? HorizontalAlignment.Center : (HorizontalAlignment)i,
                VerticalAlignment = vertical ? (VerticalAlignment)i : VerticalAlignment.Center,
            };
            if (vertical)
            {
                RowDefinitions.Add(new RowDefinition());
                SetRow(box, i);
            }
            else
            {
                ColumnDefinitions.Add(new ColumnDefinition());
                SetColumn(box, i);
            }
            Children.Add(box);
        }
    }

    public void Dispose() => _context.Dispose();
}
