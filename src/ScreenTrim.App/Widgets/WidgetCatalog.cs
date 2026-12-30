using System.Windows;
using System.Windows.Media;
using ScreenTrim.Core;

namespace ScreenTrim.App.Widgets;

/// <param name="Name">Saved in settings, so do not rename.</param>
/// <param name="Create">Builds the card in the given text colour. Null for the clocks, which the strip places itself.</param>
internal sealed record WidgetInfo(string Name, string Group, string Icon,
    Func<WidgetContext, Color, FrameworkElement>? Create = null, bool NeedsClicks = false);

internal static class WidgetCatalog
{
    /// <summary>The order here is the order on a strip: what comes first stays on the first page.</summary>
    public static readonly IReadOnlyList<WidgetInfo> All =
    [
        new(StripItems.Clock, "Time", "\uE823"),
        new(StripItems.WorldClocks, "Time", "\uE909"),
        new(StripItems.Timer, "Time", "\uE916", TimeWidgets.Timer, NeedsClicks: true),
        new("Countdown", "Time", "\uE7C1", TimeWidgets.Countdown),
        new("Pomodoro", "Time", "\uEA8F", TimeWidgets.PomodoroWidget, NeedsClicks: true),
        new("Stopwatch", "Time", "\uE916", TimeWidgets.StopwatchWidget, NeedsClicks: true),
        new("Weather", "Online", "\uE706", WeatherWidget.Create),
        new("Now playing", "Media", "\uE8D6", MediaWidgets.NowPlaying, NeedsClicks: true),
        new("Volume", "Media", "\uE767", MediaWidgets.Volume, NeedsClicks: true),
        new("Battery", "Computer", "\uE83F", SystemWidgets.Battery),
        new("CPU", "Computer", "\uE950", SystemWidgets.Cpu),
        new("GPU", "Computer", "\uE7F4", SystemWidgets.Gpu),
        new("Memory", "Computer", "\uE964", SystemWidgets.Memory),
        new("Disk space", "Computer", "\uEDA2", SystemWidgets.Disk),
        new("Network speed", "Computer", "\uE968", SystemWidgets.Network),
    ];
}
