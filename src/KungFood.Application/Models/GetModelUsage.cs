using KungFood.Domain.Households;

namespace KungFood.Application.Models;

/// <summary>Reads what the caller's household has spent on calls on the server's key this month, against its cap, and whether it uses a key of its own.</summary>
public sealed record GetModelUsage(Caller Caller) : IHouseholdScoped;
