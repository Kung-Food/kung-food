namespace KungFood.Integration.Tests.UseCases;

/// <summary>
/// A use-case system of its own whose timers a test fires by passing time (<see cref="TimerClock"/>). Only tests of a timeout use it, one at a
/// time. A queued handler that raises no limit of its own is cut off after 1 second of real time.
/// </summary>
public sealed class TimedUseCaseSystem()
    : UseCaseSystem(new TimerClock(), "usecases_timed", executionTimeout: TimeSpan.FromSeconds(1))
{
    public TimerClock Timers => (TimerClock)Clock;

    /// <summary>Waits, in real time, longer than Wolverine allows a handler that raises no limit of its own.</summary>
    public Task WaitPastDefaultLimitAsync() => Task.Delay(TimeSpan.FromSeconds(1.5));
}
