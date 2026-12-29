using Wolverine.Runtime.Handlers;

namespace KungFood.Interactors;

/// <summary>
/// The time a queued handler has for its work: <see cref="Token"/> is cancelled when it is spent, or when the handler's own token is. It ends
/// before Wolverine's limit, so the handler can still record the failure.
/// </summary>
internal sealed class HandlerTimeBudget : IDisposable
{
    private static readonly TimeSpan Longest = TimeSpan.FromHours(1);

    private readonly CancellationTokenSource _spent;
    private readonly CancellationTokenSource _either;
    private readonly CancellationToken _stopped;

    public HandlerTimeBudget(
        TimeSpan allowed,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        _stopped = cancellationToken;
        _spent = new CancellationTokenSource(allowed < Longest ? allowed : Longest, clock);
        _either = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _spent.Token);
    }

    public CancellationToken Token => _either.Token;

    /// <summary>
    /// Says whether the failure came from time and not from a stop of the app: the handler's token is alive, and the budget is spent or
    /// something else was cancelled.
    /// </summary>
    public bool IsFromTime(Exception failure) =>
        !_stopped.IsCancellationRequested
        && (_spent.IsCancellationRequested || failure is OperationCanceledException);

    /// <summary>Sets Wolverine's limit of the chain above the longest budget.</summary>
    public static void RaiseLimit(HandlerChain chain) =>
        chain.ExecutionTimeoutInSeconds = (int)(Longest + TimeSpan.FromMinutes(1)).TotalSeconds;

    public void Dispose()
    {
        _either.Dispose();
        _spent.Dispose();
    }
}
