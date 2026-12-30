using System.Windows;
using System.Windows.Controls;
using ScreenTrim.Core;

namespace ScreenTrim.App;

public partial class MainWindow : Window
{
    private readonly AppSettings _settings;
    private readonly Action _save;
    private readonly Dictionary<ScreenEdge, Slider> _sliders = [];
    private IReadOnlyList<MonitorDevice> _monitors = [];

    internal MainWindow(AppSettings settings, Action save)
    {
        InitializeComponent();
        (_settings, _save) = (settings, save);
        foreach (var edge in new[] { ScreenEdge.Top, ScreenEdge.Bottom, ScreenEdge.Left, ScreenEdge.Right })
            Edges.Children.Add(EdgeRow(edge));
        ContentChoice.ItemsSource = StripContent.All.Keys;
        Reload();
    }

    private DockPanel EdgeRow(ScreenEdge edge)
    {
        var slider = new Slider
        {
            Maximum = MonitorMargins.MaxPerAxis,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
        };
        var value = new TextBlock { Width = 32, TextAlignment = TextAlignment.Right, Text = "0" };
        slider.ValueChanged += (_, e) => value.Text = e.NewValue.ToString("0");
        _sliders[edge] = slider;

        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var label = new TextBlock { Text = edge.ToString(), Width = 64 };
        DockPanel.SetDock(label, Dock.Left);
        DockPanel.SetDock(value, Dock.Right);
        row.Children.Add(label);
        row.Children.Add(value);
        row.Children.Add(slider);
        return row;
    }

    private MonitorDevice? Selected =>
        MonitorList.SelectedIndex >= 0 ? _monitors[MonitorList.SelectedIndex] : null;

    /// <summary>Re-reads the connected monitors, keeping the selection.</summary>
    internal void Reload()
    {
        var selected = Selected?.Id;
        _monitors = Monitors.All();
        MonitorList.ItemsSource = _monitors.Select((m, i) =>
            $"{i + 1}. {m.Name}{(m.IsPrimary ? " (primary)" : "")}\n{m.Bounds.Width} × {m.Bounds.Height}").ToList();
        var index = _monitors.ToList().FindIndex(m => m.Id == selected);
        MonitorList.SelectedIndex = index >= 0 ? index : 0;
    }

    private void OnMonitorSelected(object sender, SelectionChangedEventArgs e)
    {
        if (Selected is not { } monitor) return;
        var saved = _settings.Monitors.GetValueOrDefault(monitor.Id) ?? new MonitorSettings(new MonitorMargins());
        foreach (var (edge, slider) in _sliders) slider.Value = saved.Margins[edge];
        ContentChoice.SelectedItem = StripContent.All.ContainsKey(saved.Content) ? saved.Content : "Black";
        MoveTaskbar.IsChecked = saved.MoveTaskbar;
        BlockMouse.IsChecked = saved.BlockMouse;
        Details.Text = $"{monitor.Name}: {monitor.Bounds.Width} × {monitor.Bounds.Height}, " +
                       $"usable area {monitor.WorkArea.Width} × {monitor.WorkArea.Height}";
    }

    private void OnApply(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } monitor) return;
        var margins = new MonitorMargins(
            _sliders[ScreenEdge.Left].Value, _sliders[ScreenEdge.Top].Value,
            _sliders[ScreenEdge.Right].Value, _sliders[ScreenEdge.Bottom].Value).Normalized();

        if (margins.IsEmpty) _settings.Monitors.Remove(monitor.Id);
        else _settings.Monitors[monitor.Id] = new MonitorSettings(margins, (string)ContentChoice.SelectedItem,
            MoveTaskbar.IsChecked == true, BlockMouse.IsChecked == true);
        _save();
    }

    private void OnClear(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } monitor) return;
        _settings.Monitors.Remove(monitor.Id);
        _save();
    }
}
