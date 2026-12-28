using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.PublicRecipes;
using KungFood.Application.Recipes;
using KungFood.Domain.PublicRecipes;

namespace KungFood.Web.Tests;

/// <summary>
/// The owner's endpoints for a recipe's public page and nothing behind them: each answer is stubbed at the bus (EdgeOnlySite). What the
/// link does is tested on Postgres, in KungFood.Integration.Tests/PublicRecipes.
/// </summary>
public class PublicRecipeLinksOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly Guid RecipeId = Guid.NewGuid();
    private static readonly string Token = new('t', 43);
    private static readonly DateTimeOffset Made = new(2026, 12, 28, 9, 30, 0, TimeSpan.Zero);
    private static readonly string Root =
        $"/api/households/{Household}/recipes/{RecipeId}/public-link";

    [Test]
    public async Task A_page_that_is_off_reads_as_a_200_with_no_path_and_no_time()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetPublicRecipeLink>(q =>
                q.Caller.HouseholdId == Household && q.RecipeId == RecipeId
            )
            .RespondWith(Result.Ok<PublicRecipeLink?>(null));

        var response = await site.CreateClient(Sam).GetAsync(Root);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo("""{"path":null,"createdAt":null}""");
    }

    [Test]
    public async Task Turning_it_on_answers_the_path_under_r_and_the_time()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<TurnOnPublicRecipeLink>(c =>
                c.Caller.HouseholdId == Household && c.RecipeId == RecipeId
            )
            .RespondWith(Result.Ok(new PublicRecipeLink(RecipeId, Token, Made)));

        var response = await site.CreateClient(Sam).PutAsync(Root, null);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(body.GetProperty("path").GetString()).IsEqualTo($"/r/{Token}");
        await Assert.That(body.GetProperty("createdAt").GetDateTimeOffset()).IsEqualTo(Made);
    }

    [Test]
    public async Task Turning_it_off_is_a_204()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<TurnOffPublicRecipeLink>(c =>
                c.Caller.HouseholdId == Household && c.RecipeId == RecipeId
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam).DeleteAsync(Root);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task A_recipe_the_household_does_not_have_is_a_404_no_such_recipe(string endpoint)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetPublicRecipeLink>()
            .RespondWith(Result.Fail<PublicRecipeLink?>(new NoSuchRecipe()));
        site.Bus.WhenInvokedMessageOf<TurnOnPublicRecipeLink>()
            .RespondWith(Result.Fail<PublicRecipeLink>(new NoSuchRecipe()));
        site.Bus.WhenInvokedMessageOf<TurnOffPublicRecipeLink>()
            .RespondWith(Result.Fail(new NoSuchRecipe()));

        var response = await site.CreateClient(Sam).SendAsync(BuildRequest(endpoint));

        await ExpectProblemAsync(response, 404, "no-such-recipe");
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_owner_endpoint_refuses_a_signed_out_request(string endpoint)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient().SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_owner_endpoint_answers_an_account_that_is_not_a_member_as_no_such_household(
        string endpoint
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Stranger).SendAsync(BuildRequest(endpoint));

        await ExpectProblemAsync(response, 404, "no-such-household");
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
    }

    public static IEnumerable<string> ListEndpoints() => ["Get", "TurnOn", "TurnOff"];

    private static HttpRequestMessage BuildRequest(string endpoint) =>
        endpoint switch
        {
            "Get" => new HttpRequestMessage(HttpMethod.Get, Root),
            "TurnOn" => new HttpRequestMessage(HttpMethod.Put, Root),
            "TurnOff" => new HttpRequestMessage(HttpMethod.Delete, Root),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint)),
        };

    private static async Task ExpectProblemAsync(
        HttpResponseMessage response,
        int status,
        string slug
    )
    {
        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
    }
}
