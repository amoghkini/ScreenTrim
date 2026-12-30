using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using static ScreenTrim.App.Widgets.WidgetContext;

namespace ScreenTrim.App.Widgets;

/// <summary>Weather from Open-Meteo, which needs no API key for non-commercial use. Only the city name is sent.</summary>
internal static class WeatherWidget
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private static readonly Dictionary<string, (DateTime At, string Text)> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static FrameworkElement Create(WidgetContext context)
    {
        var city = context.Settings.City.Trim();
        var text = Text(24);
        text.Text = city.Length == 0 ? "Weather: enter a city in settings" : "Weather…";
        if (city.Length == 0) return text;

        // Checked every minute, fetched every 30: a failed request is retried soon.
        context.Every(TimeSpan.FromMinutes(1), async () =>
        {
            if (Cache.TryGetValue(city, out var known))
            {
                text.Text = known.Text;
                if (DateTime.UtcNow - known.At < TimeSpan.FromMinutes(30)) return;
            }
            try
            {
                var report = await Fetch(city);
                Cache[city] = (DateTime.UtcNow, report);
                text.Text = report;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException
                                           or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
            {
                if (!Cache.ContainsKey(city)) text.Text = "Weather unavailable";
            }
        });
        return text;
    }

    private static async Task<string> Fetch(string city)
    {
        using var places = JsonDocument.Parse(await Http.GetStringAsync(
            $"https://geocoding-api.open-meteo.com/v1/search?count=1&name={Uri.EscapeDataString(city)}"));
        if (!places.RootElement.TryGetProperty("results", out var results)) return $"Weather: '{city}' not found";

        var place = results[0];
        var latitude = place.GetProperty("latitude").GetDouble().ToString(CultureInfo.InvariantCulture);
        var longitude = place.GetProperty("longitude").GetDouble().ToString(CultureInfo.InvariantCulture);
        using var forecast = JsonDocument.Parse(await Http.GetStringAsync(
            $"https://api.open-meteo.com/v1/forecast?latitude={latitude}&longitude={longitude}" +
            "&current=temperature_2m,weather_code&daily=temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=1"));

        var current = forecast.RootElement.GetProperty("current");
        var daily = forecast.RootElement.GetProperty("daily");
        return $"{place.GetProperty("name").GetString()}  {current.GetProperty("temperature_2m").GetDouble():0}°C  " +
               $"{Describe(current.GetProperty("weather_code").GetInt32())}  " +
               $"↑{daily.GetProperty("temperature_2m_max")[0].GetDouble():0}° " +
               $"↓{daily.GetProperty("temperature_2m_min")[0].GetDouble():0}°";
    }

    private static string Describe(int code) => code switch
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
