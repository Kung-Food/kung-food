using FluentResults;
using KungFood.Application.Models;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Repositories;

namespace KungFood.Interactors.Models;

/// <summary>
/// Asks a model for a typed answer on a household's behalf and records what a call used. A household with a key of its own is asked with that
/// key, never with the server's, and no limit holds it; any other is refused at its cap or the server's ceiling before anything is sent.
/// </summary>
public sealed class ModelCaller(
    IModelGateway gateway,
    IHouseholdModelKeyRepository keys,
    IModelUsageRepository usage,
    ModelBudgets budgets,
    IModelCeilingRepository ceilings,
    TimeProvider clock
)
{
    public Task<Result<ModelAnswer<T>>> AskAsync<T>(
        Caller caller,
        ModelCapability capability,
        string instructions,
        string input,
        CancellationToken cancellationToken = default
    ) => AskAsync<T>(caller, capability, instructions, input, [], cancellationToken);

    public async Task<Result<ModelAnswer<T>>> AskAsync<T>(
        Caller caller,
        ModelCapability capability,
        string instructions,
        string input,
        IReadOnlyList<ModelAttachment> attachments,
        CancellationToken cancellationToken = default
    )
    {
        var own = await keys.FindAsync(caller.HouseholdId, cancellationToken);
        if (own is null)
        {
            var allowed = await CheckLimitsAsync(caller.HouseholdId, cancellationToken);
            if (allowed.IsFailed)
                return allowed.ToResult<ModelAnswer<T>>();
        }

        ModelOutcome<T> outcome;
        if (own is null)
            outcome =
                attachments.Count == 0
                    ? await gateway.AskAsync<T>(capability, instructions, input, cancellationToken)
                    : await gateway.AskAsync<T>(
                        capability,
                        instructions,
                        input,
                        attachments,
                        cancellationToken
                    );
        else if (own.Key is { } key)
            outcome = await gateway.AskWithHouseholdKeyAsync<T>(
                key,
                capability,
                instructions,
                input,
                attachments,
                cancellationToken
            );
        else
            outcome = ModelOutcome<T>.KeyNotUsable(HouseholdModelKeyFault.NeedsSavingAgain);
        if (outcome.Usage is { } used)
            await usage.AddAsync(
                caller.HouseholdId,
                new ModelCall(
                    Guid.CreateVersion7(),
                    capability,
                    used.Model,
                    used.InputTokens,
                    used.OutputTokens,
                    used.CostUsd,
                    clock.GetUtcNow(),
                    caller.AccountId,
                    own is not null
                ),
                cancellationToken
            );

        return outcome.Kind switch
        {
            ModelOutcomeKind.Answered => Result.Ok(outcome.Answer!),
            ModelOutcomeKind.NonConforming => Result.Fail<ModelAnswer<T>>(
                new ModelAnswerNotUsable(outcome.Reason!)
            ),
            ModelOutcomeKind.KeyNotUsable => Result.Fail<ModelAnswer<T>>(
                new HouseholdModelKeyNotUsable(outcome.Fault!.Value)
            ),
            _ => Result.Fail<ModelAnswer<T>>(new ModelUnavailable(outcome.Reason!)),
        };
    }

    /// <summary>Refuses a household that has spent its budget, then any household once the server's ceiling is reached.</summary>
    private async Task<Result> CheckLimitsAsync(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        var budget = await budgets.GetHouseholdBudgetAsync(householdId, cancellationToken);
        var month = new UsageMonth(clock.GetUtcNow());
        var spent = await usage.GetSpendAsync(householdId, month, cancellationToken);
        if (budget.IsSpent(spent.CostUsd))
            return Result.Fail(new ModelBudgetSpent(spent.CostUsd, budget.MonthlyCapUsd));
        if (await ceilings.FindSavedCeilingAsync(cancellationToken) is { } saved)
        {
            var total = await ceilings.GetTotalSpendAsync(month, cancellationToken);
            if (new ModelCeiling(saved).IsReached(total))
                return Result.Fail(new ModelCeilingReached(total, saved));
        }

        return Result.Ok();
    }
}
