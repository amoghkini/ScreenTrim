using System.Windows;

namespace ScreenTrim.App.Widgets;

/// <param name="Name">Saved in settings, so do not rename.</param>
internal sealed record WidgetInfo(string Name, string Group, string Icon, Func<WidgetContext, FrameworkElement> Create, bool NeedsClicks = false);

internal static class WidgetCatalog
{
    public static readonly IReadOnlyList<WidgetInfo> All =
    [
        new("Clock", "Time", "\uE823", TimeWidgets.Clock),
        new("Clock (12-hour)", "Time", "\uE823", TimeWidgets.Clock12),
        new("Date", "Time", "\uE787", TimeWidgets.Date),
        new("World clocks", "Time", "\uE909", TimeWidgets.WorldClocks),
        new("Countdown", "Time", "\uE7C1", TimeWidgets.Countdown),
        new("Stopwatch", "Time", "\uE916", TimeWidgets.StopwatchWidget, NeedsClicks: true),
        new("Pomodoro", "Time", "\uEA8F", TimeWidgets.PomodoroWidget, NeedsClicks: true),
        new("Battery", "Laptop", "\uE83F", SystemWidgets.Battery),
        new("CPU", "Laptop", "\uE950", SystemWidgets.Cpu),
        new("GPU", "Laptop", "\uE7F4", SystemWidgets.Gpu),
        new("Memory", "Laptop", "\uE964", SystemWidgets.Memory),
        new("Disk space", "Laptop", "\uEDA2", SystemWidgets.Disk),
        new("Network speed", "Laptop", "\uE968", SystemWidgets.Network),
        new("Now playing", "Media", "\uE8D6", MediaWidgets.NowPlaying, NeedsClicks: true),
        new("Volume", "Media", "\uE767", MediaWidgets.Volume, NeedsClicks: true),
        new("Weather", "Online", "\uE706", WeatherWidget.Create),
    ];

    public static WidgetInfo? Find(string name) => All.FirstOrDefault(w => w.Name == name);
}
