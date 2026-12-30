namespace ScreenTrim.Core;

public static class ClockTiming
{
    public static TimeSpan UntilNextSecond(DateTime now) =>
        TimeSpan.FromTicks(TimeSpan.TicksPerSecond - now.Ticks % TimeSpan.TicksPerSecond);
}
