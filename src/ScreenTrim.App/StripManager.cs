using ScreenTrim.App.Widgets;
using ScreenTrim.Core;

namespace ScreenTrim.App;

internal sealed class StripManager : IDisposable
{
    private readonly List<ReservedStrip> _strips = [];

    private readonly TaskbarMover _taskbars = new();

    private readonly MouseBlocker _mouse = new();

    /// <summary>Removes all strips and creates those the settings ask for on the connected monitors.</summary>
    public void Apply(AppSettings settings)
    {
        Clear();
        var monitors = Monitors.All();
        var blocked = new List<BlockedStrip>();
        foreach (var monitor in monitors)
        {
            if (!settings.Monitors.TryGetValue(monitor.Id, out var wanted) || !wanted.Enabled) continue;
            var bar = wanted.MoveTaskbar ? TaskbarMover.On(monitor.Bounds) : null;
            foreach (var edge in Enum.GetValues<ScreenEdge>())
            {
                var thickness = StripLayout.Thickness(monitor.Bounds, edge, wanted.Margins[edge]);
                if (thickness == 0) continue;
                if (wanted.BlockMouse)
                    blocked.Add(new BlockedStrip(monitor.Bounds, edge,
                        StripLayout.Reserve(monitor.Bounds, monitor.Bounds, edge, thickness)));

                var inStrip = bar is not null && TaskbarLayout.EdgeOf(monitor.Bounds, bar.Bounds) == edge;
                _strips.Add(new ReservedStrip(monitor.Bounds, edge, thickness, new StripView(monitor.Id, wanted, edge is ScreenEdge.Left or ScreenEdge.Right),
                    inStrip ? TaskbarLayout.Depth(bar!.Bounds) : 0));
                if (inStrip) _taskbars.Move(bar!, monitor.Bounds, edge, thickness);
            }
        }
        _mouse.Block(blocked, monitors.Select(m => m.Bounds));
    }

    public void Clear()
    {
        _mouse.Release();
        _taskbars.Restore();
        foreach (var strip in _strips) strip.Dispose();
        _strips.Clear();
    }

    public void Dispose() => Clear();
}
