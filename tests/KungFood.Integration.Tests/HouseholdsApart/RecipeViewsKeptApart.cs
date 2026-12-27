using KungFood.Repositories;
using KungFood.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.HouseholdsApart;

public class RecipeViewsKeptApart
{
    private static readonly DateTimeOffset At = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task The_view_times_of_one_household_are_not_listed_for_the_same_person_in_another()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using (var admin = await Databases.Open(System, Databases.AdminResource))
            await Databases.Run(
                admin,
                "INSERT INTO \"HouseholdMembers\" (\"HouseholdId\", \"AccountId\", \"Role\") VALUES (@household, @account, 'Member')",
                ("household", seeded.HouseholdB),
                ("account", seeded.AccountA)
            );
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipe = Guid.NewGuid();
        await scope
            .ServiceProvider.GetRequiredService<IRecipeRepository>()
            .AddAsync(seeded.HouseholdA, ContractRecipes.CreateSoup(recipe), seeded.AccountA);
        var views = scope.ServiceProvider.GetRequiredService<IRecipeViewRepository>();

        await views.RecordAsync(seeded.HouseholdA, seeded.AccountA, recipe, At);

        var own = await views.ListTimesAsync(seeded.HouseholdA, seeded.AccountA);
        await Assert.That(own[recipe]).IsEqualTo(At);
        await Assert.That(await views.ListTimesAsync(seeded.HouseholdB, seeded.AccountA)).IsEmpty();
    }
}
