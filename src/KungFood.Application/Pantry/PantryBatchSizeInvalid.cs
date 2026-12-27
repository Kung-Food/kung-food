using FluentResults;
using KungFood.Domain.Pantry;

namespace KungFood.Application.Pantry;

/// <summary>A batch has no entries or more than <see cref="PantryBatch.MaxEntries"/>.</summary>
public sealed class PantryBatchSizeInvalid()
    : Error($"a batch holds 1 to {PantryBatch.MaxEntries} entries");
