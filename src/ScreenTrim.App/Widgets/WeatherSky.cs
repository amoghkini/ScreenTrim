using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using ScreenTrim.Core;

namespace ScreenTrim.App.Widgets;

/// <summary>The weather drawn behind the cards: sun or stars, drifting clouds, rain, snow, fog, lightning and wind.</summary>
internal sealed class WeatherSky : FrameworkElement
{
    private readonly record struct Particle(double X, double Y, double Speed, double Size, double Phase);

    private readonly DispatcherTimer _frames = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private readonly Particle[] _particles;
    private readonly Color _ink;
    private readonly bool _lightStrip;
    private (SkyKind Kind, bool Day, double Wind)? _sky;

    public WeatherSky(Color back, Color ink)
    {
        _ink = ink;
        _lightStrip = back.R + back.G + back.B > 384;
        IsHitTestVisible = false;
        ClipToBounds = true;
        var random = new Random(7); // the same pattern every time, so redraws do not jump
        _particles = Enumerable.Range(0, 400)
            .Select(_ => new Particle(random.NextDouble(), random.NextDouble(), 0.6 + random.NextDouble() * 0.8,
                0.5 + random.NextDouble(), random.NextDouble() * Math.PI * 2))
            .ToArray();
        _frames.Tick += (_, _) => InvalidateVisual();
        Loaded += (_, _) => _frames.IsEnabled = _sky is not null;
        Unloaded += (_, _) => _frames.Stop();
    }

    public void Show(SkyKind kind, bool day, double wind)
    {
        _sky = (kind, day, wind);
        _frames.Start();
        InvalidateVisual();
    }

    public void Stop() => _frames.Stop();

    protected override void OnRender(DrawingContext dc)
    {
        if (_sky is not var (kind, day, wind)) return;
        var (w, h) = (ActualWidth, ActualHeight);
        if (w <= 0 || h <= 0) return;
        var time = _clock.Elapsed.TotalSeconds;
        var unit = Math.Min(w, h) / 120; // particle sizes follow the strip's thickness
        var count = (int)Math.Clamp(w * h / 2200, 30, _particles.Length);

        Wash(dc, kind, day, w, h);
        switch (kind)
        {
            case SkyKind.Clear:
                if (day) Sun(dc, time, w, h);
                else Night(dc, time, w, h, unit, count);
                break;
            case SkyKind.Cloudy:
                if (day) Sun(dc, time, w, h, 0.45);
                Clouds(dc, time, w, h, wind, 70);
                break;
            case SkyKind.Fog:
                Fog(dc, time, w, h);
                break;
            case SkyKind.Rain:
                Clouds(dc, time, w, h, wind, 55);
                Rain(dc, time, w, h, unit, wind, count);
                break;
            case SkyKind.Snow:
                Snow(dc, time, w, h, unit, wind, count);
                break;
            case SkyKind.Thunder:
                Clouds(dc, time, w, h, wind, 70);
                Rain(dc, time, w, h, unit, wind, count);
                Lightning(dc, time, w, h);
                break;
        }
        if (wind >= Sky.Windy) Wind(dc, time, w, h, unit, wind);
    }

    private static Color With(Color color, double alpha) =>
        Color.FromArgb((byte)Math.Clamp(alpha, 0, 255), color.R, color.G, color.B);

    private Color Water => _lightStrip ? Color.FromRgb(0x1E, 0x6F, 0xC8) : Color.FromRgb(0x8C, 0xC4, 0xFF);

    /// <summary>A soft colour over the strip that says what kind of day it is.</summary>
    private static void Wash(DrawingContext dc, SkyKind kind, bool day, double w, double h)
    {
        var top = kind switch
        {
            SkyKind.Clear => day ? Color.FromRgb(0xFF, 0x9D, 0x2E) : Color.FromRgb(0x3B, 0x4C, 0xC0),
            SkyKind.Rain => Color.FromRgb(0x2D, 0x6C, 0xB8),
            SkyKind.Thunder => Color.FromRgb(0x5B, 0x3F, 0xA8),
            SkyKind.Snow => Color.FromRgb(0x9C, 0xC8, 0xF0),
            _ => Color.FromRgb(0x7F, 0x93, 0xA8),
        };
        dc.DrawRectangle(new LinearGradientBrush(With(top, 46), With(top, 8), 90), null, new Rect(0, 0, w, h));
    }

