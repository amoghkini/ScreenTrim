using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ScreenTrim.App.Widgets;
using ScreenTrim.Core;

namespace ScreenTrim.App;

/// <summary>
/// The strip's length as a bar: drag to mark a damaged stretch, click a mark to remove it. While the
/// pointer is over it, the real strip shows the marks and where the pointer is.
/// </summary>
internal sealed class ZoneBar : FrameworkElement
{
    private double? _start, _pointer;

    public List<Zone> Zones { get; private set; } = [];
    public string MonitorId { get; set; } = "";
    public event Action? Changed;

    public ZoneBar()
    {
        Height = 30;
        Cursor = Cursors.Cross;
        System.Windows.Automation.AutomationProperties.SetName(this, "Damaged spots along the strip");
    }

    public void Show(IEnumerable<Zone>? zones)
    {
        Zones = zones?.ToList() ?? [];
        InvalidateVisual();
    }

    private double At(MouseEventArgs e) => Math.Clamp(e.GetPosition(this).X / Math.Max(1, ActualWidth), 0, 1);

    private void Mirror()
    {
        var shown = _start is { } start && _pointer is { } to
            ? Zone.Add(Zones, new Zone(Math.Min(start, to), Math.Max(start, to)))
            : Zones;
        StripGuide.Mark(MonitorId, shown, _pointer);
        InvalidateVisual();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        _pointer = At(e);
        Mirror();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        _start = _pointer = At(e);
        CaptureMouse();
        Mirror();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (_start is not { } start) return;
        var end = At(e);
        _start = null;
        ReleaseMouseCapture();

        // Anything narrower than this was a click, which removes the mark under it.
        if (Math.Abs(end - start) * ActualWidth < 4) Zones.RemoveAll(z => end >= z.From && end <= z.To);
        else Zones = Zone.Add(Zones, new Zone(Math.Min(start, end), Math.Max(start, end)));
        Mirror();
        Changed?.Invoke();
        if (!IsMouseOver) StripGuide.StopMarking();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        if (_start is not null) return;
        _pointer = null;
        InvalidateVisual();
        StripGuide.StopMarking();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var (w, h) = (ActualWidth, ActualHeight);
        dc.DrawRoundedRectangle((Brush)FindResource("SurfaceAlt"), new Pen((Brush)FindResource("LineStrong"), 1),
            new Rect(0, 0, w, h), 6, 6);
        var fill = new SolidColorBrush(Color.FromArgb(190, 0xFF, 0x3B, 0x30));
        var shown = _start is { } start && _pointer is { } to
            ? Zone.Add(Zones, new Zone(Math.Min(start, to), Math.Max(start, to)))
            : Zones;
        foreach (var zone in shown)
            dc.DrawRectangle(fill, null, new Rect(zone.From * w, 1, (zone.To - zone.From) * w, h - 2));
        if (_pointer is { } at) dc.DrawRectangle((Brush)FindResource("Accent"), null, new Rect(at * w - 1, 0, 2, h));
    }
}
