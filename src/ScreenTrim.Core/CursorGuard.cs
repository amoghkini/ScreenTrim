namespace ScreenTrim.Core;

public readonly record struct PixelPoint(int X, int Y);

/// <summary>A strip the pointer may not enter, along one edge of its monitor.</summary>
public readonly record struct BlockedStrip(PixelRect Monitor, ScreenEdge Edge, PixelRect Area);

public static class CursorGuard
{
    /// <summary>
    /// Where the pointer should go when it tries to move from <paramref name="from"/> to
    /// <paramref name="to"/>, or null if the move is allowed. A pointer leaving its monitor
    /// through a strip jumps to the screen on the other side, so no screen gets cut off.
    /// </summary>
    public static PixelPoint? Redirect(IReadOnlyList<BlockedStrip> strips, IReadOnlyList<PixelRect> monitors,
        PixelPoint from, PixelPoint to)
    {
        foreach (var (monitor, edge, area) in strips)
        {
            if (!Contains(area, to)) continue;

            var inside = edge switch
            {
                ScreenEdge.Left => to with { X = area.Right },
                ScreenEdge.Top => to with { Y = area.Bottom },
                ScreenEdge.Right => to with { X = area.Left - 1 },
                _ => to with { Y = area.Top - 1 },
            };
            if (!Contains(monitor, from)) return inside;

            var beyond = edge switch
            {
                ScreenEdge.Left => to with { X = monitor.Left - 1 },
                ScreenEdge.Top => to with { Y = monitor.Top - 1 },
                ScreenEdge.Right => to with { X = monitor.Right },
                _ => to with { Y = monitor.Bottom },
            };
            return monitors.Any(m => Contains(m, beyond)) ? beyond : inside;
        }
        return null;
    }

    private static bool Contains(PixelRect r, PixelPoint p) =>
        p.X >= r.Left && p.X < r.Right && p.Y >= r.Top && p.Y < r.Bottom;
}
