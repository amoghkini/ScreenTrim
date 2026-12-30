namespace ScreenTrim.Core;

public readonly record struct MapRect(double X, double Y, double Width, double Height);

public static class MapLayout
{
    /// <summary>Scales the monitors into a box, keeping their arrangement, and centres the result.</summary>
    public static IReadOnlyList<MapRect> Fit(IReadOnlyList<PixelRect> monitors, double width, double height)
    {
        if (monitors.Count == 0 || width <= 0 || height <= 0) return [];
        var left = monitors.Min(m => m.Left);
        var top = monitors.Min(m => m.Top);
        var spanX = monitors.Max(m => m.Right) - left;
        var spanY = monitors.Max(m => m.Bottom) - top;
        var scale = Math.Min(width / spanX, height / spanY);
        var offsetX = (width - spanX * scale) / 2;
        var offsetY = (height - spanY * scale) / 2;
        return monitors.Select(m => new MapRect(
            offsetX + (m.Left - left) * scale, offsetY + (m.Top - top) * scale,
            m.Width * scale, m.Height * scale)).ToList();
    }
}
