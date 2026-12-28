using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using FluentResults;
using KungFood.Application.PublicCookbooks;
using KungFood.Application.PublicRecipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.Images;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;

namespace KungFood.Web.Tests;

/// <summary>
/// A recipe's own public page and nothing behind it: each answer is stubbed at the bus (EdgeOnlySite). The page is the one a cookbook's
/// recipe has, so what it shows of a recipe is tested in PublicCookbookPagesOverTheApi; here is what differs, its headers and its refusals.
/// </summary>
public partial class PublicRecipePagesOverTheApi
{
    private static readonly string Token = new('t', 43);
    private static readonly Guid PieId = Guid.NewGuid();
    private static readonly DateTimeOffset Day = new(2026, 12, 28, 9, 30, 0, TimeSpan.Zero);
    private const string Origin = StubbedWebRootSite.Origin;

    [GeneratedRegex("<style>(.*?)</style>", RegexOptions.Singleline)]
    private static partial Regex MatchStyleBlock();

    private static Recipe CreateBareRecipe() => new(PieId, "Apple pie", [], [], Day, Day, 1);

    private static RecipePhoto CreatePhoto() =>
        new(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            PieId,
            new BlobId(Guid.NewGuid()),
            ImageFormat.Jpeg,
            1600,
            1200,
            RecipePhotoState.Ready,
            Guid.NewGuid(),
            Day,
            Variants:
            [
                new PhotoVariant(
                    640,
                    640,
                    480,
                    PhotoVariantFormat.WebP,
                    new BlobId(Guid.NewGuid()),
                    10
                ),
            ]
        );

    private static void StubLinkedRecipe(EdgeOnlySite site, Recipe recipe) =>
        site
            .Bus.WhenInvokedMessageOf<ReadLinkedRecipe>(q => q.Token == Token)
            .RespondWith(Result.Ok(new PublicRecipePage(null, recipe, "{}")));

    [Test]
    public async Task The_page_names_and_links_to_no_cookbook_and_a_bare_recipe_is_previewed_as_a_recipe()
    {
        using var site = new EdgeOnlySite();
        StubLinkedRecipe(site, CreateBareRecipe() with { Photo = CreatePhoto() });
        var request = new HttpRequestMessage(HttpMethod.Get, $"/r/{Token}");
        request.Headers.Host = "evil.example";

        var response = await site.CreateClient().SendAsync(request);
        var html = await response.Content.ReadAsStringAsync();

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(response.Content.Headers.ContentType?.ToString())
            .IsEqualTo("text/html; charset=utf-8");
        await Assert.That(html).Contains("<h1>Apple pie</h1>");
        await Assert.That(html).DoesNotContain("<nav").And.DoesNotContain("href=\"/c/");
        await Assert.That(html).Contains("<meta property=\"og:description\" content=\"A recipe\"");
        await Assert
            .That(html)
            .Contains($"<meta property=\"og:url\" content=\"{Origin}/r/{Token}\"");
        await Assert
            .That(html)
            .Contains(
                $"<meta property=\"og:image\" content=\"{Origin}/r/{Token}/photo/640.webp?v=11111111111111111111111111111111\""
            )
            .And.Contains($"/r/{Token}/photo/640.webp?v=11111111111111111111111111111111 640w");
        await Assert.That(html).DoesNotContain("evil.example");
        var sent = site.Bus.Invoked.Select(e => ((Wolverine.Envelope)e).Message);
        await Assert
            .That(sent.OfType<ReadLinkedRecipe>().Single())
            .IsEqualTo(new ReadLinkedRecipe(Token, Origin));
    }

    [Test]
    public async Task The_page_sends_the_public_headers_and_a_head_request_answers_like_a_get()
    {
        using var site = new EdgeOnlySite();
        StubLinkedRecipe(site, CreateBareRecipe());

        foreach (var method in new[] { HttpMethod.Get, HttpMethod.Head })
        {
            var response = await site.CreateClient()
                .SendAsync(new HttpRequestMessage(method, $"/r/{Token}"));
            var style = MatchStyleBlock()
                .Match(await response.Content.ReadAsStringAsync())
                .Groups[1]
                .Value;

            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
            await Assert
                .That(response.Headers.GetValues("X-Robots-Tag"))
                .IsEquivalentTo(["noindex, nofollow"]);
            await Assert
                .That(response.Headers.GetValues("Referrer-Policy"))
                .IsEquivalentTo(["no-referrer"]);
            await Assert
                .That(response.Headers.GetValues("X-Content-Type-Options"))
                .IsEquivalentTo(["nosniff"]);
            await Assert
                .That(response.Headers.CacheControl!.ToString())
                .IsEqualTo("no-cache, private");
            if (method == HttpMethod.Get)
                await Assert
                    .That(response.Headers.GetValues("Content-Security-Policy").Single())
                    .Contains(
                        $"style-src 'sha256-{Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(style)))}'"
                    );
        }
    }

    [Test]
    public async Task A_link_that_opens_nothing_and_any_other_address_under_r_are_the_same_404_page()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<ReadLinkedRecipe>()
            .RespondWith(Result.Fail<PublicRecipePage>(new NoSuchPublicPage()));
        site.Bus.WhenInvokedMessageOf<ReadLinkedRecipePhotoImage>()
            .RespondWith(Result.Fail<Blob>(new NoSuchPublicPage()));
        var pages = new List<string>();

        foreach (
            var path in new[]
            {
                $"/r/{Token}",
                $"/r/{Token}/photo/640.webp",
                $"/r/{Token}/{PieId}",
                "/r/no/such/page",
                "/r/",
            }
        )
        {
            var response = await site.CreateClient().GetAsync(path);

            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
            await Assert.That(response.Headers.CacheControl!.ToString()).IsEqualTo("no-store");
            pages.Add(await response.Content.ReadAsStringAsync());
        }

        await Assert.That(pages.Distinct().Count()).IsEqualTo(1);
        await Assert.That(pages[0]).Contains("This page is not here");
    }

    [Test]
    public async Task A_photo_is_the_image_with_the_long_cache_of_a_shared_photo()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<ReadLinkedRecipePhotoImage>(q =>
                q.Token == Token && q.Variant == "640.avif"
            )
            .RespondWith(Result.Ok(new Blob([1, 2, 3], "image/avif")));

        var response = await site.CreateClient().GetAsync($"/r/{Token}/photo/640.avif?v=abc");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("image/avif");
        await Assert
            .That(await response.Content.ReadAsByteArrayAsync())
            .IsEquivalentTo(new byte[] { 1, 2, 3 });
        await Assert
            .That(response.Headers.CacheControl!.ToString().Split(", "))
            .IsEquivalentTo(["private", "max-age=31536000", "immutable"]);
        await Assert
            .That(response.Headers.GetValues("X-Robots-Tag"))
            .IsEquivalentTo(["noindex, nofollow"]);
    }
}
