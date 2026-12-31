namespace ScreenTrim.Core;

/// <summary>A damaged stretch of a strip, as shares of its length from 0 to 1. No card is placed on it.</summary>
public sealed record Zone(double From, double To)
{
    /// <summary>The list with one more stretch, joined with those it touches.</summary>
    public static List<Zone> Add(IEnumerable<Zone> zones, Zone added)
    {
        var result = new List<Zone>();
        foreach (var zone in zones.Append(added).OrderBy(z => z.From))
        {
            if (result.Count > 0 && zone.From <= result[^1].To)
                result[^1] = result[^1] with { To = Math.Max(result[^1].To, zone.To) };
            else result.Add(zone);
        }
        return result;
    }
}
