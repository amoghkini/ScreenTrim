using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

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
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        void Update() => text.Text = DateTime.Now.ToString("ddd d MMM   HH:mm:ss");
        timer.Tick += (_, _) => Update();
        text.Loaded += (_, _) => { Update(); timer.Start(); };
        text.Unloaded += (_, _) => timer.Stop();

        // Viewbox shrinks the text to fit thin or narrow strips.
        return new Viewbox { Child = text, StretchDirection = StretchDirection.DownOnly };
    }
}
