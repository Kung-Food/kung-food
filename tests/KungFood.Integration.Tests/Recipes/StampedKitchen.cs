using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using KungFood.Integration.Tests.Passkeys;
using KungFood.Testing;
using TUnit.Core.Interfaces;

namespace KungFood.Integration.Tests.Recipes;

/// <summary>
/// One household over the real API, with two members, two eaters who leave foods out and a few recipes, for the tests of stamps and
/// copies. A test changes only what it makes or names, and compares stamps read before and after.
/// </summary>
public sealed class StampedKitchen : IAsyncInitializer, IDisposable
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    internal Browser Sam { get; private set; } = null!;

    internal Browser Alex { get; private set; } = null!;

    public Guid Household { get; private set; }

    public Guid Sauce { get; private set; }

    /// <summary>Links to the sauce, and has more than one of every list a copy can hold.</summary>
    public Guid Pasta { get; private set; }

    public Guid Pancakes { get; private set; }

    public Guid Toast { get; private set; }

    public Guid Bread { get; private set; }

    public Guid Salad { get; private set; }

    public string Path => $"/api/households/{Household}";

    public async Task InitializeAsync()
    {
        Sam = System.CreateBrowser();
        Alex = System.CreateBrowser();
        await BrowserAccounts.RegisterWithPasskeyAsync(Sam, "Sam");
        await BrowserAccounts.RegisterWithPasskeyAsync(Alex, "Alex");
        Household = await BrowserAccounts.GetHouseholdIdAsync(Sam);
        var invited = await ReadAsync(await Sam.Post($"{Path}/invitations"));
        await ReadAsync(
            await Alex.Post(
                "/api/invitations/accept",
                new { token = invited.GetProperty("token").GetString() }
            )
        );

        var robin = await AddEaterAsync("Robin", "peanut");
        var kim = await AddEaterAsync("Kim", "milk");

        Sauce = await CreateRecipeAsync("Sauce", ["200 g tomatoes", "100 g peanuts"]);
        Pasta = await CreatePastaAsync();
        Pancakes = await CreateRecipeAsync(
            "Pancakes",
            [new { text = "2 eggs", quantity = new { numerator = 2, denominator = 1 } }]
        );
        Toast = await CreateRecipeAsync("Toast", ["50 g butter", "2 slices bread"]);
        Bread = await CreateRecipeAsync("Bread", ["500 g flour", "1 tsp salt"]);
        Salad = await CreateRecipeAsync("Salad", ["1 lettuce"]);

        await AddPhotoAsync(Pasta);
        foreach (var day in new[] { "2026-11-01", "2026-12-01" })
            await CookAsync(Pasta, day, robin, kim);
        var cookbooks = new List<Guid>();
        foreach (var name in new[] { "Weeknights", "Favourites", "Guests" })
            cookbooks.Add(await CreateCookbookAsync(name));
        foreach (var cookbook in Enumerable.Reverse(cookbooks))
            await PutInCookbookAsync(cookbook, Pasta);
    }

    public static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"{(int)response.StatusCode}: {body}");
        return body.Length == 0 ? default : JsonElement.Parse(body);
    }

    internal async Task<IReadOnlyList<(Guid Id, string Stamp)>> ReadStampsAsync(
        Browser? member = null
    )
    {
        var stamps = await ReadAsync(await (member ?? Sam).Get($"{Path}/recipes/stamps"));
        return
        [
            .. stamps
                .EnumerateArray()
                .Select(s => (s.GetProperty("id").GetGuid(), s.GetProperty("stamp").GetString()!)),
        ];
    }

    internal async Task<IReadOnlyList<JsonElement>> ReadCopiesAsync(params Guid[] ids) =>
        [
            .. (
                await ReadAsync(
                    await Sam.Get(
                        $"{Path}/recipes/copies?{string.Join('&', ids.Select(id => $"id={id}"))}"
                    )
                )
            ).EnumerateArray(),
        ];

    /// <summary>Creates a recipe with one group of these lines and one step.</summary>
    public async Task<Guid> CreateRecipeAsync(string title, object[] lines) =>
        await CreateAsync(
            $"{Path}/recipes",
            new
            {
                title,
                ingredientGroups = new[]
                {
                    new
                    {
                        name = "All",
                        lines = lines.Select(line => line is string text ? new { text } : line),
                    },
                },
                stepGroups = new[]
                {
                    new { name = "Method", steps = new[] { new { text = "Mix and serve." } } },
                },
            }
        );

    public async Task RenameRecipeAsync(Guid recipeId, string title)
    {
        var recipe = await ReadAsync(await Sam.Get($"{Path}/recipes/{recipeId}"));
        var body = recipe.EnumerateObject().ToDictionary(p => p.Name, p => (object)p.Value);
        body["title"] = title;
        await ReadAsync(await Sam.Put($"{Path}/recipes/{recipeId}", body));
    }

    public async Task<Guid> AddEaterAsync(string name, string? allergicTo = null)
    {
        var eater = await CreateAsync($"{Path}/eaters", new { name });
        if (allergicTo is not null)
            await SetAllergyAsync(eater, allergicTo);
        return eater;
    }

    public async Task SetAllergyAsync(Guid eater, string food) =>
        await ReadAsync(
            await Sam.Put(
                $"{Path}/eaters/{eater}/foods",
                new { foods = new[] { new { food, kind = "Allergy" } } }
            )
        );

    public Task<Guid> CreateCookbookAsync(string name) =>
        CreateAsync($"{Path}/cookbooks", new { name });

    public async Task PutInCookbookAsync(Guid cookbook, Guid recipe) =>
        await ReadAsync(await Sam.Put($"{Path}/cookbooks/{cookbook}/recipes/{recipe}"));

    public async Task CookAsync(Guid recipe, string day, params Guid[] eaters) =>
        await ReadAsync(
            await Sam.Post(
                $"{Path}/recipes/{recipe}/cook-log",
                new
                {
                    cookedOn = day,
                    note = "Good.",
                    verdicts = eaters.Select(eaterId => new { eaterId, verdict = "Liked" }),
                }
            )
        );

    /// <summary>Adds a photo and waits until it is ready.</summary>
    public async Task AddPhotoAsync(Guid recipeId)
    {
        var file = new ByteArrayContent(ImageFixtures.Read("portrait-1536.jpg"));
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        var accepted = await Sam.Put(
            $"{Path}/recipes/{recipeId}/photo",
            new MultipartFormDataContent { { file, "file", "photo.jpg" } }
        );
        if (accepted.StatusCode != HttpStatusCode.Accepted)
            throw new InvalidOperationException($"The photo was answered {accepted.StatusCode}.");

        var until = DateTimeOffset.UtcNow.AddSeconds(180);
        while (true)
        {
            var recipe = await ReadAsync(await Sam.Get($"{Path}/recipes/{recipeId}"));
            if (recipe.GetProperty("photo").GetProperty("state").GetString() == "Ready")
                return;
            if (DateTimeOffset.UtcNow > until)
                throw new TimeoutException("The photo was not ready after 180 seconds.");
            await Task.Delay(500);
        }
    }

    public void Dispose()
    {
        Sam?.Dispose();
        Alex?.Dispose();
    }

    private async Task<Guid> CreateAsync(string path, object body) =>
        (await ReadAsync(await Sam.Post(path, body))).GetProperty("id").GetGuid();

    private Task<Guid> CreatePastaAsync()
    {
        var boil = Guid.NewGuid();
        var pour = Guid.NewGuid();
        return CreateAsync(
            $"{Path}/recipes",
            new
            {
                title = "Pasta",
                yield = new { amount = new { numerator = 4, denominator = 1 }, unit = "servings" },
                tags = new[] { "Dinner", "Quick" },
                notes = new[] { "Salt the water.", "Keep a cup of it." },
                ingredientGroups = new object[]
                {
                    new
                    {
                        name = "Base",
                        lines = new object[]
                        {
                            new { text = "200 g spaghetti", @ref = boil },
                            new
                            {
                                text = "200 g milk",
                                quantity = new { numerator = 200, denominator = 1 },
                                unit = "g",
                                @ref = pour,
                            },
                            new { text = "a pinch of moonberry dust" },
                        },
                    },
                    new
                    {
                        name = "Topping",
                        lines = new object[]
                        {
                            new { text = "the sauce", subRecipeId = Sauce },
                            new { text = "some love" },
                        },
                    },
                },
                stepGroups = new object[]
                {
                    new
                    {
                        name = "Boil",
                        steps = new object[]
                        {
                            new
                            {
                                text = "Boil the spaghetti in milk.",
                                links = new object[]
                                {
                                    new
                                    {
                                        lineRef = boil,
                                        start = 9,
                                        length = 9,
                                    },
                                    new
                                    {
                                        lineRef = pour,
                                        start = 22,
                                        length = 4,
                                    },
                                },
                            },
                        },
                    },
                    new { name = "Serve", steps = new[] { new { text = "Pour over." } } },
                },
            }
        );
    }
}
