using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using ScreenTrim.Core;

namespace ScreenTrim.App.Widgets;

internal static class TimeWidgets
{
    // Kept outside the widgets so that applying settings does not reset a running stopwatch.
    private static readonly Dictionary<string, Stopwatch> Stopwatches = [];
    private static readonly Dictionary<string, Pomodoro> Pomodoros = [];

    private sealed class Pomodoro
    {
        public readonly Stopwatch Elapsed = new();
        public bool Resting;
        public TimeSpan Length => TimeSpan.FromMinutes(Resting ? 5 : 25);
    }

    /// <summary>The large clock in the middle, with the date below it.</summary>
    public static FrameworkElement Clock(WidgetContext context, Color ink)
    {
        var twelve = StripItems.Uses12Hour(context.Settings);
        var card = new Card(ink, twelve ? 290 : 260) { Background = Brushes.Transparent, BorderBrush = Brushes.Transparent };
        card.Value.FontSize = 58;
        card.Value.Margin = new Thickness(0, -6, 0, -6);
        card.Detail.FontSize = 15;
        card.Detail.Opacity = 0.75;
        var clear = context.Settings.ClearText;
        if (clear)
        {
            // The date stays on the clock even here.
            card.Background = Brushes.Transparent;
            card.BorderBrush = Brushes.Transparent;
            card.Value.FontSize = 58;
            card.Value.FontWeight = FontWeights.Bold;
            card.Value.Height = double.NaN;
            card.Value.Margin = new Thickness(0, -8, 0, -8);
            card.Detail.FontSize = 19;
            card.Detail.FontWeight = FontWeights.Bold;
            card.Detail.Opacity = 1;
        }
        context.EverySecond(() =>
        {
            var now = DateTime.Now;
            card.Show(now.ToString(twelve ? "h:mm" : "HH:mm"), now.ToString("dddd, d MMMM"));
            if (clear) card.Detail.Visibility = Visibility.Visible;
            card.Value.Inlines.Add(new Run(twelve ? $":{now:ss} {now.ToString("tt", CultureInfo.InvariantCulture)}" : $":{now:ss}")
            {
                FontSize = 24,
                Foreground = Card.Accent,
            });
        });
        return card;
    }

    /// <summary>One card for each city: name, time, then the day and how far ahead or behind it is.</summary>
    public static IEnumerable<FrameworkElement> CityClocks(WidgetContext context, Color ink)
    {
        var twelve = StripItems.Uses12Hour(context.Settings);
        foreach (var city in City.Parse(context.Settings.TimeZones))
        {
            if (!TimeZoneInfo.TryFindSystemTimeZoneById(city.Zone, out var zone)) continue;
            var card = context.NewCard(ink, 140, caption: city.Name);
            context.EverySecond(() =>
            {
                var now = DateTime.UtcNow;
                var there = TimeZoneInfo.ConvertTimeFromUtc(now, zone);
                var apart = zone.GetUtcOffset(now) - TimeZoneInfo.Local.GetUtcOffset(now);
                var difference = apart == TimeSpan.Zero ? "same time"
                    : $"{(apart < TimeSpan.Zero ? "−" : "+")}{apart.Duration():h\\:mm}";
                // A sun or moon tells at a glance whether it is a reasonable hour to call.
                var daylight = there.Hour is >= 6 and < 18 ? "☀" : "☾";
                card.Show(there.ToString(twelve ? "h:mm tt" : "HH:mm", CultureInfo.InvariantCulture),
                    $"{daylight} {there:ddd d} · {difference}");
                card.Detail.FontSize = 11;
            });
            yield return card;
        }
    }

    public static FrameworkElement Countdown(WidgetContext context, Color ink)
    {
        var name = context.Settings.CountdownName;
        var card = context.NewCard(ink, 168, "\uE7C1", name.Length > 0 ? name : "Countdown");
        var valid = DateTime.TryParseExact(context.Settings.CountdownTo, ["yyyy-MM-dd HH:mm", "yyyy-MM-dd"],
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var target);
        context.EverySecond(() =>
        {
            var left = target - DateTime.Now;
            if (!valid) card.Show("–", "Pick a date in settings");
            else if (left <= TimeSpan.Zero) card.Show("Today!", $"{target:d MMM yyyy}");
            else if (left.TotalDays >= 1) card.Show($"{left.Days}d {left.Hours}h", $"{left.Minutes:00}m {left.Seconds:00}s · {target:d MMM}");
            else card.Show($"{left:hh\\:mm\\:ss}", $"until {target:HH:mm}");
        });
        return card;
    }

