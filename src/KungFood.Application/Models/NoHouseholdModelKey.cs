using FluentResults;

namespace KungFood.Application.Models;

public sealed class NoHouseholdModelKey() : Error("the household has no model key of its own");
