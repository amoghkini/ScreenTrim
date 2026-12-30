using System.Windows;
using System.Windows.Controls;
using ScreenTrim.App.Widgets;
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
    private StripWidgets _widgets = new(); // being edited, saved on Apply
    private StripView? _preview;
    private bool _loading;

    internal MainWindow(AppSettings settings, Action save, Updater updater, Action restartToUpdate)
    {
        InitializeComponent();
        (_settings, _save, _updater, _restartToUpdate) = (settings, save, updater, restartToUpdate);
        Title = TitleText.Text = $"ScreenTrim ({updater.Version})";
        StateChanged += (_, _) => FitMaximized();
        Loaded += (_, _) => FitMaximized();
        Closed += (_, _) => _preview?.Dispose();
        // Only an installed copy has a stable path to start and can update itself.
        StartWithWindows.IsEnabled = updater.IsSupported;
        StartWithWindows.IsChecked = AutoStart.IsEnabled;
        updater.Changed += ShowUpdateState;
        Closed += (_, _) => updater.Changed -= ShowUpdateState;
        ShowUpdateState();

        foreach (var edge in new[] { ScreenEdge.Top, ScreenEdge.Bottom, ScreenEdge.Left, ScreenEdge.Right })
            Edges.Children.Add(EdgeRow(edge));
        ColorChoice.ItemsSource = StripView.Colors.Keys;
        SizeChoice.ItemsSource = StripView.TextSizes.Keys;
        BlockMouse.Click += (_, _) => ShowClickHint();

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
        else if (DetailPage.Visibility == Visibility.Visible) Open(current);
    }

    private void ShowMap()
    {
        MapPage.Visibility = Visibility.Visible;
        _selected = null;
        _preview?.Dispose();
        Preview.Child = _preview = null;
        HelpPage.Visibility = Visibility.Collapsed;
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
        _loading = true;
        ColorChoice.SelectedItem = StripView.Colors.ContainsKey(saved.Color) ? saved.Color : "Black";
        SizeChoice.SelectedItem = StripView.TextSizes.ContainsKey(saved.TextSize) ? saved.TextSize : "Medium";
        City.Text = saved.City;
        TimeZones.Text = saved.TimeZones;
        CountdownTo.Text = saved.CountdownTo;
        _widgets = saved.EffectiveWidgets();
        MoveTaskbar.IsChecked = saved.MoveTaskbar;
        BlockMouse.IsChecked = saved.BlockMouse;
        Heading.Text = monitor.Name;
        Details.Text = $"{monitor.Bounds.Width} × {monitor.Bounds.Height}{(monitor.IsPrimary ? ", primary" : "")}, " +
                       $"usable area {monitor.WorkArea.Width} × {monitor.WorkArea.Height}";
        MapPage.Visibility = Visibility.Collapsed;
        HelpPage.Visibility = Visibility.Collapsed;
        DetailPage.Visibility = Visibility.Visible;
        _loading = false;
        ShowAreas();
    }

    /// <summary>The settings as the page shows them now.</summary>
    private MonitorSettings Edited()
    {
        var margins = new MonitorMargins(
            _sliders[ScreenEdge.Left].Value, _sliders[ScreenEdge.Top].Value,
            _sliders[ScreenEdge.Right].Value, _sliders[ScreenEdge.Bottom].Value).Normalized();
        return new MonitorSettings(margins, "Blank", MoveTaskbar.IsChecked == true, BlockMouse.IsChecked == true,
            Enabled.IsChecked == true, (string)ColorChoice.SelectedItem, _widgets.Copy(),
            (string)SizeChoice.SelectedItem, City.Text.Trim(), TimeZones.Text.Trim(), CountdownTo.Text.Trim());
    }

    /// <summary>Rebuilds the three widget lists and the preview.</summary>
    private void ShowAreas()
    {
        Areas.Children.Clear();
        Areas.Children.Add(Area("Left / top", _widgets.Left));
        Areas.Children.Add(Area("Centre", _widgets.Center));
        Areas.Children.Add(Area("Right / bottom", _widgets.Right));
        ShowClickHint();
        ShowPreview();
    }

    private StackPanel Area(string title, List<string> names)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        panel.Children.Add(new TextBlock { Text = title, Margin = new Thickness(0, 0, 0, 4) });

        var list = new ListBox { Height = 110, ItemsSource = names.ToList() };
        panel.Children.Add(list);

        var add = new Button { Content = "+ Add", Padding = new Thickness(8, 2, 8, 2), ContextMenu = new ContextMenu() };
        foreach (var group in WidgetCatalog.All.GroupBy(w => w.Group))
        {
            var menu = new MenuItem { Header = group.Key };
            foreach (var widget in group)
            {
                var item = new MenuItem { Header = widget.Name };
                item.Click += (_, _) => { names.Add(widget.Name); ShowAreas(); };
                menu.Items.Add(item);
            }
            add.ContextMenu.Items.Add(menu);
        }
        add.Click += (_, _) => { add.ContextMenu.PlacementTarget = add; add.ContextMenu.IsOpen = true; };

        Button Small(string label, string tip, Action<int> action)
        {
            var button = new Button { Content = label, ToolTip = tip, Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(4, 0, 0, 0) };
            button.Click += (_, _) =>
            {
                if (list.SelectedIndex < 0) return;
                action(list.SelectedIndex);
                ShowAreas();
            };
            return button;
        }
        void Swap(int a, int b)
        {
            if (b >= 0 && b < names.Count) (names[a], names[b]) = (names[b], names[a]);
        }

        var buttons = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        buttons.Children.Add(add);
        buttons.Children.Add(Small("↑", "Move earlier", i => Swap(i, i - 1)));
        buttons.Children.Add(Small("↓", "Move later", i => Swap(i, i + 1)));
        buttons.Children.Add(Small("✕", "Remove", names.RemoveAt));
        panel.Children.Add(buttons);
        return panel;
    }

    private void ShowClickHint() => ClickHint.Text =
        BlockMouse.IsChecked == true && _widgets.All.Any(n => WidgetCatalog.Find(n)?.NeedsClicks == true)
            ? "Some of these widgets have buttons. Untick \"Keep the mouse out of the strip\" to click them."
            : "";

    private void ShowPreview()
    {
        if (_selected is null) return;
        _preview?.Dispose();
        Preview.Child = _preview = new StripView(_selected.Id, Edited(), vertical: false);
    }

    private void OnLookChanged(object sender, RoutedEventArgs e)
    {
        if (!_loading && _selected is not null) ShowPreview();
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
        var edited = Edited();
        if (edited.Margins.IsEmpty)
        {
            _settings.Monitors.Remove(monitor.Id);
            _save();
        }
        else Store(monitor, edited);
    }

    private void ShowUpdateState()
    {
        var ready = _updater.ReadyVersion is not null;
        UpdateItem.Header = ready ? "Restart to update" : "Check for updates";
        // A dot on the closed menu, so a waiting update is not missed.
        MoreButton.Content = ready ? "⋯•" : "⋯";
        UpdateItem.IsEnabled = _updater.IsSupported && !_updater.IsBusy;
        UpdateStatus.Text = _updater.IsSupported
            ? _updater.Status
            : "Install ScreenTrim with Setup.exe to get updates and start with Windows.";
    }

    private void OnMore(object sender, RoutedEventArgs e)
    {
        var menu = MoreButton.ContextMenu;
        menu.PlacementTarget = MoreButton;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void OnExitApp(object sender, RoutedEventArgs e) => Application.Current.Shutdown();

    private void OnHelp(object sender, RoutedEventArgs e)
    {
        MapPage.Visibility = DetailPage.Visibility = Visibility.Collapsed;
        HelpPage.Visibility = Visibility.Visible;
    }

    private void OnLink(object sender, System.Windows.Navigation.RequestNavigateEventArgs e) =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });

    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximize(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    // A maximised window with its own title bar hangs over the screen edges by the frame width.
    private void FitMaximized()
    {
        var maximized = WindowState == WindowState.Maximized;
        Root.Margin = new Thickness(maximized ? 7 : 0);
        MaximizeButton.ToolTip = maximized ? "Restore" : "Maximise";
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
