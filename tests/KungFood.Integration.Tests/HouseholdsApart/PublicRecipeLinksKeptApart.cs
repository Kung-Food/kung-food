using KungFood.Domain.PublicRecipes;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.HouseholdsApart;

public class PublicRecipeLinksKeptApart
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_household_never_sees_or_ends_the_link_of_another_and_only_the_token_finds_it_without_one()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        var now = DateTimeOffset.UtcNow;
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var links = scope.ServiceProvider.GetRequiredService<IPublicRecipeLinkRepository>();
        var recipe = new Recipe(Guid.NewGuid(), "Pie", [], [], now, now, 1);
        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);
        var token = PublicRecipeRules.GenerateToken();
        await links.TurnOnAsync(seeded.HouseholdA, recipe.Id, seeded.AccountA, token, now);

        var theirs = await links.FindAsync(seeded.HouseholdB, recipe.Id);
        var ended = await links.TurnOffAsync(seeded.HouseholdB, recipe.Id);
        var found = await links.FindByTokenAsync(token);
        var unknown = await links.FindByTokenAsync(PublicRecipeRules.GenerateToken());

        await Assert.That(theirs).IsNull();
        await Assert.That(ended).IsFalse();
        await Assert.That(found).IsEqualTo(new PublicRecipeAccess(seeded.HouseholdA, recipe.Id));
        await Assert.That(unknown).IsNull();
        await Assert
            .That((await links.FindAsync(seeded.HouseholdA, recipe.Id))!.Token)
            .IsEqualTo(token);
        await Assert.That(await links.TurnOffAsync(seeded.HouseholdA, recipe.Id)).IsTrue();
        await Assert.That(await links.FindByTokenAsync(token)).IsNull();
    }
}
