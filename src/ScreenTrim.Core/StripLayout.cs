namespace ScreenTrim.Core;

public static class StripLayout
{
    public static int Thickness(PixelRect monitor, ScreenEdge edge, double percent)
    {
        var length = edge is ScreenEdge.Left or ScreenEdge.Right ? monitor.Width : monitor.Height;
        return (int)Math.Round(length * percent / 100, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// The rectangle to reserve. <paramref name="available"/> is what Windows offers after other
    /// bars (such as the taskbar) have taken their space. The reserved area always ends at the
    /// same distance from the physical edge, so a taskbar inside it is not added on top.
    /// </summary>
    public static PixelRect Reserve(PixelRect monitor, PixelRect available, ScreenEdge edge, int thickness) =>
        edge switch
        {
            ScreenEdge.Left => available with { Right = Math.Max(available.Left, monitor.Left + thickness) },
            ScreenEdge.Top => available with { Bottom = Math.Max(available.Top, monitor.Top + thickness) },
            ScreenEdge.Right => available with { Left = Math.Min(available.Right, monitor.Right - thickness) },
            ScreenEdge.Bottom => available with { Top = Math.Min(available.Bottom, monitor.Bottom - thickness) },
            _ => throw new ArgumentOutOfRangeException(nameof(edge)),
        };
}
