using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace ScreenTrim.App.Widgets;

internal sealed class StripOverlay : FrameworkElement
{
    private readonly string _monitorId;
    private readonly bool _vertical;
    private Brush? _test;
    private string? _testing;

    public StripOverlay(string monitorId, bool vertical)
    {
        (_monitorId, _vertical) = (monitorId, vertical);
        IsHitTestVisible = false;
        StripGuide.Changed += InvalidateVisual;
    }

    public void Detach() => StripGuide.Changed -= InvalidateVisual;

    protected override void OnRender(DrawingContext dc)
    {
        var (w, h) = (ActualWidth, ActualHeight);
        if (StripGuide.Testing is { } name)
        {
            // Kept between redraws, so that the moving background does not restart.
            if (name != _testing) (_testing, _test) = (name, StripView.BackgroundFor(name, _vertical));
            dc.DrawRectangle(_test, null, new Rect(0, 0, w, h));
            var ink = new SolidColorBrush(StripView.Colors[name].Text);
            var size = Math.Max(10, Math.Min(w, h) * 0.3);
            var sample = new FormattedText($"{name}   {DateTime.Now:HH:mm}   0123456789", CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight, new Typeface("Segoe UI Variable Display, Segoe UI"), size, ink,
                VisualTreeHelper.GetDpi(this).PixelsPerDip) { MaxTextWidth = Math.Max(1, w), TextAlignment = TextAlignment.Center };
            dc.DrawText(sample, new Point(0, (h - sample.Height) / 2));
        }

        if (StripGuide.Marks is not var (monitor, zones, pointer) || monitor != _monitorId) return;
        var length = _vertical ? h : w;
        Rect Band(double from, double to) => _vertical
            ? new Rect(0, from * length, w, (to - from) * length)
            : new Rect(from * length, 0, (to - from) * length, h);
        var fill = new SolidColorBrush(Color.FromArgb(150, 0xFF, 0x3B, 0x30));
        foreach (var zone in zones) dc.DrawRectangle(fill, new Pen(Brushes.White, 1), Band(zone.From, zone.To));
        if (pointer is { } at) dc.DrawRectangle(Brushes.Lime, null, Band(at, Math.Min(1, at + 3 / Math.Max(1, length))));
    }
}
