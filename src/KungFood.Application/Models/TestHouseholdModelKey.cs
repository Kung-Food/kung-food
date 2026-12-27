using KungFood.Domain.Households;

namespace KungFood.Application.Models;

/// <summary>Asks a model one short question with the household's saved key, never with the server's. Only an owner may.</summary>
public sealed record TestHouseholdModelKey(Caller Caller) : IHouseholdScoped;
