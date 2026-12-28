using KungFood.Domain.Accounts;

namespace KungFood.Application.Accounts;

public sealed record SetStartPage(Guid AccountId, StartPage StartPage);
