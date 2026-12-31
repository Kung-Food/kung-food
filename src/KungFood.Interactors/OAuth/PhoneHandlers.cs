using FluentResults;
using KungFood.Application.OAuth;
using KungFood.Domain.OAuth;
using KungFood.Interactors.Accounts;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.OAuth;

[WolverineHandler]
public static class PhoneHandlers
{
    public static Task Handle(
        StartPhoneSignIn command,
        IPhoneSignInRepository phones,
        CancellationToken cancellationToken
    ) =>
        phones.StartAsync(
            command.AccountId,
            command.SignInId,
            PhoneNames.CleanPhoneName(command.PhoneName),
            cancellationToken
        );

    public static async Task<Result> Handle(
        FinishPhoneSignIn command,
        IAccountRepository accounts,
        IPhoneSignInRepository phones,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var allowed = await SignInCheck.CheckAccountAsync(
            accounts,
            command.AccountId,
            cancellationToken
        );
        if (allowed.IsSuccess)
            await phones.FinishAsync(
                command.AccountId,
                command.SignInId,
                clock.GetUtcNow(),
                cancellationToken
            );
        return allowed;
    }

    public static async Task<Result> Handle(
        ContinuePhoneSignIn command,
        IAccountRepository accounts,
        IPhoneSignInRepository phones,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var allowed = await SignInCheck.CheckAccountAsync(
            accounts,
            command.AccountId,
            cancellationToken
        );
        if (allowed.IsFailed)
        {
            await phones.EndAsync(command.AccountId, command.SignInId, cancellationToken);
            return allowed;
        }

        var now = clock.GetUtcNow();
        var continued = await phones.TryContinueAsync(
            command.AccountId,
            command.SignInId,
            command.PresentedTokenId,
            command.GivenForTokenId,
            now,
            now + KungFoodApp.RefreshTokenLifetime,
            cancellationToken
        );
        if (!continued)
        {
            // A replaced token here is within OpenIddict's leeway: a late copy of an old request. Any other has two holders.
            if (!await phones.IsTokenReplacedAsync(command.PresentedTokenId, cancellationToken))
                await phones.EndAsync(command.AccountId, command.SignInId, cancellationToken);
            return Result.Fail(new PhoneSignInRefused());
        }
        return Result.Ok();
    }

    public static async Task<Result<IReadOnlyList<Phone>>> Handle(
        ListPhones query,
        IPhoneSignInRepository phones,
        TimeProvider clock,
        CancellationToken cancellationToken
    ) =>
        Result.Ok(
            await phones.ListAsync(
                query.AccountId,
                clock.GetUtcNow() - KungFoodApp.RefreshTokenLifetime,
                cancellationToken
            )
        );

    public static async Task<Result> Handle(
        SignOutPhone command,
        IPhoneSignInRepository phones,
        CancellationToken cancellationToken
    ) =>
        await phones.EndAsync(command.AccountId, command.PhoneId, cancellationToken)
            ? Result.Ok()
            : Result.Fail(new NoSuchPhone());
}
