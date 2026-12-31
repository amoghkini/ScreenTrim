namespace ScreenTrim.Core;

/// <summary>A city clock: the name shown and its IANA time zone.</summary>
public sealed record City(string Name, string Zone)
{
    public static readonly IReadOnlyList<City> Known =
    [
        new("Abu Dhabi", "Asia/Dubai"), new("Amsterdam", "Europe/Amsterdam"), new("Auckland", "Pacific/Auckland"),
        new("Bangkok", "Asia/Bangkok"), new("Beijing", "Asia/Shanghai"), new("Bengaluru", "Asia/Kolkata"),
        new("Berlin", "Europe/Berlin"), new("Boston", "America/New_York"), new("Buenos Aires", "America/Argentina/Buenos_Aires"),
        new("Cairo", "Africa/Cairo"), new("Chicago", "America/Chicago"), new("Delhi", "Asia/Kolkata"),
        new("Denver", "America/Denver"), new("Dubai", "Asia/Dubai"), new("Dublin", "Europe/Dublin"),
        new("Hong Kong", "Asia/Hong_Kong"), new("Istanbul", "Europe/Istanbul"), new("Jakarta", "Asia/Jakarta"),
        new("Johannesburg", "Africa/Johannesburg"), new("Karachi", "Asia/Karachi"), new("London", "Europe/London"),
        new("Los Angeles", "America/Los_Angeles"), new("Madrid", "Europe/Madrid"), new("Melbourne", "Australia/Melbourne"),
        new("Mexico City", "America/Mexico_City"), new("Moscow", "Europe/Moscow"), new("Mumbai", "Asia/Kolkata"),
        new("Nairobi", "Africa/Nairobi"), new("New York", "America/New_York"), new("Paris", "Europe/Paris"),
        new("San Francisco", "America/Los_Angeles"), new("São Paulo", "America/Sao_Paulo"), new("Seattle", "America/Los_Angeles"),
        new("Seoul", "Asia/Seoul"), new("Singapore", "Asia/Singapore"), new("Stockholm", "Europe/Stockholm"),
        new("Sydney", "Australia/Sydney"), new("Tokyo", "Asia/Tokyo"), new("Toronto", "America/Toronto"),
        new("UTC", "Etc/UTC"), new("Vancouver", "America/Vancouver"), new("Zurich", "Europe/Zurich"),
    ];

    /// <summary>Reads the saved list: entries are "Name|Zone", or only the zone as earlier versions wrote it.</summary>
    public static List<City> Parse(string saved) =>
        saved.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(entry => entry.Split('|', 2) is [var name, var zone]
                ? new City(name, zone)
                : new City(entry.Split('/').Last().Replace('_', ' '), entry))
            .ToList();

    public static string Format(IEnumerable<City> cities) => string.Join(",", cities.Select(c => $"{c.Name}|{c.Zone}"));
}
