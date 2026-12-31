using System.Windows;
using System.Windows.Media;

namespace ScreenTrim.App.Widgets;

internal static class WeatherWidget
{
    public static FrameworkElement Create(WidgetContext context, Color ink)
    {
        var city = context.Settings.City.Trim();
        var card = context.NewCard(ink, 184, "\uE706", city.Length > 0 ? city : "Weather");
        if (city.Length == 0)
        {
            card.Show("–", "Enter a city in settings");
            return card;
        }
        card.Show("…");

        context.Every(TimeSpan.FromMinutes(1), async () =>
        {
            if (await WeatherService.Get(city) is not { } report)
            {
                card.Show("–", "Weather unavailable");
                return;
            }
            card.Caption = report.Place;
            var wind = report.Wind >= Core.Sky.Windy ? $" · {report.Wind:0} km/h" : "";
            card.Show($"{report.Temperature:0}°", $"{report.Description}{wind}  ↑{report.High:0}° ↓{report.Low:0}°");
            card.Detail.FontSize = 11;
        });
        return card;
    }
}
