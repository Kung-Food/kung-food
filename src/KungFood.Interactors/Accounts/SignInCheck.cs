using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Domain.Accounts;
using KungFood.Repositories;

namespace KungFood.Interactors.Accounts;

/// <summary>The one rule for who may sign in, asked when a session is checked and when a phone renews.</summary>
internal static class SignInCheck
{
    public static async Task<Result> CheckAccountAsync(
        IAccountRepository accounts,
        Guid accountId,
        CancellationToken cancellationToken
    ) =>
        await accounts.GetStatusAsync(accountId, cancellationToken) switch
        {
            AccountStatus.Enabled => Result.Ok(),
            AccountStatus.Disabled => Result.Fail(new AccountDisabled()),
            _ => Result.Fail(new NoSuchAccount()),
        };
}
