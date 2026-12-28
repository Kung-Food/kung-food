using FluentResults;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Application.Storage;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.Blobs;
using KungFood.Domain.Images;
using KungFood.Domain.Imports;
using KungFood.Domain.RecipePhotos;

namespace KungFood.Web.Tests;

/// <summary>
/// The tool that gives a recipe its photo from the web, and the photo get_recipe tells of, with nothing behind them (EdgeOnlySite).
/// What is copied and stored is tested on Postgres, in KungFood.Integration.Tests/RecipePhotos; which tokens are offered the tool, in
/// McpSavingARecipeOverTheApi.
/// </summary>
public class McpSettingARecipePhotoOverTheApi
{
    private const string Tool = "set_recipe_photo";

    private static readonly Guid Soup = Guid.NewGuid();
    private static readonly Uri Picture = new("https://recipes.example/img/soup.jpg");

    private static McpSite CreateSite(out string token)
    {
        var site = new McpSite();
        token = site.IssueToken(AccessTokenPermissions.ChangeRecipes);
        return site;
    }

    private static void Answer(McpSite site, bool replaced = false) =>
        site.Answer<CopyRecipePhoto>(
            Result.Ok(new RecipePhotoCopied(Soup, "Barley soup", replaced, Picture))
        );

    [Test]
    public async Task The_tool_is_listed_with_its_hints_inputs_and_output()
    {
        using var site = CreateSite(out var token);

        var listed = await site.ListToolsAsync(token);

        var tool = listed
            .Result.GetProperty("tools")
            .EnumerateArray()
            .Single(t => t.GetProperty("name").GetString() == Tool);
        await Assert.That(tool.GetProperty("title").GetString()).IsEqualTo("Set a recipe's photo");
        var hints = tool.GetProperty("annotations");
        await Assert.That(hints.GetProperty("readOnlyHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("destructiveHint").GetBoolean()).IsTrue();
        await Assert.That(hints.GetProperty("idempotentHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("openWorldHint").GetBoolean()).IsTrue();
        await Assert.That(tool.TryGetProperty("outputSchema", out _)).IsTrue();
        var schema = tool.GetProperty("inputSchema");
        await Assert
            .That(schema.GetProperty("properties").EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["id", "photoUrl", "pageUrl", "confirm"]);
        await Assert
            .That(schema.GetProperty("required").EnumerateArray().Select(p => p.GetString()!))
            .IsEquivalentTo(["id"]);
    }

    [Test]
    public async Task A_pictures_address_is_sent_for_the_tokens_household_and_the_answer_says_to_check_the_photo()
    {
        using var site = CreateSite(out var token);
        Answer(site);

        var answer = await site.CallAsync(
            token,
            Tool,
            new
            {
                id = Soup,
                photoUrl = Picture.AbsoluteUri,
                pageUrl = " ",
            }
        );

        var sent = site.FindSent<CopyRecipePhoto>().Single();
        await Assert.That(sent.Caller.HouseholdId).IsEqualTo(site.Household);
        await Assert.That(sent.Caller.AccountId).IsEqualTo(site.Account);
        await Assert
            .That((sent.RecipeId, sent.Address, sent.IsPage, sent.Confirm))
            .IsEqualTo((Soup, Picture.AbsoluteUri, false, false));
        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        var recipeUrl = answer.Structured.GetProperty("recipeUrl").GetString()!;
        await Assert.That(recipeUrl).EndsWith($"/recipes/{Soup}");
        await Assert
            .That(answer.Text)
            .IsEqualTo(
                $"The recipe \"Barley soup\" (id {Soup}) has a new photo from {Picture}. It is being prepared and shows in the app in a moment. You have not seen it, so ask the person to check it at {recipeUrl}."
            );
        await Assert.That(answer.Structured.GetProperty("recipeId").GetGuid()).IsEqualTo(Soup);
        await Assert
            .That(answer.Structured.GetProperty("title").GetString())
            .IsEqualTo("Barley soup");
        await Assert.That(answer.Structured.GetProperty("replaced").GetBoolean()).IsFalse();
        await Assert
            .That(answer.Structured.GetProperty("from").GetString())
            .IsEqualTo(Picture.AbsoluteUri);
    }

    [Test]
    public async Task A_pages_address_is_sent_as_a_page_with_the_confirmation_and_a_replaced_photo_is_told()
    {
        using var site = CreateSite(out var token);
        Answer(site, replaced: true);

        var answer = await site.CallAsync(
            token,
            Tool,
            new
            {
                id = Soup,
                pageUrl = "https://recipes.example/soup",
                confirm = true,
            }
        );

        var sent = site.FindSent<CopyRecipePhoto>().Single();
        await Assert
            .That((sent.Address, sent.IsPage, sent.Confirm))
            .IsEqualTo(("https://recipes.example/soup", true, true));
        await Assert.That(answer.Text).Contains($"from {Picture}, in place of the one it had.");
        await Assert.That(answer.Structured.GetProperty("replaced").GetBoolean()).IsTrue();
    }

    [Test]
    public async Task Both_addresses_or_neither_or_an_id_that_is_not_one_send_nothing()
    {
        using var site = CreateSite(out var token);

        var both = await site.CallAsync(
            token,
            Tool,
            new
            {
                id = Soup,
                photoUrl = Picture.AbsoluteUri,
                pageUrl = "https://recipes.example/soup",
            }
        );
        var neither = await site.CallAsync(token, Tool, new { id = Soup, photoUrl = "" });
        var badId = await site.CallAsync(
            token,
            Tool,
            new { id = "soup", photoUrl = Picture.AbsoluteUri }
        );

        await Assert.That(both.IsToolError).IsTrue();
        await Assert
            .That(both.Text)
            .IsEqualTo("Send photoUrl or pageUrl, not both. Nothing was changed.");
        await Assert.That(neither.IsToolError).IsTrue();
        await Assert.That(neither.Text).IsEqualTo("Send photoUrl or pageUrl. Nothing was changed.");
        await Assert.That(badId.IsToolError).IsTrue();
        await Assert.That(badId.Text).StartsWith("Nothing was changed: id must be a recipe id");
        await Assert.That(site.FindSent<CopyRecipePhoto>()).IsEmpty();
    }

    [Test]
    public async Task Each_refusal_is_a_tool_error_that_says_nothing_was_changed_and_what_to_do()
    {
        (IError Refusal, string Expected)[] refusals =
        [
            (new NoSuchRecipe(), "search_recipes"),
            (new RecipePhotoAddressInvalid(), "no user name, at most 2048 characters"),
            (new RecipeHasPhoto(), "cannot be brought back"),
            (new StorageQuotaReached(), "storage limit"),
            (CreatePageRefusal(ImportFailure.NothingReadable), "names no recipe photo"),
            (CreatePageRefusal(ImportFailure.BlockedAddress), "port that is not the standard one"),
            (CreatePageRefusal(ImportFailure.TooLarge), "page is larger"),
            (CreatePageRefusal(ImportFailure.NotAWebPage), "did not give a web page"),
            (CreatePageRefusal(ImportFailure.TimedOut), "page took too long"),
            (CreatePageRefusal(ImportFailure.Unreachable), "page's site could not be reached"),
            (CreatePageRefusal(ImportFailure.BadStatus), "error instead of the page"),
            (
                CreatePictureRefusal(ImportImageFailure.NotAnAddress),
                "not a web address that can be fetched"
            ),
            (
                CreatePictureRefusal(ImportImageFailure.BlockedAddress),
                "port that is not the standard one"
            ),
            (CreatePictureRefusal(ImportImageFailure.TooLarge), "larger than 15 MB"),
            (CreatePictureRefusal(ImportImageFailure.TimedOut), "picture took too long"),
            (
                CreatePictureRefusal(ImportImageFailure.Unreachable),
                "picture's site could not be reached"
            ),
            (CreatePictureRefusal(ImportImageFailure.BadStatus), "error instead of the picture"),
            (CreatePictureRefusal(ImportImageFailure.NotAnImage), "is a damaged one"),
            (CreatePictureRefusal(ImportImageFailure.Unsupported), "JPEG, PNG, WebP or HEIC"),
            (CreatePictureRefusal(ImportImageFailure.TooSmall), "under 200 pixels"),
            (CreatePictureRefusal(ImportImageFailure.Unavailable), "could not be copied"),
        ];

        foreach (var (refusal, expected) in refusals)
        {
            using var site = CreateSite(out var token);
            site.Answer<CopyRecipePhoto>(Result.Fail<RecipePhotoCopied>(refusal));

            var answer = await site.CallAsync(
                token,
                Tool,
                new { id = Soup, photoUrl = Picture.AbsoluteUri }
            );

            await Assert.That(answer.IsToolError).IsTrue().Because(expected);
            await Assert.That(answer.Text).StartsWith("Nothing was changed: ");
            await Assert.That(answer.Text).Contains(expected);
        }

        static IError CreatePageRefusal(ImportFailure reason) => new RecipePhotoPageNotRead(reason);
        static IError CreatePictureRefusal(ImportImageFailure reason) =>
            new RecipePhotoNotCopied(reason);
    }

    [Test]
    public async Task A_token_without_the_permission_is_refused_and_nothing_is_sent()
    {
        using var site = new McpSite();
        var token = site.IssueToken(
            AccessTokenRules.AllPermissions & ~AccessTokenPermissions.ChangeRecipes
        );

        var answer = await site.CallAsync(
            token,
            Tool,
            new { id = Soup, photoUrl = Picture.AbsoluteUri }
        );

        var error = answer.Message!.Value.GetProperty("error");
        await Assert.That(error.GetProperty("message").GetString()).Contains("forbidden");
        await Assert.That(site.FindSent<CopyRecipePhoto>()).IsEmpty();
    }

    [Test]
    public async Task Get_recipe_says_whether_the_recipe_has_a_photo_and_in_what_state()
    {
        (RecipePhotoState? State, string? Expected)[] cases =
        [
            (null, null),
            (RecipePhotoState.Processing, "preparing"),
            (RecipePhotoState.Ready, "ready"),
            (RecipePhotoState.Failed, "failed"),
        ];

        foreach (var (state, expected) in cases)
        {
            using var site = new McpSite();
            var recipe = McpRecipeFixtures.CreatePancakes();
            if (state is { } held)
                recipe = recipe with
                {
                    Photo = new RecipePhoto(
                        Guid.NewGuid(),
                        recipe.Id,
                        new BlobId(Guid.NewGuid()),
                        ImageFormat.Jpeg,
                        800,
                        600,
                        held,
                        Guid.NewGuid(),
                        DateTimeOffset.UnixEpoch
                    ),
                };
            site.Answer<GetScaledRecipe>(Result.Ok(McpRecipeFixtures.CreateScaledRecipe(recipe)));

            var answer = await site.CallAsync(
                site.IssueToken(),
                "get_recipe",
                new { id = recipe.Id }
            );

            await Assert
                .That(answer.Structured.GetProperty("photo").GetString())
                .IsEqualTo(expected);
            if (expected is null)
                await Assert.That(answer.Text).DoesNotContain("Photo:");
            else
                await Assert.That(answer.Text).Contains($"Photo: {expected}.");
        }
    }
}
