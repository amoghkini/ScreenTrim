using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using ScreenTrim.App.Widgets;
using ScreenTrim.Core;

namespace ScreenTrim.App;

public partial class MainWindow : Window
{
    private readonly AppSettings _settings;
    private readonly Action _save;
    private readonly Updater _updater;
    private readonly Action _restartToUpdate;
    private readonly Func<bool> _paused;
    private readonly Action<bool> _setPaused;
    private readonly Dictionary<ScreenEdge, (Slider Slider, TextBlock Value)> _sliders = [];
    private readonly Dictionary<string, RadioButton> _swatches = [];
    /// <summary>Changes not applied yet, kept per monitor so that switching displays loses nothing.</summary>
    private readonly Dictionary<string, MonitorSettings> _drafts = [];
    private readonly MonitorMap _map = new();
    private readonly ZoneBar _zones = new();
    private readonly System.Windows.Threading.DispatcherTimer _testTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly StripEditor _editor;
    private IReadOnlyList<MonitorDevice> _monitors = [];
    private MonitorDevice? _selected;
    private string _countdownDate = "";
    private StripView? _preview;
    private bool _loading;
    private string _previewKey = "";
    /// <summary>Taken over when the box is left, so that typing does not look up each half-typed name.</summary>
    private string _previewCity = "";

    internal MainWindow(AppSettings settings, Action save, Updater updater, Action restartToUpdate,
        Func<bool> paused, Action<bool> setPaused)
    {
        InitializeComponent();
        (_settings, _save, _updater, _restartToUpdate) = (settings, save, updater, restartToUpdate);
        (_paused, _setPaused) = (paused, setPaused);
        VersionText.Text = updater.IsSupported ? $"Version {updater.Version}" : "Development build";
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
        foreach (var (name, colors) in StripView.Colors)
        {
            var swatch = new RadioButton
            {
                Style = (Style)FindResource("Swatch"),
                Background = StripView.BackgroundFor(name),
                GroupName = "Colour",
                ToolTip = name,
            };
            System.Windows.Automation.AutomationProperties.SetName(swatch, name);
            swatch.Checked += OnEdited;
            Swatches.Children.Add(_swatches[name] = swatch);
        }
        City.LostFocus += (_, _) => { _previewCity = City.Text.Trim(); Edited(); };
        _editor = new StripEditor(Toggles, Cities, () => { ShowFields(); Edited(); });
        BuildTimerButtons();
        ZoneHost.Content = _zones;
        _zones.Changed += Edited;
        _testTimer.Tick += (_, _) => StepTest(1);
        ShowTest();
        Closed += (_, _) => { _testTimer.Stop(); StripGuide.Test(null); StripGuide.StopMarking(); };
        StripTimer.Shown += ShowTimerStatus;
        Closed += (_, _) => StripTimer.Shown -= ShowTimerStatus;
        MapHost.Children.Add(_map);
        _map.Chosen += Select;
        _map.MenuRequested += FillMenu;
        Reload();
    }

    private StackPanel EdgeRow(ScreenEdge edge)
    {
        var slider = new Slider
        {
            Maximum = MonitorMargins.MaxPerAxis,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
        };
        System.Windows.Automation.AutomationProperties.SetName(slider, $"{edge} trim, percent");
        var value = new TextBlock { HorizontalAlignment = HorizontalAlignment.Right };
        value.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        slider.ValueChanged += (_, e) =>
        {
            if (_loading) return;
            // Opposite edges share a limit: push the other one back as this one grows.
            var opposite = _sliders[Opposite(edge)].Slider;
            opposite.Value = Math.Min(opposite.Value, MonitorMargins.MaxPerAxis - e.NewValue);
            Edited();
        };
        _sliders[edge] = (slider, value);

        var header = new Grid();
        header.Children.Add(new TextBlock { Text = edge.ToString() });
        header.Children.Add(value);
        var row = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        row.Children.Add(header);
        row.Children.Add(slider);
        return row;
    }

