using KungFood.Domain.RecipePhotos;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.RecipePhotos;

internal sealed class RecipePhotoRepository(KungFoodDbContext db) : IRecipePhotoRepository
{
    public async Task<Domain.RecipePhotos.RecipePhoto?> FindAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        (
            await db.RunInHouseholdAsync(
                householdId,
                () =>
                    db
                        .RecipePhotos.AsNoTracking()
                        .FirstOrDefaultAsync(
                            p => p.HouseholdId == householdId && p.RecipeId == recipeId,
                            cancellationToken
                        ),
                cancellationToken
            )
        )?.ToDomain();

    public async Task<IReadOnlyList<Domain.RecipePhotos.RecipePhoto>> ListAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await db.RunInHouseholdAsync(
                    householdId,
                    () =>
                        db
                            .RecipePhotos.AsNoTracking()
                            .Where(p => p.HouseholdId == householdId)
                            .ToListAsync(cancellationToken),
                    cancellationToken
                )
            ).Select(p => p.ToDomain()),
        ];

    public async Task<Domain.RecipePhotos.RecipePhoto?> ReplaceAsync(
        Guid householdId,
        Domain.RecipePhotos.RecipePhoto photo,
        CancellationToken cancellationToken = default
    ) =>
        (
            await db.RunInHouseholdTransactionAsync(
                householdId,
                async () =>
                {
                    var previous = await FindLockedAsync(
                        householdId,
                        photo.RecipeId,
                        cancellationToken
                    );
                    if (previous is not null)
                        await db
                            .RecipePhotos.Where(p =>
                                p.HouseholdId == householdId && p.RecipeId == photo.RecipeId
                            )
                            .ExecuteDeleteAsync(cancellationToken);

                    await InsertAsync(householdId, photo, cancellationToken);
                    return previous;
                },
                cancellationToken
            )
        )?.ToDomain();

    public Task<bool> AddAsync(
        Guid householdId,
        Domain.RecipePhotos.RecipePhoto photo,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                if (
                    await FindLockedAsync(householdId, photo.RecipeId, cancellationToken)
                    is not null
                )
                    return false;

                await InsertAsync(householdId, photo, cancellationToken);
                return true;
            },
            cancellationToken
        );

    /// <summary>Reads the recipe's photo with the recipe and the photo locked, so changes of the photo go one after another.</summary>
    private async Task<RecipePhoto?> FindLockedAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        await db.Database.ExecuteSqlAsync(
            $"""SELECT "Id" FROM "Recipes" WHERE "HouseholdId" = {householdId} AND "Id" = {recipeId} FOR NO KEY UPDATE""",
            cancellationToken
        );
        await db.Database.ExecuteSqlAsync(
            $"""SELECT "Id" FROM "RecipePhotos" WHERE "HouseholdId" = {householdId} AND "RecipeId" = {recipeId} FOR UPDATE""",
            cancellationToken
        );
        return await db
            .RecipePhotos.AsNoTracking()
            .FirstOrDefaultAsync(
                p => p.HouseholdId == householdId && p.RecipeId == recipeId,
                cancellationToken
            );
    }

    private async Task InsertAsync(
        Guid householdId,
        Domain.RecipePhotos.RecipePhoto photo,
        CancellationToken cancellationToken
    )
    {
        // The rows share a key, so an earlier row this context saved must not stay tracked beside the new one.
        foreach (
            var tracked in db
                .ChangeTracker.Entries<RecipePhoto>()
                .Where(e =>
                    e.Entity.HouseholdId == householdId && e.Entity.RecipeId == photo.RecipeId
                )
                .ToList()
        )
            tracked.State = EntityState.Detached;

        var row = photo.ToRow(householdId);
        db.RecipePhotos.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        db.Entry(row).State = EntityState.Detached;
    }

    public async Task<Domain.RecipePhotos.RecipePhoto?> RemoveAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        (
            await db.RunInHouseholdTransactionAsync(
                householdId,
                async () =>
                {
                    var existing = await FindLockedAsync(householdId, recipeId, cancellationToken);
                    if (existing is null)
                        return null;

                    var removed = await db
                        .RecipePhotos.Where(p =>
                            p.HouseholdId == householdId && p.Id == existing.Id
                        )
                        .ExecuteDeleteAsync(cancellationToken);
                    return removed > 0 ? existing : null;
                },
                cancellationToken
            )
        )?.ToDomain();

    public async Task<bool> MarkReadyAsync(
        Guid householdId,
        Guid photoId,
        string placeholder,
        IReadOnlyList<PhotoVariant> variants,
        CancellationToken cancellationToken = default
    )
    {
        var json = RecipePhotoMapping.WriteVariants(variants);
        return await db.RunInHouseholdAsync(
                householdId,
                () =>
                    db
                        .RecipePhotos.Where(p =>
                            p.HouseholdId == householdId
                            && p.Id == photoId
                            && p.State == RecipePhotoState.Processing
                        )
                        .ExecuteUpdateAsync(
                            set =>
                                set.SetProperty(p => p.State, RecipePhotoState.Ready)
                                    .SetProperty(p => p.Failure, (RecipePhotoFailure?)null)
                                    .SetProperty(p => p.Placeholder, placeholder)
                                    .SetProperty(p => p.Variants, json),
                            cancellationToken
                        ),
                cancellationToken
            ) > 0;
    }

    public async Task<bool> MarkFailedAsync(
        Guid householdId,
        Guid photoId,
        RecipePhotoFailure failure,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .RecipePhotos.Where(p =>
                        p.HouseholdId == householdId
                        && p.Id == photoId
                        && p.State == RecipePhotoState.Processing
                    )
                    .ExecuteUpdateAsync(
                        set =>
                            set.SetProperty(p => p.State, RecipePhotoState.Failed)
                                .SetProperty(p => p.Failure, (RecipePhotoFailure?)failure),
                        cancellationToken
                    ),
            cancellationToken
        ) > 0;
}
