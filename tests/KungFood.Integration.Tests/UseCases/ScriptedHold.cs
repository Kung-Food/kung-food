namespace KungFood.Integration.Tests.UseCases;

/// <summary>One call a stand-in holds: a test waits until it is reached and lets it go on, or the caller cancels it.</summary>
public sealed class ScriptedHold
{
    private readonly TaskCompletionSource _reached = new(
        TaskCreationOptions.RunContinuationsAsynchronously
    );
    private readonly TaskCompletionSource _released = new(
        TaskCreationOptions.RunContinuationsAsynchronously
    );

    public Task WaitUntilReachedAsync() => _reached.Task.WaitAsync(TimeSpan.FromSeconds(60));

    public void Release() => _released.TrySetResult();

    /// <summary>Marks the hold as reached and waits for its release.</summary>
    public async Task WaitForReleaseAsync(CancellationToken cancellationToken)
    {
        _reached.TrySetResult();
        await _released.Task.WaitAsync(cancellationToken);
    }
}
