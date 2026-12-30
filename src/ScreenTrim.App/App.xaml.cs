using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
using ScreenTrim.App.Widgets;
using ScreenTrim.Core;
using Forms = System.Windows.Forms;

namespace ScreenTrim.App;

/// <summary>
/// Owns the tray icon, the strips and the settings window.
/// Options: --background (no window at start), --settings &lt;file&gt;.
/// </summary>
public partial class App : Application
{
    private readonly StripManager _strips = new();
    private readonly DispatcherTimer _reapply = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly Updater _updater = new();
    private bool _announced;
    private Mutex? _mutex;
    private EventWaitHandle? _showSignal;
    private SettingsStore _store = null!;
    private AppSettings _settings = null!;
    private Forms.NotifyIcon? _tray;
    private HwndSource? _messages;
    private MainWindow? _window;
    private bool _paused;
    private Forms.ToolStripMenuItem? _pauseItem;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _mutex = new Mutex(initiallyOwned: true, @"Local\ScreenTrim", out var first);
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\ScreenTrim.Show");
        if (!first)
        {
            _showSignal.Set();
            Shutdown();
            return;
        }
        ThreadPool.RegisterWaitForSingleObject(_showSignal,
            (_, _) => Dispatcher.BeginInvoke(ShowSettings), null, Timeout.Infinite, executeOnlyOnce: false);

        var option = Array.IndexOf(e.Args, "--settings");
        _store = new SettingsStore(option >= 0 && option + 1 < e.Args.Length ? e.Args[option + 1] : SettingsStore.DefaultPath);
        _settings = _store.Load();

        Theme.Apply(this);
        SystemEvents.UserPreferenceChanged += OnPreferenceChanged;

        // Never leave screen space reserved behind after a crash.
        DispatcherUnhandledException += (_, _) => _strips.Clear();

        CreateTray();
        // Also heard when the strips are paused or the mouse cannot reach them.
        StripTimer.Finished += () => _tray?.ShowBalloonTip(5000, "Time’s up",
            $"Your {StripTimer.Current.Length.TotalMinutes:0} minute timer has finished.", Forms.ToolTipIcon.Info);
        ListenForExplorerRestart();
        _reapply.Tick += (_, _) => { _reapply.Stop(); Refresh(); };
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        _strips.Apply(_settings);

        if (!e.Args.Contains("--background")) ShowSettings();
        // At sign-in the taskbars can appear after us, so apply once more shortly.
        else Dispatcher.BeginInvoke(async () => { await Task.Delay(TimeSpan.FromSeconds(10)); _reapply.Start(); });

        _updater.Changed += AnnounceUpdate;
        _ = _updater.CheckAndDownloadAsync();
    }

    private static System.Drawing.Icon TrayIcon(string file)
    {
        using var stream = GetResourceStream(new Uri($"pack://application:,,,/ScreenTrim;component/Assets/{file}")).Stream;
        return new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
    }

    private void CreateTray()
    {
        var menu = new Forms.ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true };
        var open = new Forms.ToolStripMenuItem("Open ScreenTrim", null, (_, _) => ShowSettings());
        open.Font = new System.Drawing.Font(open.Font, System.Drawing.FontStyle.Bold);
        menu.Items.Add(open);
        _pauseItem = new Forms.ToolStripMenuItem("Pause strips", null, (_, _) => SetPaused(!_paused));
        menu.Items.Add(_pauseItem);
        var timer = new Forms.ToolStripMenuItem("Timer");
        foreach (var minutes in new[] { 1, 5, 10, 15, 25, 45, 60 })
            timer.DropDownItems.Add($"{minutes} minutes", null, (_, _) => StripTimer.Start(minutes));
        timer.DropDownItems.Add(new Forms.ToolStripSeparator());
        timer.DropDownItems.Add("Pause or resume", null, (_, _) => StripTimer.Toggle());
        timer.DropDownItems.Add("Cancel", null, (_, _) => StripTimer.Cancel());
        menu.Items.Add(timer);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Shutdown());

        _tray = new Forms.NotifyIcon
        {
            Icon = TrayIcon("app.ico"),
            Text = "ScreenTrim",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _tray.DoubleClick += (_, _) => ShowSettings();
    }

    private void SetPaused(bool paused)
    {
        _paused = paused;
        _pauseItem!.Checked = paused;
        if (_tray is not null)
        {
            var old = _tray.Icon;
            _tray.Icon = TrayIcon(paused ? "paused.ico" : "app.ico");
            _tray.Text = paused ? "ScreenTrim (paused)" : "ScreenTrim";
            old?.Dispose();
        }
        Refresh();
    }

    private void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category == UserPreferenceCategory.General) Dispatcher.BeginInvoke(() => Theme.Apply(this));
    }

    private void RememberPlacement(Window window)
    {
        var size = window.RestoreBounds;
        if (size.IsEmpty) return;
        _settings.Window = new WindowPlacement(size.Width, size.Height, window.WindowState == WindowState.Maximized);
        _store.Save(_settings);
    }

    private void AnnounceUpdate()
    {
        if (_announced || _updater.ReadyVersion is not { } version) return;
        _announced = true;
        _tray?.ShowBalloonTip(5000, "ScreenTrim update ready",
            $"Version {version} is downloaded. Open Settings to restart and update.", Forms.ToolTipIcon.Info);
    }

    private void RestartToUpdate()
    {
        _updater.ApplyAfterExit();
        Shutdown();
    }

    private void ListenForExplorerRestart()
    {
        // A restarted Explorer forgets all AppBars and announces itself with this message.
        var taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
        _messages = new HwndSource(new HwndSourceParameters("ScreenTrim.Messages") { WindowStyle = 0 });
        _messages.AddHook((IntPtr _, int message, IntPtr _, IntPtr _, ref bool _) =>
        {
            if (message == (int)taskbarCreated) _reapply.Start();
            return IntPtr.Zero;
        });
    }

    private void OnDisplayChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(() =>
    {
        // Several events arrive per change, so wait until they stop.
        _reapply.Stop();
        _reapply.Start();
    });

    private void Refresh()
    {
        if (_paused) _strips.Clear();
        else _strips.Apply(_settings);
        _window?.Reload();
    }

    private void ShowSettings()
    {
        if (_window is null)
        {
            _window = new MainWindow(_settings, () => { _store.Save(_settings); Refresh(); },
                _updater, RestartToUpdate, () => _paused, SetPaused);
            if (_settings.Window is { } place)
            {
                _window.Width = Math.Max(place.Width, _window.MinWidth);
                _window.Height = Math.Max(place.Height, _window.MinHeight);
                if (place.Maximized) _window.WindowState = WindowState.Maximized;
            }
            _window.Closing += (sender, _) => RememberPlacement((Window)sender!);
            _window.Closed += (_, _) => _window = null;
        }
        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
        if (_window is not null) RememberPlacement(_window);
        _strips.Dispose();
        _tray?.Dispose();
        _messages?.Dispose();
        base.OnExit(e);
    }
}
