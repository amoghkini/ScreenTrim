namespace ScreenTrim.Core;

/// <summary>What is on a strip, including settings written by earlier versions. Order is not chosen by the user.</summary>
public static class StripItems
{
    public const string Clock = "Clock", WorldClocks = "World clocks", Timer = "Timer";

    public static List<string> From(MonitorSettings settings)
    {
        var saved = settings.Items?.AsEnumerable()
                    ?? settings.Widgets?.All
                    ?? (settings.Content == "Clock" ? [Clock] : []);
        // The date is now part of the clock, and 12-hour is a setting of it.
        return saved.Select(n => n is "Date" or "Clock (12-hour)" ? Clock : n).Distinct().ToList();
    }

    public static bool Uses12Hour(MonitorSettings settings) =>
        settings.Hour12 ?? settings.Widgets?.All.Contains("Clock (12-hour)") == true;
}
