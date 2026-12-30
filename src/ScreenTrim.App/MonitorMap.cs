using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ScreenTrim.App.Widgets;
using ScreenTrim.Core;

namespace ScreenTrim.App;

/// <summary>The monitors drawn as they are arranged in Windows, with wallpaper and reserved strips.</summary>
internal sealed class MonitorMap : Canvas
{
    private IReadOnlyList<MonitorDevice> _monitors = [];
    private AppSettings _settings = new();
    private IReadOnlyDictionary<string, MonitorSettings> _drafts = new Dictionary<string, MonitorSettings>();
    private string? _selected;
    private readonly Dictionary<string, Brush> _wallpapers = [];

    public event Action<MonitorDevice>? Chosen;
    public event Action<MonitorDevice, ContextMenu>? MenuRequested;

    public MonitorMap()
    {
        Background = Brushes.Transparent;
        SizeChanged += (_, _) => Draw();
    }

    public void Show(IReadOnlyList<MonitorDevice> monitors, AppSettings settings,
        IReadOnlyDictionary<string, MonitorSettings> drafts, string selected)
    {
        // Wallpapers are read again only when the monitors change, not on every edit.
        if (!ReferenceEquals(monitors, _monitors)) _wallpapers.Clear();
        (_monitors, _settings, _drafts, _selected) = (monitors, settings, drafts, selected);
        Draw();
    }

    public Brush WallpaperFor(string monitorId)
    {
        if (!_wallpapers.TryGetValue(monitorId, out var brush))
            _wallpapers[monitorId] = brush = Wallpapers.For(monitorId);
        return brush;
    }

    private void Draw()
    {
        // Keyboard focus would be lost with the old tiles, so give it to the new one.
        var hadFocus = IsKeyboardFocusWithin;
        Children.Clear();
        var places = MapLayout.Fit(_monitors.Select(m => m.Bounds).ToList(), ActualWidth, ActualHeight);
        for (var i = 0; i < places.Count; i++)
        {
            var tile = Tile(_monitors[i], i + 1, places[i]);
            SetLeft(tile, places[i].X + 3);
            SetTop(tile, places[i].Y + 3);
            Children.Add(tile);
            if (hadFocus && _monitors[i].Id == _selected) tile.Loaded += (s, _) => ((Button)s).Focus();
        }
    }

    private Button Tile(MonitorDevice monitor, int number, MapRect place)
    {
        const double gap = 6, ring = 3;
        var width = Math.Max(0, place.Width - gap - ring * 2);
        var height = Math.Max(0, place.Height - gap - ring * 2);
        var draft = _drafts.GetValueOrDefault(monitor.Id);
        var shown = draft ?? _settings.Monitors.GetValueOrDefault(monitor.Id);

        var picture = new Grid
        {
            Width = width,
            Height = height,
            Background = WallpaperFor(monitor.Id),
            Clip = new RectangleGeometry(new Rect(0, 0, width, height), 6, 6),
        };
        if (shown is not null)
            foreach (var strip in Strips(shown, width, height)) picture.Children.Add(strip);

        var state = draft is not null ? "Not applied"
            : shown is null || shown.Margins.IsEmpty ? "No strip"
            : shown.Enabled ? "Trimmed" : "Strip off";
        var label = new StackPanel();
        label.Children.Add(new TextBlock
        {
            Text = $"{number}  {monitor.Name}",
            FontWeight = FontWeights.SemiBold,
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        label.Children.Add(new TextBlock { Text = state, FontSize = 11, Opacity = 0.8, TextAlignment = TextAlignment.Center });
        picture.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(200, 16, 17, 22)),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(10, 5, 10, 5),
            Margin = new Thickness(4),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = label,
        });
        System.Windows.Documents.TextElement.SetForeground(picture, Brushes.White);

        var frame = new Border
        {
            BorderThickness = new Thickness(ring),
            CornerRadius = new CornerRadius(9),
            Child = picture,
        };
        if (monitor.Id == _selected) frame.SetResourceReference(Border.BorderBrushProperty, "Accent");
        else frame.BorderBrush = Brushes.Transparent;

        var button = new Button
        {
            Content = frame,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            ContextMenu = new ContextMenu(),
            ToolTip = $"{monitor.Name}, {monitor.Bounds.Width} × {monitor.Bounds.Height}. Right-click to copy or clear.",
        };
        System.Windows.Automation.AutomationProperties.SetName(button, $"Display {number}, {monitor.Name}, {state}");
        button.Cursor = Cursors.Hand;
        button.Click += (_, _) => Chosen?.Invoke(monitor);
        button.ContextMenuOpening += (_, _) => MenuRequested?.Invoke(monitor, button.ContextMenu);
        return button;
    }

    /// <summary>The trimmed edges of a screen drawn at the given size.</summary>
    public static IEnumerable<UIElement> Strips(MonitorSettings saved, double width, double height)
    {
        var fill = StripView.Colors.GetValueOrDefault(saved.Color, StripView.Colors["Black"]).Back;
        fill.A = saved.Enabled ? (byte)240 : (byte)110;
        foreach (var edge in Enum.GetValues<ScreenEdge>())
        {
            var share = saved.Margins[edge] / 100;
            if (share <= 0) continue;
            var sideways = edge is ScreenEdge.Left or ScreenEdge.Right;
            var strip = new Grid
            {
                Background = new SolidColorBrush(fill),
                Width = sideways ? width * share : width,
                Height = sideways ? height : height * share,
                HorizontalAlignment = edge == ScreenEdge.Right ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                VerticalAlignment = edge == ScreenEdge.Bottom ? VerticalAlignment.Bottom : VerticalAlignment.Top,
            };
            // The cut line, on the side that faces the usable screen.
            var cut = new Line
            {
                StrokeThickness = 2,
                StrokeDashArray = [3, 2],
                Stretch = Stretch.Fill,
                X2 = sideways ? 0 : 1,
                Y2 = sideways ? 1 : 0,
                HorizontalAlignment = edge == ScreenEdge.Left ? HorizontalAlignment.Right
                    : edge == ScreenEdge.Right ? HorizontalAlignment.Left : HorizontalAlignment.Stretch,
                VerticalAlignment = edge == ScreenEdge.Top ? VerticalAlignment.Bottom
                    : edge == ScreenEdge.Bottom ? VerticalAlignment.Top : VerticalAlignment.Stretch,
            };
            cut.SetResourceReference(Shape.StrokeProperty, "Trim");
            strip.Children.Add(cut);
            yield return strip;
        }
    }
}
