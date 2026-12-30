using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using ScreenTrim.Core;

namespace ScreenTrim.App.Widgets;

/// <summary>What a widget gets to build itself. Timers made here stop when the strip goes away.</summary>
internal sealed class WidgetContext(string monitorId, MonitorSettings settings) : IDisposable
{
    private readonly List<DispatcherTimer> _timers = [];

    public string MonitorId { get; } = monitorId;
    public MonitorSettings Settings { get; } = settings;
    public bool IsDisposed { get; private set; }

    /// <summary>Runs now, then repeatedly.</summary>
    public void Every(TimeSpan interval, Action tick)
    {
        var timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = interval };
        timer.Tick += (_, _) => tick();
        _timers.Add(timer);
        tick();
        timer.Start();
    }

    /// <summary>Like <see cref="Every"/> once a second, landing on each second change.</summary>
    public void EverySecond(Action tick)
    {
        var timer = new DispatcherTimer(DispatcherPriority.Normal);
        void Run()
        {
            tick();
            timer.Interval = ClockTiming.UntilNextSecond(DateTime.Now);
        }
        timer.Tick += (_, _) => Run();
        _timers.Add(timer);
        Run();
        timer.Start();
    }

    public static TextBlock Text(double size = 24, double opacity = 1) => new()
    {
        FontSize = size,
        Opacity = opacity,
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Center,
        TextAlignment = TextAlignment.Center,
    };

    /// <summary>A clickable icon (a Segoe MDL2 code point). Clicks need "Keep the mouse out of the strip" to be off.</summary>
    public static TextBlock Button(string label, Action click, string tip)
    {
        var text = Text(20);
        text.FontFamily = new System.Windows.Media.FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        text.Text = label;
        text.ToolTip = tip;
        text.Cursor = Cursors.Hand;
        text.Margin = new Thickness(6, 0, 6, 0);
        text.Background = System.Windows.Media.Brushes.Transparent; // makes the whole box clickable
        text.MouseLeftButtonUp += (_, _) => click();
        return text;
    }

    /// <summary>A dimmed icon before a value, so that readings can be told apart at a glance.</summary>
    public static StackPanel Labelled(string icon, TextBlock value)
    {
        var glyph = Text(18, 0.6);
        glyph.FontFamily = new System.Windows.Media.FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        glyph.Text = icon;
        glyph.Margin = new Thickness(0, 0, 8, 0);
        return Row(glyph, value);
    }

    public static StackPanel Row(params UIElement[] children)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var child in children) panel.Children.Add(child);
        return panel;
    }

    public static StackPanel Column(params UIElement[] children)
    {
        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (var child in children) panel.Children.Add(child);
        return panel;
    }

    public void Dispose()
    {
        IsDisposed = true;
        foreach (var timer in _timers) timer.Stop();
        _timers.Clear();
    }
}
