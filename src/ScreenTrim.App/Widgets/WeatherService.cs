using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using ScreenTrim.Core;

namespace ScreenTrim.App.Widgets;

internal sealed record WeatherReport(string Place, double Temperature, int Code, bool IsDay, double Wind, double High, double Low)
{
    public SkyKind Sky => Core.Sky.FromCode(Code);

    public string Description => Code switch
    {
        0 => "Clear",
        1 or 2 => "Partly cloudy",
        3 => "Cloudy",
        45 or 48 => "Fog",
        >= 51 and <= 57 => "Drizzle",
        >= 61 and <= 67 or >= 80 and <= 82 => "Rain",
        >= 71 and <= 77 or 85 or 86 => "Snow",
        >= 95 => "Thunderstorm",
        _ => "",
    };
}

/// <summary>Weather from Open-Meteo, which needs no API key for non-commercial use. Only the city name is sent.</summary>
internal static class WeatherService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private static readonly Dictionary<string, (DateTime At, Task<WeatherReport?> Report)> Cache =
        new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, WeatherReport> Last = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The latest report, fetched again after 30 minutes, or after one if it failed. Null when the
    /// city is unknown or nothing could be fetched yet. Call from the UI thread only.
    /// </summary>
    public static async Task<WeatherReport?> Get(string city)
    {
        var now = DateTime.UtcNow;
        if (!Cache.TryGetValue(city, out var known) ||
            now - known.At > (known.Report is { IsCompletedSuccessfully: true, Result: null }
                ? TimeSpan.FromSeconds(55) : TimeSpan.FromMinutes(30)))
            Cache[city] = known = (now, Fetch(city));

        if (await known.Report is { } report) return Last[city] = report;
        return Last.GetValueOrDefault(city);
    }

    private static async Task<WeatherReport?> Fetch(string city)
    {
        try
        {
            using var places = JsonDocument.Parse(await Http.GetStringAsync(
                $"https://geocoding-api.open-meteo.com/v1/search?count=1&name={Uri.EscapeDataString(city)}"));
            if (!places.RootElement.TryGetProperty("results", out var results)) return null;

            var place = results[0];
            var latitude = place.GetProperty("latitude").GetDouble().ToString(CultureInfo.InvariantCulture);
            var longitude = place.GetProperty("longitude").GetDouble().ToString(CultureInfo.InvariantCulture);
            using var forecast = JsonDocument.Parse(await Http.GetStringAsync(
                $"https://api.open-meteo.com/v1/forecast?latitude={latitude}&longitude={longitude}" +
                "&current=temperature_2m,weather_code,is_day,wind_speed_10m" +
                "&daily=temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=1"));

            var current = forecast.RootElement.GetProperty("current");
            var daily = forecast.RootElement.GetProperty("daily");
            return new WeatherReport(place.GetProperty("name").GetString() ?? city,
                current.GetProperty("temperature_2m").GetDouble(),
                current.GetProperty("weather_code").GetInt32(),
                current.GetProperty("is_day").GetInt32() == 1,
                current.GetProperty("wind_speed_10m").GetDouble(),
                daily.GetProperty("temperature_2m_max")[0].GetDouble(),
                daily.GetProperty("temperature_2m_min")[0].GetDouble());
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException
                                       or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
        {
            return null;
        }
    }
}
