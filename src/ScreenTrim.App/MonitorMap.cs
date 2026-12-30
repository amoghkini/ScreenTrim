using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ScreenTrim.App.Widgets;
using ScreenTrim.Core;

namespace ScreenTrim.App;

/// <summary>The monitors drawn as they are arranged in Windows, with wallpaper and reserved strips.</summary>
internal sealed class MonitorMap : Canvas
{
    private IReadOnlyList<MonitorDevice> _monitors = [];
    private AppSettings _settings = new();
    private readonly Dictionary<string, Brush> _wallpapers = [];

    public event Action<MonitorDevice>? Chosen;
    public event Action<MonitorDevice, ContextMenu>? MenuRequested;

    public MonitorMap()
    {
        Background = Brushes.Transparent;
        SizeChanged += (_, _) => Draw();
    }

    public void Show(IReadOnlyList<MonitorDevice> monitors, AppSettings settings)
    {
        (_monitors, _settings) = (monitors, settings);
        _wallpapers.Clear();
        foreach (var monitor in monitors) _wallpapers[monitor.Id] = Wallpapers.For(monitor.Id);
        Draw();
    }

    private void Draw()
    {
        Children.Clear();
        var places = MapLayout.Fit(_monitors.Select(m => m.Bounds).ToList(), ActualWidth, ActualHeight);
        for (var i = 0; i < places.Count; i++)
        {
            var tile = Tile(_monitors[i], i + 1, places[i]);
            SetLeft(tile, places[i].X);
            SetTop(tile, places[i].Y);
            Children.Add(tile);
        }
    }

    private Button Tile(MonitorDevice monitor, int number, MapRect place)
    {
        const double gap = 6;
        var width = Math.Max(0, place.Width - gap);
        var height = Math.Max(0, place.Height - gap);
        var saved = _settings.Monitors.GetValueOrDefault(monitor.Id);

        var picture = new Grid { Width = width, Height = height, Background = _wallpapers[monitor.Id], ClipToBounds = true };
        if (saved is not null) AddStrips(picture, saved, width, height);

        var state = saved is null || saved.Margins.IsEmpty ? "No strip" : saved.Enabled ? "Strip on" : "Strip off";
        picture.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(190, 0, 0, 0)),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 6, 10, 6),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Foreground = Brushes.White,
                TextAlignment = TextAlignment.Center,
                Text = $"{number}. {monitor.Name}{(monitor.IsPrimary ? " ★" : "")}\n" +
                       $"{monitor.Bounds.Width} × {monitor.Bounds.Height} · {state}",
            },
        });

        var button = new Button
        {
            Content = picture,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(2),
            Cursor = Cursors.Hand,
            ToolTip = "Click to change settings, right-click for more",
            ContextMenu = new ContextMenu(),
        };
        button.Click += (_, _) => Chosen?.Invoke(monitor);
        button.ContextMenuOpening += (_, _) => MenuRequested?.Invoke(monitor, button.ContextMenu);
        return button;
    }

    private static void AddStrips(Grid picture, MonitorSettings saved, double width, double height)
    {
        var fill = StripView.Colors.GetValueOrDefault(saved.Color, StripView.Colors["Black"]).Back;
        fill.A = saved.Enabled ? (byte)235 : (byte)90;
        foreach (var edge in Enum.GetValues<ScreenEdge>())
        {
            var share = saved.Margins[edge] / 100;
            if (share <= 0) continue;
            var sideways = edge is ScreenEdge.Left or ScreenEdge.Right;
            picture.Children.Add(new Border
            {
                Background = new SolidColorBrush(fill),
                BorderBrush = Brushes.OrangeRed,
                BorderThickness = new Thickness(1),
                Width = sideways ? width * share : width,
                Height = sideways ? height : height * share,
                HorizontalAlignment = edge == ScreenEdge.Right ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                VerticalAlignment = edge == ScreenEdge.Bottom ? VerticalAlignment.Bottom : VerticalAlignment.Top,
            });
        }
    }
}
