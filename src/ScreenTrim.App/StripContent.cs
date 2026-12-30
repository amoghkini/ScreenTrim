using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ScreenTrim.Core;

namespace ScreenTrim.App;

/// <summary>What a reserved strip shows. Add an entry here to offer new content.</summary>
internal static class StripContent
{
    public static readonly IReadOnlyDictionary<string, Func<FrameworkElement?>> All =
        new Dictionary<string, Func<FrameworkElement?>>
        {
            ["Black"] = () => null,
            ["Clock"] = Clock,
        };

    public static FrameworkElement? Create(string name) => All.TryGetValue(name, out var create) ? create() : null;

    private static FrameworkElement Clock()
    {
        var text = new TextBlock { Foreground = Brushes.Gray, FontSize = 48 };
        var timer = new DispatcherTimer(DispatcherPriority.Normal);
        void Update()
        {
            var now = DateTime.Now;
            text.Text = now.ToString("ddd d MMM   HH:mm:ss");
            // Aim each tick at the next second change. A fixed 1 s interval keeps whatever
            // offset it started with, and drifts from the Windows clock.
            timer.Interval = ClockTiming.UntilNextSecond(now);
        }
        timer.Tick += (_, _) => Update();
        text.Loaded += (_, _) => { Update(); timer.Start(); };
        text.Unloaded += (_, _) => timer.Stop();

        // Viewbox shrinks the text to fit thin or narrow strips.
        return new Viewbox { Child = text, StretchDirection = StretchDirection.DownOnly };
    }
}
