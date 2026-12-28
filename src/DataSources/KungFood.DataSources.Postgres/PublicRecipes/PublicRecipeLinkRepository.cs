using KungFood.Domain.PublicRecipes;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.PublicRecipes;

internal sealed class PublicRecipeLinkRepository(KungFoodDbContext db) : IPublicRecipeLinkRepository
{
    public Task<Domain.PublicRecipes.PublicRecipeLink?> FindAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            () => ReadLinkAsync(householdId, recipeId, cancellationToken),
            cancellationToken
        );

    public Task<Domain.PublicRecipes.PublicRecipeLink> TurnOnAsync(
        Guid householdId,
        Guid recipeId,
        Guid createdBy,
        string token,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            async () =>
            {
                // Two members turning it on at once both insert; the key lets one row in and both read it.
                await db.Database.ExecuteSqlAsync(
                    $"""INSERT INTO "PublicRecipeLinks" ("HouseholdId", "RecipeId", "Token", "CreatedBy", "CreatedAt") VALUES ({householdId}, {recipeId}, {token}, {createdBy}, {now}) ON CONFLICT ("HouseholdId", "RecipeId") DO NOTHING""",
                    cancellationToken
                );
                return (await ReadLinkAsync(householdId, recipeId, cancellationToken))!;
            },
            cancellationToken
        );

    public async Task<bool> TurnOffAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .PublicRecipeLinks.Where(l =>
                        l.HouseholdId == householdId && l.RecipeId == recipeId
                    )
                    .ExecuteDeleteAsync(cancellationToken),
            cancellationToken
        ) > 0;

    public Task<PublicRecipeAccess?> FindByTokenAsync(
        string token,
        CancellationToken cancellationToken = default
    ) =>
        db
            .PublicRecipeLinks.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(l =>
                l.Token == token
                && !db
                    .Households.IgnoreQueryFilters()
                    .Any(h => h.Id == l.HouseholdId && h.SuspendedAt != null)
            )
            .Select(l => new PublicRecipeAccess(l.HouseholdId, l.RecipeId))
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<Domain.PublicRecipes.PublicRecipeLink?> ReadLinkAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken
    ) =>
        await db
            .PublicRecipeLinks.AsNoTracking()
            .Where(l => l.HouseholdId == householdId && l.RecipeId == recipeId)
            .Select(l => new Domain.PublicRecipes.PublicRecipeLink(
                l.RecipeId,
                l.Token,
                l.CreatedAt
            ))
            .FirstOrDefaultAsync(cancellationToken);
}