    private static ScreenEdge Opposite(ScreenEdge edge) => edge switch
    {
        ScreenEdge.Left => ScreenEdge.Right,
        ScreenEdge.Right => ScreenEdge.Left,
        ScreenEdge.Top => ScreenEdge.Bottom,
        _ => ScreenEdge.Top,
    };

    /// <summary>Re-reads the connected monitors and redraws. Unapplied changes are kept.</summary>
    internal void Reload()
    {
        _monitors = Monitors.All();
        StripsOn.IsChecked = !_paused();
        PauseHint.Text = _paused() ? "Paused: nothing is reserved." : "Switch off to pause all strips.";

        var current = _monitors.FirstOrDefault(m => m.Id == _selected?.Id)
                      ?? _monitors.FirstOrDefault(m => _settings.Monitors.ContainsKey(m.Id))
                      ?? _monitors.FirstOrDefault();
        if (current is not null) Select(current);
    }

    private MonitorSettings SavedFor(MonitorDevice monitor) =>
        _settings.Monitors.GetValueOrDefault(monitor.Id) ?? new MonitorSettings(new MonitorMargins());

    private void Select(MonitorDevice monitor)
    {
        _selected = monitor;
        Load(_drafts.GetValueOrDefault(monitor.Id) ?? SavedFor(monitor));
    }

    /// <summary>Puts settings into the controls.</summary>
    private void Load(MonitorSettings settings)
    {
        if (_selected is not { } monitor) return;
        _loading = true;
        foreach (var (edge, (slider, _)) in _sliders) slider.Value = settings.Margins[edge];
        Enabled.IsChecked = settings.Enabled;
        MoveTaskbar.IsChecked = settings.MoveTaskbar;
        BlockMouse.IsChecked = settings.BlockMouse;
        _swatches.GetValueOrDefault(settings.Color, _swatches["Black"]).IsChecked = true;
        City.Text = _previewCity = settings.City;
        Hour12.IsChecked = StripItems.Uses12Hour(settings);
        WeatherEffects.IsChecked = settings.WeatherEffects;
        ClearText.IsChecked = settings.ClearText;
        _zones.MonitorId = monitor.Id;
        _zones.Show(settings.BadZones);
        CountdownName.Text = settings.CountdownName;
        var parts = settings.CountdownTo.Split(' ', 2);
        _countdownDate = DateOnly.TryParseExact(parts[0], DateFormat, out _) ? parts[0] : "";
        CountdownTime.Text = parts.Length > 1 ? parts[1] : "";
        ShowCountdownDate();
        _editor.Show(settings);
        Heading.Text = monitor.Name;
        _loading = false;
        ShowFields();
        ShowState(Current());
    }

    /// <summary>The settings as the page shows them now.</summary>
    private MonitorSettings Current()
    {
        double Value(ScreenEdge edge) => _sliders[edge].Slider.Value;
        var margins = new MonitorMargins(Value(ScreenEdge.Left), Value(ScreenEdge.Top),
            Value(ScreenEdge.Right), Value(ScreenEdge.Bottom)).Normalized();
        var color = _swatches.First(s => s.Value.IsChecked == true).Key;
        var time = TimeOnly.TryParse(CountdownTime.Text.Trim(), out var at) && at != TimeOnly.MinValue
            ? $" {at:HH\\:mm}" : "";
        return new MonitorSettings(margins, "Blank", MoveTaskbar.IsChecked == true, BlockMouse.IsChecked == true,
            Enabled.IsChecked == true, color, null,
            City.Text.Trim(), _editor.Cities, _countdownDate.Length > 0 ? _countdownDate + time : "", _editor.Items,
            Hour12.IsChecked == true, WeatherEffects.IsChecked == true, CountdownName.Text.Trim(), ClearText.IsChecked == true,
            _zones.Zones.Count > 0 ? [.. _zones.Zones] : null);
    }

    private void OnEdited(object sender, RoutedEventArgs e) => Edited();

