using FluentResults;

namespace KungFood.Application.OAuth;

public sealed class PhoneSignInRefused() : Error("the refresh token no longer renews the sign-in");
