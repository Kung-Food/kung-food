namespace KungFood.Application.OAuth;

/// <summary>The phones the account is signed in on, the most recently used first.</summary>
public sealed record ListPhones(Guid AccountId);