    /// <summary>Records the change as a draft and redraws what depends on it.</summary>
    private void Edited()
    {
        if (_loading || _selected is not { } monitor) return;
        var edited = Current();
        var saved = SavedFor(monitor);
        // Compared as JSON because the lists have no value equality. Old settings are brought up to date first.
        static string Json(MonitorSettings s) => JsonSerializer.Serialize(s with
        {
            Content = "Blank",
            Widgets = null,
            Items = StripItems.From(s).Order().ToList(),
            Hour12 = StripItems.Uses12Hour(s),
            TimeZones = Core.City.Format(Core.City.Parse(s.TimeZones)),
        });
        if (Json(edited) == Json(saved)) _drafts.Remove(monitor.Id);
        else _drafts[monitor.Id] = edited;
        ShowState(edited);
    }

    /// <summary>Everything that mirrors the values: labels, diagram, map, preview and the save bar.</summary>
    private void ShowState(MonitorSettings settings)
    {
        if (_selected is not { } monitor) return;
        var bounds = monitor.Bounds;
        foreach (var (edge, (_, value)) in _sliders)
        {
            var pixels = StripLayout.Thickness(bounds, edge, settings.Margins[edge]);
            value.Text = pixels == 0 ? "Off" : $"{settings.Margins[edge]:0}% · {pixels} px";
        }

        var margins = settings.Margins;
        var usableWidth = (int)(bounds.Width * (1 - (margins.Left + margins.Right) / 100));
        var usableHeight = (int)(bounds.Height * (1 - (margins.Top + margins.Bottom) / 100));
        UsableText.Text = margins.IsEmpty ? "Whole screen in use" : $"Usable: about {usableWidth} × {usableHeight}";
        Details.Text = $"{bounds.Width} × {bounds.Height}{(monitor.IsPrimary ? " · Main display" : "")}";

        ShowDiagram(monitor, settings);
        ShowPreview(monitor, settings);
        ClickHint.Visibility = settings.BlockMouse && !margins.IsEmpty && _editor.NeedsClicks
            ? Visibility.Visible
            : Visibility.Collapsed;
        _map.Show(_monitors, _settings, _drafts, monitor.Id);
        ShowSaveState(settings);
    }

    private void ShowSaveState(MonitorSettings settings)
    {
        var dirty = _drafts.ContainsKey(_selected!.Id);
        var isNew = !_settings.Monitors.ContainsKey(_selected.Id);
        // With nothing reserved there is nothing to store for a new display.
        var needsEdge = dirty && isNew && settings.Margins.IsEmpty;
        ApplyButton.IsEnabled = dirty && !needsEdge;
        DiscardButton.Visibility = dirty ? Visibility.Visible : Visibility.Collapsed;
        DirtyDot.Visibility = dirty ? Visibility.Visible : Visibility.Collapsed;
        SaveState.Text = needsEdge ? "Trim at least one edge to apply."
            : dirty && settings.Margins.IsEmpty ? "Applying will remove the strip from this display."
            : dirty ? "Changes not applied yet"
            : isNew ? "Move a slider to start trimming this display."
            : "All changes applied";
    }

    private void ShowDiagram(MonitorDevice monitor, MonitorSettings settings)
    {
        const double width = 300;
        var height = width * monitor.Bounds.Height / monitor.Bounds.Width;
        (DiagramScreen.Width, DiagramScreen.Height) = (width, height);
        DiagramScreen.Background = _map.WallpaperFor(monitor.Id);
        DiagramScreen.Children.Clear();
        foreach (var strip in MonitorMap.Strips(settings, width, height)) DiagramScreen.Children.Add(strip);
    }

