using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ScreenTrim.Core;

namespace ScreenTrim.App.Widgets;

/// <summary>The contents of one strip: the weather behind, the cards in front.</summary>
internal sealed class StripView : Grid, IDisposable
{
    public static readonly IReadOnlyDictionary<string, (Color Back, Color Text)> Colors =
        new Dictionary<string, (Color, Color)>
        {
            ["Black"] = (System.Windows.Media.Colors.Black, Color.FromRgb(0xE4, 0xE4, 0xE4)),
            ["White"] = (System.Windows.Media.Colors.White, Color.FromRgb(0x20, 0x20, 0x20)),
            ["Dark grey"] = (Color.FromRgb(0x1F, 0x1F, 0x1F), Color.FromRgb(0xEC, 0xEC, 0xEC)),
            ["Navy"] = (Color.FromRgb(0x0B, 0x1B, 0x3A), Color.FromRgb(0xDC, 0xE6, 0xFF)),
            ["Forest"] = (Color.FromRgb(0x0E, 0x2A, 0x20), Color.FromRgb(0xD5, 0xF2, 0xE3)),
            ["Plum"] = (Color.FromRgb(0x2A, 0x14, 0x35), Color.FromRgb(0xF0, 0xDF, 0xFA)),
            ["Mid grey"] = (Color.FromRgb(0x6E, 0x6E, 0x6E), System.Windows.Media.Colors.White),
            ["Light grey"] = (Color.FromRgb(0xBD, 0xBD, 0xBD), Color.FromRgb(0x10, 0x10, 0x10)),
            [Flow] = (Color.FromRgb(0x24, 0x2C, 0x54), System.Windows.Media.Colors.White),
        };

    private const string Flow = "Moving colours";

    /// <summary>The fill of a named background. The moving one slides along the strip without end.</summary>
    public static Brush BackgroundFor(string name, bool vertical = false)
    {
        if (name != Flow) return new SolidColorBrush(Colors.GetValueOrDefault(name, Colors["Black"]).Back);

        var end = vertical ? new Point(0, 600) : new Point(600, 0);
        var slide = new TranslateTransform();
        var brush = new LinearGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute,
            EndPoint = end,
            SpreadMethod = GradientSpreadMethod.Repeat,
            Transform = slide,
            GradientStops =
            {
                new(Color.FromRgb(0x1B, 0x2A, 0x6B), 0), new(Color.FromRgb(0x5B, 0x23, 0x6E), 0.33),
                new(Color.FromRgb(0x0F, 0x5A, 0x5E), 0.66), new(Color.FromRgb(0x1B, 0x2A, 0x6B), 1),
            },
        };
        slide.BeginAnimation(vertical ? TranslateTransform.YProperty : TranslateTransform.XProperty,
            new DoubleAnimation(0, 600, TimeSpan.FromSeconds(12)) { RepeatBehavior = RepeatBehavior.Forever });
        return brush;
    }

    private readonly string _monitorId;
    private readonly MonitorSettings _settings;
    private readonly bool _vertical;
    private readonly Color _ink;
    private readonly WeatherSky? _sky;
    private readonly StripOverlay? _overlay;
    private WidgetContext _context = null!;
    private CardsPanel? _cards;

    public StripView(string monitorId, MonitorSettings settings, bool vertical, bool preview = false)
    {
        (_monitorId, _settings, _vertical) = (monitorId, settings, vertical);
        var (back, ink) = Colors.GetValueOrDefault(settings.Color, Colors["Black"]);
        _ink = ink;
        Background = BackgroundFor(settings.Color, vertical);
        ClipToBounds = true;
        TextElement.SetFontFamily(this, new FontFamily("Segoe UI Variable Display, Segoe UI"));
        // Equal-width digits, so that a ticking clock does not jitter.
        Typography.SetNumeralAlignment(this, FontNumeralAlignment.Tabular);
        TextElement.SetForeground(this, new SolidColorBrush(ink));

        if (settings.WeatherEffects && settings.City.Trim().Length > 0)
            Children.Add(_sky = new WeatherSky(back, ink));

        Build();
        StripTimer.Shown += Build;

        // The line test and the damaged-spot marks are drawn on the real strips, over everything.
        if (!preview)
        {
            Children.Add(_overlay = new StripOverlay(monitorId, vertical));
            SetZIndex(_overlay, 1);
        }
    }

    /// <summary>Makes the cards anew, which also brings in or takes away the quick timer.</summary>
    private void Build()
    {
        _context?.Dispose();
        _context = new WidgetContext(_monitorId, _settings);
        if (_cards is not null) Children.Remove(_cards);
        _cards = new CardsPanel(_vertical) { Blocked = _settings.BadZones ?? [] };

        var on = StripItems.From(_settings);
        // A running timer shows even on strips that do not keep the timer card.
        if (StripTimer.IsActive && !on.Contains(StripItems.Timer)) on.Add(StripItems.Timer);

        if (on.Contains(StripItems.Clock))
            _cards.Children.Add(_cards.Hero = TimeWidgets.Clock(_context, _ink));
        if (on.Contains(StripItems.WorldClocks))
        {
            foreach (var city in TimeWidgets.CityClocks(_context, _ink)) _cards.Children.Add(city);
            _cards.Near = _cards.Children.Count - (_cards.Hero is null ? 0 : 1);
        }
        foreach (var info in WidgetCatalog.All)
            if (info.Create is not null && on.Contains(info.Name))
                _cards.Children.Add(info.Create(_context, _ink));

        Children.Add(_cards);
        var cards = _cards;
        _context.Every(TimeSpan.FromSeconds(8), cards.NextPage);

        if (_sky is not null)
        {
            var city = _settings.City.Trim();
            _context.Every(TimeSpan.FromMinutes(1), async () =>
            {
                if (await WeatherService.Get(city) is { } report) _sky.Show(report.Sky, report.IsDay, report.Wind);
            });
        }
    }

    public void Dispose()
    {
        StripTimer.Shown -= Build;
        _context.Dispose();
        _sky?.Stop();
        _overlay?.Detach();
    }
}
