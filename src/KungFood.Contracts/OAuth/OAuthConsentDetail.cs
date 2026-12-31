namespace KungFood.Contracts;

/// <summary>What a member is asked to allow a client that wants to connect.</summary>
/// <param name="ClientHost">The host of the client's address, which is who is asking.</param>
/// <param name="ClientName">What the client calls itself. Anyone can claim any name.</param>
/// <param name="RedirectHost">The host the answer is sent to.</param>
/// <param name="OnlyLoopbackRedirects">True when the answer goes only to this device, which any program on it could claim to be.</param>
/// <param name="Requested">The permissions the client asked for besides reading: any of `ChangeShoppingList`, `ChangeWeekPlan`, `ChangePlannedMeals`, `ChangePantry`, `ChangeRecipes` and `ChangeCookLog`.</param>
/// <param name="Households">The households the member belongs to.</param>
/// <param name="PhoneName">Set when our own mobile app asks: what the phone is called. The hosts and names are then empty, and nothing is chosen. Null for any other client.</param>
public sealed record OAuthConsentDetail(
    string ClientHost,
    string ClientName,
    string RedirectHost,
    bool OnlyLoopbackRedirects,
    IReadOnlyList<string> Requested,
    IReadOnlyList<OAuthHouseholdOption> Households,
    string? PhoneName
);