    /// <summary>The strip at a readable size. Rebuilt only when what it shows changes.</summary>
    private void ShowPreview(MonitorDevice monitor, MonitorSettings settings)
    {
        var margins = settings.Margins;
        var shown = settings with { City = _previewCity, Margins = new MonitorMargins(), Enabled = true, MoveTaskbar = true };

        // Previewed at the shape of the first trimmed edge, or of a bottom strip before there is one.
        var edge = new[] { ScreenEdge.Bottom, ScreenEdge.Top, ScreenEdge.Left, ScreenEdge.Right }
            .FirstOrDefault(e => margins[e] > 0, ScreenEdge.Bottom);
        var vertical = edge is ScreenEdge.Left or ScreenEdge.Right;
        var thickness = StripLayout.Thickness(monitor.Bounds, edge, margins[edge] > 0 ? margins[edge] : 13);
        var (width, height) = vertical ? (thickness, monitor.Bounds.Height) : (monitor.Bounds.Width, thickness);

        var key = $"{monitor.Id}{width}x{height}{JsonSerializer.Serialize(shown)}";
        if (key == _previewKey) return;
        _previewKey = key;
        _preview?.Dispose();
        _preview = new StripView(monitor.Id, shown, vertical, preview: true) { Width = width, Height = height, IsHitTestVisible = false };
        Preview.Child = _preview;
    }

    private void ShowFields() =>
        CountdownField.Visibility = _editor.Has("Countdown") ? Visibility.Visible : Visibility.Collapsed;

    private const string DateFormat = "yyyy-MM-dd";

    private void ShowCountdownDate() => CountdownDate.Content =
        DateOnly.TryParseExact(_countdownDate, DateFormat, out var date) ? date.ToString("d MMM yyyy") : "Pick a date";

    private void OnPickDate(object sender, RoutedEventArgs e)
    {
        var calendar = new System.Windows.Controls.Calendar { Foreground = Brushes.Black };
        if (DateTime.TryParseExact(_countdownDate, DateFormat, null, System.Globalization.DateTimeStyles.None, out var date))
            calendar.SelectedDate = calendar.DisplayDate = date;
        var popup = new System.Windows.Controls.Primitives.Popup
        {
            PlacementTarget = CountdownDate,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
            StaysOpen = false,
            Child = calendar,
        };
        calendar.SelectedDatesChanged += (_, _) =>
        {
            _countdownDate = calendar.SelectedDate?.ToString(DateFormat) ?? "";
            popup.IsOpen = false;
            System.Windows.Input.Mouse.Capture(null); // the calendar otherwise keeps the mouse
            ShowCountdownDate();
            Edited();
        };
        popup.IsOpen = true;
    }

    // ---- Line test: each background in turn on the real strips. ----

    private static readonly List<string> Backgrounds = [.. StripView.Colors.Keys];
    private int _testing;

    private void OnTest(object sender, RoutedEventArgs e)
    {
        if (StripGuide.Testing is not null) { StopTest(); return; }
        _testing = 0;
        StripGuide.Test(Backgrounds[0]);
        _testTimer.Start();
        ShowTest();
    }

    private void OnTestPrevious(object sender, RoutedEventArgs e) => StepByHand(-1);

    private void OnTestNext(object sender, RoutedEventArgs e) => StepByHand(1);

    // Stepping by hand stops the automatic turns.
    private void StepByHand(int by)
    {
        _testTimer.Stop();
        StepTest(by);
    }

    private void StepTest(int by)
    {
        _testing = (_testing + by + Backgrounds.Count) % Backgrounds.Count;
        StripGuide.Test(Backgrounds[_testing]);
        ShowTest();
    }

    private void OnTestUse(object sender, RoutedEventArgs e)
    {
        var chosen = Backgrounds[_testing];
        StopTest();
        _swatches[chosen].IsChecked = true;
        TestStatus.Text = $"{chosen} picked. Click Apply to keep it.";
    }

    private void StopTest()
    {
        _testTimer.Stop();
        StripGuide.Test(null);
        ShowTest();
    }

    private void ShowTest()
    {
        var on = StripGuide.Testing is not null;
        TestButton.Content = on ? "Stop test" : "Start line test";
        TestPrevious.Visibility = TestNext.Visibility = TestUse.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        TestStatus.Text = on ? $"On your strips now: {StripGuide.Testing} ({_testing + 1} of {Backgrounds.Count})"
            : "Needs a strip that is applied and on.";
    }

