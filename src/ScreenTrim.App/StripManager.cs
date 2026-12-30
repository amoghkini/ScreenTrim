using ScreenTrim.Core;

namespace ScreenTrim.App;

internal sealed class StripManager : IDisposable
{
    private readonly List<ReservedStrip> _strips = [];

    private readonly TaskbarMover _taskbars = new();

    /// <summary>Removes all strips and creates those the settings ask for on the connected monitors.</summary>
    public void Apply(AppSettings settings)
    {
        Clear();
        foreach (var monitor in Monitors.All())
        {
            if (!settings.Monitors.TryGetValue(monitor.Id, out var wanted)) continue;
            var bar = wanted.MoveTaskbar ? TaskbarMover.On(monitor.Bounds) : null;
            foreach (var edge in Enum.GetValues<ScreenEdge>())
            {
                var thickness = StripLayout.Thickness(monitor.Bounds, edge, wanted.Margins[edge]);
                if (thickness == 0) continue;

                var inStrip = bar is not null && TaskbarLayout.EdgeOf(monitor.Bounds, bar.Bounds) == edge;
                _strips.Add(new ReservedStrip(monitor.Bounds, edge, thickness, StripContent.Create(wanted.Content),
                    inStrip ? TaskbarLayout.Depth(bar!.Bounds) : 0));
                if (inStrip) _taskbars.Move(bar!, monitor.Bounds, edge, thickness);
            }
        }
    }

    public void Clear()
    {
        _taskbars.Restore();
        foreach (var strip in _strips) strip.Dispose();
        _strips.Clear();
    }

    public void Dispose() => Clear();
}