    private static void Glow(DrawingContext dc, Point centre, double radiusX, double radiusY, Color color, double alpha)
    {
        var brush = new RadialGradientBrush(With(color, alpha), With(color, 0));
        dc.DrawEllipse(brush, null, centre, radiusX, radiusY);
    }

    private static void Sun(DrawingContext dc, double time, double w, double h, double strength = 1)
    {
        var centre = new Point(w * 0.86, h * 0.12);
        var gold = Color.FromRgb(0xFF, 0xC2, 0x3D);
        var breathe = 1 + 0.08 * Math.Sin(time * 1.3);
        Glow(dc, centre, h * 2.2 * breathe, h * 1.5 * breathe, gold, 105 * strength);
        for (var i = 0; i < 11; i++)
        {
            var angle = time * 0.12 + i * Math.PI * 2 / 11;
            var length = h * (1.5 + 0.5 * Math.Sin(time + i * 2));
            var ray = new StreamGeometry();
            using (var g = ray.Open())
            {
                g.BeginFigure(centre, true, true);
                g.LineTo(centre + new Vector(Math.Cos(angle - 0.07), Math.Sin(angle - 0.07)) * length, false, false);
                g.LineTo(centre + new Vector(Math.Cos(angle + 0.07), Math.Sin(angle + 0.07)) * length, false, false);
            }
            var fade = new RadialGradientBrush(With(gold, 75 * strength), With(gold, 0))
            {
                MappingMode = BrushMappingMode.Absolute, Center = centre, GradientOrigin = centre,
                RadiusX = length, RadiusY = length,
            };
            dc.DrawGeometry(fade, null, ray);
        }
        dc.DrawEllipse(new SolidColorBrush(With(gold, 160 * strength)), null, centre, h * 0.17, h * 0.17);
    }