    /// <summary>The quick timer acts at once, without Apply: it shows on every strip.</summary>
    private void BuildTimerButtons()
    {
        void Add(string label, Action action)
        {
            var button = new Button { Content = label, Margin = new Thickness(0, 0, 6, 6) };
            button.Click += (_, _) => { action(); ShowTimerStatus(); };
            TimerButtons.Children.Add(button);
        }
        foreach (var minutes in new[] { 1, 5, 10, 15, 25, 45, 60 })
            Add($"{minutes} min", () => StripTimer.Start(minutes));
        Add("+1 min", () => StripTimer.Add(1));
        Add("Pause / resume", StripTimer.Toggle);
        Add("Cancel", StripTimer.Cancel);
        ShowTimerStatus();
    }

    private void ShowTimerStatus() => TimerStatus.Text = StripTimer.Current.State switch
    {
        TimerState.Running => "Running. It is showing on your strips.",
        TimerState.Paused => "Paused.",
        TimerState.Finished => "Time’s up. Cancel to clear it.",
        _ => "Starts straight away and shows on your strips.",
    };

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

        menu.Items.Add(new Separator());
        var clear = new MenuItem { Header = "Clear this display", IsEnabled = saved is not null };
        clear.Click += (_, _) => Remove(monitor);
        menu.Items.Add(clear);
    }

    private void Store(MonitorDevice monitor, MonitorSettings settings)
    {
        _drafts.Remove(monitor.Id);
        _settings.Monitors[monitor.Id] = settings;
        Save();
    }

    private void Remove(MonitorDevice monitor)
    {
        _drafts.Remove(monitor.Id);
        _settings.Monitors.Remove(monitor.Id);
        Save();
    }

    private void Save()
    {
        _save();
        Reload();
    }

    private void OnDisplayMenu(object sender, RoutedEventArgs e)
    {
        if (_selected is not { } monitor) return;
        var menu = new ContextMenu { PlacementTarget = DisplayMenu, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        FillMenu(monitor, menu);
        menu.IsOpen = true;
    }

    private void OnApply(object sender, RoutedEventArgs e)
    {
        if (_selected is not { } monitor) return;
        var edited = Current();
        if (edited.Margins.IsEmpty) Remove(monitor);
        else Store(monitor, edited);
    }

    private void OnDiscard(object sender, RoutedEventArgs e)
    {
        if (_selected is not { } monitor) return;
        _drafts.Remove(monitor.Id);
        Load(SavedFor(monitor));
    }

    private void OnNavigate(object sender, RoutedEventArgs e)
    {
        if (DisplaysPage is null) return; // raised while the XAML is still loading
        static Visibility When(RadioButton nav) => nav.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        DisplaysPage.Visibility = When(NavDisplays);
        SettingsPage.Visibility = When(NavSettings);
        HelpPage.Visibility = When(NavHelp);
        // Apply answers Enter only while it can be seen.
        ApplyButton.IsDefault = NavDisplays.IsChecked == true;
    }

    private void OnPause(object sender, RoutedEventArgs e) => _setPaused(StripsOn.IsChecked != true);

    private void ShowUpdateState()
    {
        var ready = _updater.ReadyVersion is not null;
        CheckButton.Content = ready ? "Restart to update" : "Check for updates";
        CheckButton.IsEnabled = _updater.IsSupported && !_updater.IsBusy;
        UpdateButton.Visibility = ready ? Visibility.Visible : Visibility.Collapsed;
        UpdateStatus.Text = _updater.IsSupported
            ? _updater.Status
            : "Install ScreenTrim with Setup.exe to get updates and start with Windows.";
    }

    private void OnExitApp(object sender, RoutedEventArgs e) => Application.Current.Shutdown();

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
        MaximizeButton.Content = maximized ? "\uE923" : "\uE922";
        MaximizeButton.ToolTip = maximized ? "Restore" : "Maximise";
    }

    private async void OnUpdate(object sender, RoutedEventArgs e)
    {
        if (_updater.ReadyVersion is null) await _updater.CheckAndDownloadAsync();
        else _restartToUpdate();
    }

    private void OnStartWithWindows(object sender, RoutedEventArgs e) =>
        AutoStart.Set(StartWithWindows.IsChecked == true);
}
