using System.Text.Json.Serialization;

namespace ScreenTrim.Core;

/// <summary>Share of a monitor to reserve on each edge, in percent of its width or height.</summary>
public sealed record MonitorMargins(double Left = 0, double Top = 0, double Right = 0, double Bottom = 0)
{
    /// <summary>The most that two opposite edges may take together, so a monitor stays usable.</summary>
    public const double MaxPerAxis = 60;

    [JsonIgnore]
    public bool IsEmpty => Left == 0 && Top == 0 && Right == 0 && Bottom == 0;

    public double this[ScreenEdge edge] => edge switch
    {
        ScreenEdge.Left => Left,
        ScreenEdge.Top => Top,
        ScreenEdge.Right => Right,
        ScreenEdge.Bottom => Bottom,
        _ => throw new ArgumentOutOfRangeException(nameof(edge)),
    };

    /// <summary>Returns a copy with every value in range. Left and Top win over Right and Bottom.</summary>
    public MonitorMargins Normalized()
    {
        var left = Clamp(Left, MaxPerAxis);
        var top = Clamp(Top, MaxPerAxis);
        return new(left, top, Clamp(Right, MaxPerAxis - left), Clamp(Bottom, MaxPerAxis - top));
    }

    private static double Clamp(double value, double max) =>
        double.IsFinite(value) ? Math.Clamp(value, 0, max) : 0;
}