    private void Night(DrawingContext dc, double time, double w, double h, double unit, int count)
    {
        for (var i = 0; i < count / 2; i++)
        {
            var p = _particles[i];
            var twinkle = 0.5 + 0.5 * Math.Sin(time * p.Speed * 1.6 + p.Phase);
            dc.DrawEllipse(new SolidColorBrush(With(_ink, 30 + 150 * twinkle)), null,
                new Point(p.X * w, p.Y * h), p.Size * unit, p.Size * unit);
        }
        var moon = new Point(w * 0.88, h * 0.26);
        var radius = h * 0.15;
        Glow(dc, moon, h * 0.8, h * 0.8, Color.FromRgb(0xC8, 0xD6, 0xFF), 70);
        var disc = new EllipseGeometry(moon, radius, radius);
        var bite = new EllipseGeometry(moon + new Vector(radius * 0.55, -radius * 0.3), radius * 0.9, radius * 0.9);
        dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(210, 0xE8, 0xEC, 0xFF)), null,
            Geometry.Combine(disc, bite, GeometryCombineMode.Exclude, null));
    }

    private void Clouds(DrawingContext dc, double time, double w, double h, double wind, double alpha)
    {
        var color = _lightStrip ? Color.FromRgb(0x78, 0x88, 0x9C) : Color.FromRgb(0xC9, 0xD5, 0xE6);
        var span = w + h * 6;
        for (var i = 0; i < Math.Max(3, (int)(w / (h * 2.5))); i++)
        {
            var p = _particles[i + 20];
            var x = (p.X * span + time * (6 + wind * 0.6) * p.Speed) % span - h * 3;
            var y = h * (0.05 + p.Y * 0.4);
            var size = h * 0.55 * p.Size;
            Glow(dc, new Point(x, y), size * 1.9, size * 0.7, color, alpha);
            Glow(dc, new Point(x + size * 0.9, y - size * 0.25), size * 1.2, size * 0.75, color, alpha);
            Glow(dc, new Point(x - size, y + size * 0.1), size, size * 0.55, color, alpha);
        }
    }

    private void Rain(DrawingContext dc, double time, double w, double h, double unit, double wind, int count)
    {
        var slant = Math.Clamp(wind / 60, 0.08, 0.7);
        var pens = new[] { 70, 120, 170 }.Select(a => new Pen(new SolidColorBrush(With(Water, a)), 1.3 * unit)).ToArray();
        for (var i = 0; i < count; i++)
        {
            var p = _particles[i];
            var length = (9 + 9 * p.Size) * unit;
            var y = (p.Y * (h + length) + time * h * 1.7 * p.Speed) % (h + length) - length;
            var x = (p.X * w + (y + time * h * 0.2) * slant) % w;
            dc.DrawLine(pens[i % 3], new Point(x, y), new Point(x + length * slant, y + length));
        }
    }

    private void Snow(DrawingContext dc, double time, double w, double h, double unit, double wind, int count)
    {
        var flake = _lightStrip ? Color.FromRgb(0x6B, 0x9B, 0xD1) : Colors.White;
        for (var i = 0; i < count; i++)
        {
            var p = _particles[i];
            var y = (p.Y * h + time * h * 0.16 * p.Speed) % h;
            var x = (p.X * w + time * wind * 1.2 + Math.Sin(time * p.Speed + p.Phase) * 9 * unit) % w;
            dc.DrawEllipse(new SolidColorBrush(With(flake, 90 + 90 * (p.Size - 0.5))), null,
                new Point(x, y), p.Size * 2 * unit, p.Size * 2 * unit);
        }
    }

    private void Fog(DrawingContext dc, double time, double w, double h)
    {
        var color = _lightStrip ? Color.FromRgb(0x8A, 0x95, 0xA3) : Color.FromRgb(0xD5, 0xDC, 0xE5);
        for (var i = 0; i < 7; i++)
        {
            var x = w * (i / 6.0) + Math.Sin(time * 0.25 + i * 1.7) * w * 0.12;
            var y = h * (0.3 + 0.55 * (i % 3) / 2.0);
            Glow(dc, new Point(x, y), w * 0.22, h * 0.34, color, 55);
        }
    }

    private void Lightning(DrawingContext dc, double time, double w, double h)
    {
        // A double flash about every seven seconds.
        var t = time % 7;
        if (t is >= 0.35 or >= 0.12 and < 0.22) return;
        dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(34, 0xE0, 0xD8, 0xFF)), null, new Rect(0, 0, w, h));
        var p = _particles[(int)(time / 7) % _particles.Length];
        var point = new Point(w * (0.1 + 0.8 * p.X), 0);
        var pen = new Pen(new SolidColorBrush(With(_lightStrip ? Color.FromRgb(0x6A, 0x3F, 0xD0) : Colors.White, 190)), 2);
        for (var i = 1; i <= 5; i++)
        {
            var next = new Point(point.X + (i % 2 == 0 ? 1 : -1) * h * 0.09, h * 0.17 * i);
            dc.DrawLine(pen, point, next);
            point = next;
        }
    }

    /// <summary>Gusts: long curling strokes that sweep across.</summary>
    private void Wind(DrawingContext dc, double time, double w, double h, double unit, double wind)
    {
        var length = h * 1.8;
        var span = w + length * 2;
        for (var i = 0; i < Math.Clamp((int)(w / h), 4, 18); i++)
        {
            var p = _particles[i + 60];
            var x = (p.X * span + time * (60 + wind * 5) * p.Speed) % span - length;
            var y = h * (0.08 + 0.84 * p.Y);
            var lift = h * 0.07 * Math.Sin(time * 2 + p.Phase);
            var gust = new StreamGeometry();
            using (var g = gust.Open())
            {
                g.BeginFigure(new Point(x, y), false, false);
                g.BezierTo(new Point(x + length * 0.35, y - lift), new Point(x + length * 0.7, y + lift),
                    new Point(x + length, y), true, false);
                if (i % 3 == 0)
                    g.ArcTo(new Point(x + length - 3 * unit, y - 9 * unit), new Size(5 * unit, 5 * unit), 0, true,
                        SweepDirection.Counterclockwise, true, false);
            }
            var fade = new LinearGradientBrush(With(_ink, 0), With(_ink, 105), 0);
            dc.DrawGeometry(null, new Pen(fade, 1.4 * unit) { EndLineCap = PenLineCap.Round }, gust);
        }
    }
}