    public static FrameworkElement StopwatchWidget(WidgetContext context, Color ink)
    {
        if (!Stopwatches.TryGetValue(context.MonitorId, out var watch))
            Stopwatches[context.MonitorId] = watch = new Stopwatch();

        var card = context.NewCard(ink, 150, "\uE916", "Stopwatch");
        string? shownState = null;
        void Show()
        {
            card.Show(watch.Elapsed.ToString(@"hh\:mm\:ss"));
            var state = watch.IsRunning ? "\uE769" : "\uE768";
            if (!context.Clickable || state == shownState) return;
            shownState = state;
            card.Buttons.Children.Clear();
            card.Buttons.Children.Add(Card.Button(state, () => { if (watch.IsRunning) watch.Stop(); else watch.Start(); Show(); }, "Start or pause"));
            card.Buttons.Children.Add(Card.Button("\uE72C", () => { watch.Reset(); Show(); }, "Reset"));
        }
        context.Every(TimeSpan.FromMilliseconds(250), Show);
        return card;
    }

    public static FrameworkElement PomodoroWidget(WidgetContext context, Color ink)
    {
        if (!Pomodoros.TryGetValue(context.MonitorId, out var timer))
            Pomodoros[context.MonitorId] = timer = new Pomodoro();

        var card = context.NewCard(ink, 150, "\uEA8F", "Focus");
        string? shownState = null;
        void Show()
        {
            var left = timer.Length - timer.Elapsed.Elapsed;
            if (left <= TimeSpan.Zero)
            {
                timer.Resting = !timer.Resting;
                timer.Elapsed.Reset();
                left = timer.Length;
                System.Media.SystemSounds.Asterisk.Play();
            }
            card.Caption = timer.Resting ? "Break" : "Focus";
            card.Show(left.ToString(@"mm\:ss"));
            card.Level(1 - left / timer.Length);
            var state = timer.Elapsed.IsRunning ? "\uE769" : "\uE768";
            if (!context.Clickable || state == shownState) return;
            shownState = state;
            card.Buttons.Children.Clear();
            card.Buttons.Children.Add(Card.Button(state, () => { if (timer.Elapsed.IsRunning) timer.Elapsed.Stop(); else timer.Elapsed.Start(); Show(); }, "Start or pause"));
            card.Buttons.Children.Add(Card.Button("\uE72C", () => { timer.Elapsed.Reset(); timer.Resting = false; Show(); }, "Reset"));
        }
        context.Every(TimeSpan.FromMilliseconds(250), Show);
        return card;
    }

    /// <summary>The shared quick timer: preset buttons while idle, the time left while it runs.</summary>
    public static FrameworkElement Timer(WidgetContext context, Color ink)
    {
        var card = context.NewCard(ink, 176, "\uE823", "Timer");
        TimerState? shown = null;
        void Show()
        {
            var timer = StripTimer.Current;
            var left = timer.Left(DateTime.UtcNow);
            var finished = timer.State == TimerState.Finished;
            card.Caption = timer.State == TimerState.Paused ? "Paused" : "Timer";
            switch (timer.State)
            {
                case TimerState.Idle:
                    card.Show(context.Clickable ? "" : "–", context.Clickable ? "Minutes" : "Start from the tray icon");
                    card.NoLevel();
                    break;
                case TimerState.Finished:
                    card.Show("Time’s up");
                    card.Level(1);
                    break;
                default:
                    // Rounded up, so that a new 5 minute timer reads 05:00.
                    var whole = TimeSpan.FromSeconds(Math.Ceiling(left.TotalSeconds));
                    card.Show(whole.ToString(whole.TotalHours >= 1 ? @"h\:mm\:ss" : @"mm\:ss"));
                    card.Level(1 - left / timer.Length);
                    break;
            }
            card.Value.Visibility = card.Value.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            card.Value.Foreground = finished && DateTime.Now.Millisecond < 500 ? Card.Accent : new SolidColorBrush(ink);

            if (!context.Clickable || shown == timer.State) return;
            shown = timer.State;
            card.Buttons.Children.Clear();
            void Add(string label, Action action, string tip) =>
                card.Buttons.Children.Add(Card.Button(label, () => { action(); shown = null; Show(); }, tip));
            if (timer.State == TimerState.Idle)
                foreach (var minutes in new[] { 1, 5, 10, 25 })
                    Add($"{minutes}", () => StripTimer.Start(minutes), $"Start a {minutes} minute timer");
            else if (finished) Add("\uE711", StripTimer.Cancel, "Dismiss");
            else
            {
                Add(timer.State == TimerState.Paused ? "\uE768" : "\uE769", StripTimer.Toggle, "Pause or resume");
                Add("+1", () => StripTimer.Add(1), "One more minute");
                Add("\uE711", StripTimer.Cancel, "Cancel");
            }
        }
        context.Every(TimeSpan.FromMilliseconds(250), Show);
        return card;
    }
}
