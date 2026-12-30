using System.Windows.Threading;
using ScreenTrim.Core;

namespace ScreenTrim.App.Widgets;

/// <summary>The one quick timer, started from a strip, the tray or the settings window.</summary>
internal static class StripTimer
{
    private static DispatcherTimer? _ticker;

    public static CountdownTimer Current { get; } = new();

    /// <summary>Raised when the timer starts or is dismissed, which adds or removes its card.</summary>
    public static event Action? Shown;
    public static event Action? Finished;

    public static bool IsActive => Current.State != TimerState.Idle;

    public static void Start(int minutes) => Change(() => Current.Start(TimeSpan.FromMinutes(minutes), DateTime.UtcNow));
    public static void Add(int minutes) => Change(() => Current.Add(TimeSpan.FromMinutes(minutes), DateTime.UtcNow));
    public static void Toggle() => Change(() => Current.Toggle(DateTime.UtcNow));
    public static void Cancel() => Change(Current.Cancel);

    private static void Change(Action change)
    {
        var was = IsActive;
        change();
        if (_ticker is null)
        {
            _ticker = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _ticker.Tick += (_, _) =>
            {
                if (!Current.Tick(DateTime.UtcNow)) return;
                System.Media.SystemSounds.Exclamation.Play();
                Finished?.Invoke();
            };
        }
        _ticker.IsEnabled = Current.State == TimerState.Running;
        if (was != IsActive) Shown?.Invoke();
    }
}
