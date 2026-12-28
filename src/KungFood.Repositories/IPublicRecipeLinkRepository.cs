using KungFood.Domain.PublicRecipes;

namespace KungFood.Repositories;

/// <summary>Where the public links of a household's recipes are kept: one per recipe, the token itself.</summary>
public interface IPublicRecipeLinkRepository
{
    /// <summary>The recipe's link, or null when it is off.</summary>
    Task<PublicRecipeLink?> FindAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Makes the recipe's link with this token, or answers the one it has. Two callers at once get the same link.</summary>
    Task<PublicRecipeLink> TurnOnAsync(
        Guid householdId,
        Guid recipeId,
        Guid createdBy,
        string token,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    );

    /// <summary>Deletes the recipe's link. False when it had none.</summary>
    Task<bool> TurnOffAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The household and recipe the token opens, found before any household is known. Null for a token no link has.</summary>
    Task<PublicRecipeAccess?> FindByTokenAsync(
        string token,
        CancellationToken cancellationToken = default
    );
}
