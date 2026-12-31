using System.Windows.Threading;
using ScreenTrim.Core;

namespace ScreenTrim.App.Widgets;

/// <summary>What a widget gets to build itself. Timers made here stop when the strip goes away.</summary>
internal sealed class WidgetContext(string monitorId, MonitorSettings settings) : IDisposable
{
    private readonly List<DispatcherTimer> _timers = [];

    public string MonitorId { get; } = monitorId;
    public MonitorSettings Settings { get; } = settings;
    /// <summary>Buttons are pointless while the mouse is kept out of the strip.</summary>
    public bool Clickable => !Settings.BlockMouse;

    /// <summary>A card in the look this strip asks for.</summary>
    public Card NewCard(System.Windows.Media.Color ink, double width, string icon = "", string caption = "")
    {
        var card = new Card(ink, width, icon, caption);
        if (Settings.ClearText) card.MakeClear(StripView.Colors.GetValueOrDefault(Settings.Color, StripView.Colors["Black"]).Back, ink);
        return card;
    }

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

    public void Dispose()
    {
        foreach (var timer in _timers) timer.Stop();
        _timers.Clear();
    }
}
