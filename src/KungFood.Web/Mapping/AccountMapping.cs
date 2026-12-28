using KungFood.Contracts;

namespace KungFood.Web.Mapping;

/// <summary>Maps an account's values between the core and the API.</summary>
internal static class AccountMapping
{
    /// <summary>Turns a start page of the core into the API's.</summary>
    public static StartPage ToContract(this Domain.Accounts.StartPage page) =>
        page switch
        {
            Domain.Accounts.StartPage.Tonight => StartPage.Tonight,
            Domain.Accounts.StartPage.Recipes => StartPage.Recipes,
            Domain.Accounts.StartPage.Shopping => StartPage.Shopping,
            _ => throw new ArgumentOutOfRangeException(nameof(page)),
        };

    /// <summary>Turns a start page of the API into the core's.</summary>
    public static Domain.Accounts.StartPage ToDomain(this StartPage page) =>
        page switch
        {
            StartPage.Tonight => Domain.Accounts.StartPage.Tonight,
            StartPage.Recipes => Domain.Accounts.StartPage.Recipes,
            StartPage.Shopping => Domain.Accounts.StartPage.Shopping,
            _ => throw new ArgumentOutOfRangeException(nameof(page)),
        };
}
