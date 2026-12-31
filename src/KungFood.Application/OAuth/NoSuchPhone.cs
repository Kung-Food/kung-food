using FluentResults;

namespace KungFood.Application.OAuth;

public sealed class NoSuchPhone() : Error("the account has no such phone");
