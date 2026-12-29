using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

public sealed record CopyPantryStock(Caller Caller, Guid StockId, Guid LocationId)
    : IHouseholdScoped;
