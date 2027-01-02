using FluentResults;

namespace KungFood.Application.Recipes;

public sealed class TooManyRecipeCopies() : Error("too many recipes were asked for at once");
