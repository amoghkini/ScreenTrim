namespace ScreenTrim.Core;

public enum TimerState { Idle, Running, Paused, Finished }

/// <summary>A count-down timer. The current time is passed in, so that it can be tested.</summary>
public sealed class CountdownTimer
{
    private DateTime _ends;
    private TimeSpan _left;

    public TimeSpan Length { get; private set; }
    public TimerState State { get; private set; }

    public TimeSpan Left(DateTime now) => State switch
    {
        TimerState.Running => _ends > now ? _ends - now : TimeSpan.Zero,
        TimerState.Paused => _left,
        _ => TimeSpan.Zero,
    };

    public void Start(TimeSpan length, DateTime now)
    {
        if (length <= TimeSpan.Zero) return;
        (Length, _ends, State) = (length, now + length, TimerState.Running);
    }

    public void Add(TimeSpan more, DateTime now)
    {
        if (State is TimerState.Idle or TimerState.Finished) { Start(more, now); return; }
        Length += more;
        if (State == TimerState.Running) _ends += more;
        else _left += more;
    }

    public void Toggle(DateTime now)
    {
        if (State == TimerState.Running) (_left, State) = (Left(now), TimerState.Paused);
        else if (State == TimerState.Paused) (_ends, State) = (now + _left, TimerState.Running);
    }

    public void Cancel() => State = TimerState.Idle;

    /// <summary>True once, when a running timer reaches zero.</summary>
    public bool Tick(DateTime now)
    {
        if (State != TimerState.Running || now < _ends) return false;
        State = TimerState.Finished;
        return true;
    }
}
