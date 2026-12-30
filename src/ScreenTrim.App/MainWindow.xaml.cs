using System.Windows;
using System.Windows.Controls;
using ScreenTrim.Core;

namespace ScreenTrim.App;

public partial class MainWindow : Window
{
    private readonly AppSettings _settings;
    private readonly Action _save;
    private readonly Updater _updater;
    private readonly Action _restartToUpdate;
    private readonly Dictionary<ScreenEdge, Slider> _sliders = [];
    private readonly MonitorMap _map = new();
    private IReadOnlyList<MonitorDevice> _monitors = [];
    private MonitorDevice? _selected; // null while the map is shown

    internal MainWindow(AppSettings settings, Action save, Updater updater, Action restartToUpdate)
    {
        InitializeComponent();
        (_settings, _save, _updater, _restartToUpdate) = (settings, save, updater, restartToUpdate);
        Title = $"ScreenTrim ({updater.Version})";
        // Only an installed copy has a stable path to start and can update itself.
        StartWithWindows.IsEnabled = updater.IsSupported;
        StartWithWindows.IsChecked = AutoStart.IsEnabled;
        updater.Changed += ShowUpdateState;
        Closed += (_, _) => updater.Changed -= ShowUpdateState;
        ShowUpdateState();

        foreach (var edge in new[] { ScreenEdge.Top, ScreenEdge.Bottom, ScreenEdge.Left, ScreenEdge.Right })
            Edges.Children.Add(EdgeRow(edge));
        ContentChoice.ItemsSource = StripContent.All.Keys;
        ColorChoice.ItemsSource = new[] { "Black", "White" };

        MapHost.Children.Add(_map);
        _map.Chosen += Open;
        _map.MenuRequested += FillMenu;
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

    /// <summary>Re-reads the connected monitors and redraws whichever page is shown.</summary>
    internal void Reload()
    {
        _monitors = Monitors.All();
        _map.Show(_monitors, _settings);

        if (_selected is null) return;
        var current = _monitors.FirstOrDefault(m => m.Id == _selected.Id);
        if (current is null) ShowMap(); // unplugged
        else Open(current);
    }

    private void ShowMap()
    {
        _selected = null;
        DetailPage.Visibility = Visibility.Collapsed;
        MapPage.Visibility = Visibility.Visible;
    }

    private MonitorSettings SettingsFor(MonitorDevice monitor) =>
        _settings.Monitors.GetValueOrDefault(monitor.Id) ?? new MonitorSettings(new MonitorMargins());

    private void Open(MonitorDevice monitor)
    {
        _selected = monitor;
        var saved = SettingsFor(monitor);
        foreach (var (edge, slider) in _sliders) slider.Value = saved.Margins[edge];
        Enabled.IsChecked = saved.Enabled;
        ColorChoice.SelectedItem = saved.Color == "White" ? "White" : "Black";
        ContentChoice.SelectedItem = StripContent.All.ContainsKey(saved.Content) ? saved.Content : "Blank";
        MoveTaskbar.IsChecked = saved.MoveTaskbar;
        BlockMouse.IsChecked = saved.BlockMouse;
        Heading.Text = monitor.Name;
        Details.Text = $"{monitor.Bounds.Width} × {monitor.Bounds.Height}{(monitor.IsPrimary ? ", primary" : "")}, " +
                       $"usable area {monitor.WorkArea.Width} × {monitor.WorkArea.Height}";
        MapPage.Visibility = Visibility.Collapsed;
        DetailPage.Visibility = Visibility.Visible;
    }

    private void FillMenu(MonitorDevice monitor, ContextMenu menu)
    {
        menu.Items.Clear();
        var saved = _settings.Monitors.GetValueOrDefault(monitor.Id);

        var copy = new MenuItem { Header = "Copy settings from" };
        foreach (var other in _monitors.Where(m => m.Id != monitor.Id))
        {
            if (!_settings.Monitors.TryGetValue(other.Id, out var source)) continue;
            var number = _monitors.ToList().IndexOf(other) + 1;
            var item = new MenuItem { Header = $"{number}. {other.Name.Replace("_", "__")}" };
            item.Click += (_, _) => Store(monitor, source);
            copy.Items.Add(item);
        }
        copy.IsEnabled = copy.Items.Count > 0;
        menu.Items.Add(copy);

        var toggle = new MenuItem { Header = saved?.Enabled == false ? "Turn strip on" : "Turn strip off" };
        toggle.IsEnabled = saved is not null;
        toggle.Click += (_, _) => Store(monitor, saved! with { Enabled = !saved.Enabled });
        menu.Items.Add(toggle);
    }

    private void Store(MonitorDevice monitor, MonitorSettings settings)
    {
        _settings.Monitors[monitor.Id] = settings;
        _save();
    }

    private void OnBack(object sender, RoutedEventArgs e) => ShowMap();

    private void OnApply(object sender, RoutedEventArgs e)
    {
        if (_selected is not { } monitor) return;
        var margins = new MonitorMargins(
            _sliders[ScreenEdge.Left].Value, _sliders[ScreenEdge.Top].Value,
            _sliders[ScreenEdge.Right].Value, _sliders[ScreenEdge.Bottom].Value).Normalized();

        if (margins.IsEmpty)
        {
            _settings.Monitors.Remove(monitor.Id);
            _save();
        }
        else Store(monitor, new MonitorSettings(margins, (string)ContentChoice.SelectedItem,
            MoveTaskbar.IsChecked == true, BlockMouse.IsChecked == true, Enabled.IsChecked == true,
            (string)ColorChoice.SelectedItem));
    }

    private void ShowUpdateState()
    {
        UpdateButton.Content = _updater.ReadyVersion is null ? "Check for updates" : "Restart to update";
        UpdateButton.IsEnabled = _updater.IsSupported && !_updater.IsBusy;
        UpdateStatus.Text = _updater.IsSupported
            ? _updater.Status
            : "Install ScreenTrim with Setup.exe to get updates and start with Windows.";
    }

    private async void OnUpdate(object sender, RoutedEventArgs e)
    {
        if (_updater.ReadyVersion is null) await _updater.CheckAndDownloadAsync();
        else _restartToUpdate();
    }

    private void OnStartWithWindows(object sender, RoutedEventArgs e) =>
        AutoStart.Set(StartWithWindows.IsChecked == true);

    private void OnClear(object sender, RoutedEventArgs e)
    {
        if (_selected is not { } monitor) return;
        _settings.Monitors.Remove(monitor.Id);
        _save();
    }
}
