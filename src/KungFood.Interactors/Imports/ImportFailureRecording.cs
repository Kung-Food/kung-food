using KungFood.Domain.Imports;
using KungFood.Repositories;
using Microsoft.Extensions.Logging;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace KungFood.Interactors.Imports;

/// <summary>How the queued steps of an import record that they failed.</summary>
internal static class ImportFailureRecording
{
    /// <summary>Runs a message again when its handler threw, which it does when the failure could not be recorded.</summary>
    public static void RetryWhenFailureCannotBeRecorded(HandlerChain chain) =>
        chain
            .OnAnyException()
            .RetryWithCooldown(
                TimeSpan.FromSeconds(5),
                TimeSpan.FromSeconds(30),
                TimeSpan.FromMinutes(2)
            );

    /// <summary>
    /// Logs why a step failed and marks its import, if still queued or fetched, as timed out or as failed for a reason of ours.
    /// </summary>
    public static async Task RecordFailureAsync(
        IImportRepository imports,
        HandlerTimeBudget budget,
        Exception failure,
        ILogger logger,
        string timedOutMessage,
        string unexpectedMessage,
        Guid householdId,
        Guid importId,
        CancellationToken cancellationToken
    )
    {
        var timedOut = budget.IsFromTime(failure);
        if (timedOut)
            logger.LogWarning(failure, timedOutMessage, importId);
        else
            logger.LogError(failure, unexpectedMessage, importId);
        await imports.MarkFailedAsync(
            householdId,
            importId,
            timedOut ? ImportFailure.TimedOut : ImportFailure.Unexpected,
            cancellationToken
        );
    }
}
