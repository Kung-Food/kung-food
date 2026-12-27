using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.RecipeViews;

internal sealed class RecipeViewRepository(KungFoodDbContext db) : IRecipeViewRepository
{
    /// <summary>Upserts the view in one statement, which leaves out a recipe deleted meanwhile and never moves a time back.</summary>
    public Task<DateTimeOffset?> RecordAsync(
        Guid householdId,
        Guid accountId,
        Guid recipeId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            async () =>
            {
                var stored = await db
                    .Database.SqlQuery<DateTimeOffset>(
                        $"""
                        INSERT INTO "RecipeViews" ("HouseholdId", "AccountId", "RecipeId", "ViewedAt")
                        SELECT r."HouseholdId", {accountId}, r."Id", {at}
                        FROM "Recipes" r
                        WHERE r."HouseholdId" = {householdId} AND r."Id" = {recipeId}
                        FOR KEY SHARE
                        ON CONFLICT ("HouseholdId", "AccountId", "RecipeId")
                        DO UPDATE SET "ViewedAt" = GREATEST("RecipeViews"."ViewedAt", EXCLUDED."ViewedAt")
                        RETURNING "ViewedAt" AS "Value"
                        """
                    )
                    .ToListAsync(cancellationToken);
                return stored.Count == 0 ? (DateTimeOffset?)null : stored[0];
            },
            cancellationToken
        );

    public Task<IReadOnlyDictionary<Guid, DateTimeOffset>> ListTimesAsync(
        Guid householdId,
        Guid accountId,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync<IReadOnlyDictionary<Guid, DateTimeOffset>>(
            householdId,
            async () =>
                await db
                    .RecipeViews.AsNoTracking()
                    .Where(v => v.HouseholdId == householdId && v.AccountId == accountId)
                    .ToDictionaryAsync(v => v.RecipeId, v => v.ViewedAt, cancellationToken),
            cancellationToken
        );
}
