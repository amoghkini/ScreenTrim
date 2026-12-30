using System.Windows;

namespace ScreenTrim.App.Widgets;

/// <param name="Name">Saved in settings, so do not rename.</param>
internal sealed record WidgetInfo(string Name, string Group, Func<WidgetContext, FrameworkElement> Create, bool NeedsClicks = false);

internal static class WidgetCatalog
{
    public static readonly IReadOnlyList<WidgetInfo> All =
    [
        new("Clock", "Time", TimeWidgets.Clock),
        new("Clock (12-hour)", "Time", TimeWidgets.Clock12),
        new("Date", "Time", TimeWidgets.Date),
        new("World clocks", "Time", TimeWidgets.WorldClocks),
        new("Countdown", "Time", TimeWidgets.Countdown),
        new("Stopwatch", "Time", TimeWidgets.StopwatchWidget, NeedsClicks: true),
        new("Pomodoro", "Time", TimeWidgets.PomodoroWidget, NeedsClicks: true),
        new("Battery", "Laptop", SystemWidgets.Battery),
        new("CPU", "Laptop", SystemWidgets.Cpu),
        new("GPU", "Laptop", SystemWidgets.Gpu),
        new("Memory", "Laptop", SystemWidgets.Memory),
        new("Disk space", "Laptop", SystemWidgets.Disk),
        new("Network speed", "Laptop", SystemWidgets.Network),
        new("Now playing", "Media", MediaWidgets.NowPlaying, NeedsClicks: true),
        new("Volume", "Media", MediaWidgets.Volume, NeedsClicks: true),
        new("Weather", "Online", WeatherWidget.Create),
    ];

    public static WidgetInfo? Find(string name) => All.FirstOrDefault(w => w.Name == name);
}
