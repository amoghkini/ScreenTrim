namespace ScreenTrim.Core;

public static class TaskbarLayout
{
    /// <summary>The edge a taskbar belongs to, even if it has already been moved inward.</summary>
    public static ScreenEdge EdgeOf(PixelRect monitor, PixelRect bar)
    {
        if (bar.Width >= bar.Height)
            return bar.Top + bar.Bottom < monitor.Top + monitor.Bottom ? ScreenEdge.Top : ScreenEdge.Bottom;
        return bar.Left + bar.Right < monitor.Left + monitor.Right ? ScreenEdge.Left : ScreenEdge.Right;
    }

    /// <summary>The bar's size measured away from its edge.</summary>
    public static int Depth(PixelRect bar) => Math.Min(bar.Width, bar.Height);

    /// <summary>The bar placed <paramref name="inset"/> pixels in from its edge. 0 is its normal place.</summary>
    public static PixelRect Place(PixelRect monitor, PixelRect bar, ScreenEdge edge, int inset)
    {
        var depth = Depth(bar);
        return edge switch
        {
            ScreenEdge.Left => bar with { Left = monitor.Left + inset, Right = monitor.Left + inset + depth },
            ScreenEdge.Top => bar with { Top = monitor.Top + inset, Bottom = monitor.Top + inset + depth },
            ScreenEdge.Right => bar with { Left = monitor.Right - inset - depth, Right = monitor.Right - inset },
            ScreenEdge.Bottom => bar with { Top = monitor.Bottom - inset - depth, Bottom = monitor.Bottom - inset },
            _ => throw new ArgumentOutOfRangeException(nameof(edge)),
        };
    }
}
