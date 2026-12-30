using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using static ScreenTrim.App.Widgets.WidgetContext;

namespace ScreenTrim.App.Widgets;

internal static class TimeWidgets
{
    // Kept outside the widgets so that applying settings does not reset a running timer.
    private static readonly Dictionary<string, Stopwatch> Stopwatches = [];
    private static readonly Dictionary<string, Pomodoro> Pomodoros = [];

    private sealed class Pomodoro
    {
        public readonly Stopwatch Elapsed = new();
        public bool Resting;
        public TimeSpan Length => TimeSpan.FromMinutes(Resting ? 5 : 25);
    }

    public static FrameworkElement Clock(WidgetContext context) => Timed(context, 44, now => now.ToString("HH:mm:ss"));

    public static FrameworkElement Clock12(WidgetContext context) => Timed(context, 44, now => now.ToString("h:mm tt"));

    public static FrameworkElement Date(WidgetContext context) => Timed(context, 24, now => now.ToString("dddd, d MMMM"));

    private static FrameworkElement Timed(WidgetContext context, double size, Func<DateTime, string> format)
    {
        var text = Text(size);
        context.EverySecond(() => text.Text = format(DateTime.Now));
        return text;
    }

    public static FrameworkElement WorldClocks(WidgetContext context)
    {
        var zones = new List<TimeZoneInfo>();
        foreach (var id in context.Settings.TimeZones.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone)) zones.Add(zone);

        var text = Text(20);
        context.EverySecond(() => text.Text = zones.Count == 0
            ? "World clocks: add time zones in settings"
            : string.Join("    ", zones.Select(z =>
                $"{z.Id.Split('/').Last().Replace('_', ' ')} {TimeZoneInfo.ConvertTime(DateTime.UtcNow, z):HH:mm}")));
        return text;
    }

    public static FrameworkElement Countdown(WidgetContext context)
    {
        var valid = DateTime.TryParseExact(context.Settings.CountdownTo, ["yyyy-MM-dd HH:mm", "yyyy-MM-dd"],
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var target);
        var text = Text();
        context.EverySecond(() =>
        {
            var left = target - DateTime.Now;
            text.Text = !valid ? "Countdown: set a date in settings"
                : left <= TimeSpan.Zero ? "Countdown finished"
                : $"{left.Days}d {left.Hours:00}h {left.Minutes:00}m {left.Seconds:00}s";
        });
        return text;
    }

    public static FrameworkElement StopwatchWidget(WidgetContext context)
    {
        if (!Stopwatches.TryGetValue(context.MonitorId, out var watch))
            Stopwatches[context.MonitorId] = watch = new Stopwatch();

        var text = Text(32);
        TextBlock start = null!;
        void Show()
        {
            text.Text = watch.Elapsed.ToString(@"hh\:mm\:ss");
            start.Text = watch.IsRunning ? "\uE769" : "\uE768";
        }
        start = Button("\uE768", () => { if (watch.IsRunning) watch.Stop(); else watch.Start(); Show(); }, "Start or pause");
        context.Every(TimeSpan.FromMilliseconds(250), Show);
        return Row(text,
            start,
            Button("\uE72C", () => { watch.Reset(); Show(); }, "Reset"));
    }

    public static FrameworkElement PomodoroWidget(WidgetContext context)
    {
        if (!Pomodoros.TryGetValue(context.MonitorId, out var timer))
            Pomodoros[context.MonitorId] = timer = new Pomodoro();

        var text = Text(28);
        TextBlock start = null!;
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
            text.Text = $"{(timer.Resting ? "Break" : "Focus")} {left:mm\\:ss}";
            start.Text = timer.Elapsed.IsRunning ? "\uE769" : "\uE768";
        }
        start = Button("\uE768", () => { if (timer.Elapsed.IsRunning) timer.Elapsed.Stop(); else timer.Elapsed.Start(); Show(); }, "Start or pause");
        context.Every(TimeSpan.FromMilliseconds(250), Show);
        return Row(text,
            start,
            Button("\uE72C", () => { timer.Elapsed.Reset(); timer.Resting = false; Show(); }, "Reset"));
    }
}
