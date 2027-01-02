using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Contracts;
using KungFood.Domain.Recipes;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Options;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>A household's recipes.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/recipes")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class RecipesController(IMessageBus bus, IOptions<JsonOptions> json) : ControllerBase
{
    /// <summary>Lists the household's recipes, or searches them.</summary>
    /// <remarks>
    /// With a non-blank `q` (trimmed, at most 200 characters) only the recipes that match it are listed, at most 200: the first by `sort`, best first without it.
    /// A recipe matches when its title, ingredient lines, notes or steps hold the words of `q` in any form ("tomatoes" finds "tomato"),
    /// or when its title or ingredient lines hold a word that nearly spells one, ignoring accents and case. A result whose match is not in
    /// the title says where in `match`. Quotes and a leading minus in `q` work as in a web search; nothing typed is a syntax error.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="q">What to search for. Absent or blank lists every recipe.</param>
    /// <param name="tag">A tag the recipes must have; repeat it for several, at most 10. A recipe is listed only when it has all of them. Tags are compared ignoring case and accents. With `q`, the search runs within the recipes that have the tags.</param>
    /// <param name="cookbook">A cookbook's id; only the recipes in it are listed, together with `q` and `tag`.</param>
    /// <param name="sort">The order of a search, ignoring case: `name`, `name-desc`, `newest` (added last first) or `edited` (saved last first). It decides which matches are returned and in what order. Anything else is best match. Without `q` it does nothing.</param>
    /// <response code="200">The recipes by title, or the matches in the order of `sort`, best first without it.</response>
    /// <response code="400">The search is longer than 200 characters once trimmed, or more than 10 tags were given.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it, or `cookbook` is not a cookbook of the household.</response>
    [HttpGet(Name = "ListRecipes")]
    [ProducesResponseType<IReadOnlyList<RecipeListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<RecipeListItem>>> List(
        Guid householdId,
        [FromQuery] string? q,
        [FromQuery] string[]? tag,
        [FromQuery] Guid? cookbook,
        [FromQuery] string? sort,
        CancellationToken cancellationToken
    )
    {
        var order = sort?.ToLowerInvariant() switch
        {
            "name" => RecipeSearchOrder.Title,
            "name-desc" => RecipeSearchOrder.TitleDescending,
            "newest" => RecipeSearchOrder.Newest,
            "edited" => RecipeSearchOrder.RecentlyEdited,
            _ => RecipeSearchOrder.BestMatch,
        };
        var listed = await bus.InvokeAsync<Result<IReadOnlyList<RecipeListing>>>(
            new ListRecipes(HttpContext.GetCaller(), q, tag, cookbook, order),
            cancellationToken
        );
        return listed.IsSuccess
            ? Ok((IReadOnlyList<RecipeListItem>)[.. listed.Value.Select(r => r.ToListItem())])
            : ToRefusal(listed);
    }

    /// <summary>Lists every recipe of the household with its stamp.</summary>
    /// <remarks>
    /// A stamp covers what the copy of the recipe holds for the signed-in person, so a client that keeps copies reads again only
    /// the recipes whose stamp differs from the one it has. A release of the server may change every stamp.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The stamps, last saved first, then by id.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpGet("stamps", Name = "ListRecipeStamps")]
    [ProducesResponseType<IReadOnlyList<RecipeStampItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<RecipeStampItem>>> ListStamps(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<IReadOnlyList<RecipeCopy>>>(
            new ListRecipeCopies(HttpContext.GetCaller()),
            cancellationToken
        );
        return read.IsSuccess
            ? Ok(
                (IReadOnlyList<RecipeStampItem>)
                    [
                        .. read.Value.Select(copy =>
                        {
                            var detail = copy.ToDetail(json.Value.JsonSerializerOptions);
                            return new RecipeStampItem(detail.Id, detail.Stamp);
                        }),
                    ]
            )
            : ToRefusal(read);
    }

    /// <summary>Reads many recipes at once, each with its stamp.</summary>
    /// <remarks>
    /// `recipe` is what reading the recipe answers, and `listing` its item in the recipe list for the signed-in person.
    /// An id the household does not have is left out.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="id">A recipe's id; repeat it for several, at most 50 different ones.</param>
    /// <response code="200">The recipes in the order asked, each once; empty when none is asked for.</response>
    /// <response code="400">More than 50 different ids were given, or one is not an id.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpGet("copies", Name = "ListRecipeCopies")]
    [ProducesResponseType<IReadOnlyList<RecipeCopyDetail>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<RecipeCopyDetail>>> ListCopies(
        Guid householdId,
        [FromQuery] Guid[]? id,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<IReadOnlyList<RecipeCopy>>>(
            new ListRecipeCopies(HttpContext.GetCaller(), id ?? []),
            cancellationToken
        );
        return read.IsSuccess
            ? Ok(
                (IReadOnlyList<RecipeCopyDetail>)
                    [.. read.Value.Select(c => c.ToDetail(json.Value.JsonSerializerOptions))]
            )
            : ToRefusal(read);
    }

    /// <summary>Lists the tags in use on the household's recipes.</summary>
    /// <remarks>
    /// Each tag is one entry however its recipes spell it (case and accents ignored), with the spelling of the most recently created recipe that has it,
    /// and how many recipes have it. Most used first, then by label.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The tags, most used first.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpGet("tags", Name = "ListRecipeTags")]
    [ProducesResponseType<IReadOnlyList<RecipeTagItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<RecipeTagItem>>> ListTags(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        var tags = await bus.InvokeAsync<IReadOnlyList<RecipeTagCount>>(
            new ListRecipeTags(HttpContext.GetCaller()),
            cancellationToken
        );
        return Ok(
            (IReadOnlyList<RecipeTagItem>)[.. tags.Select(t => new RecipeTagItem(t.Label, t.Count))]
        );
    }

    /// <summary>Asks a model to suggest tags for a recipe.</summary>
    /// <remarks>
    /// It costs money and saves nothing but the household's recorded model usage. The model is given the texts sent, which need not be saved, cut to bounds,
    /// and the household's 200 most used tags. Code guards the answer: the household's tags first, in its spelling, then new ones; 1 to 5, never one the
    /// recipe has and never past its 20 tags. A recipe with 20 tags is answered empty and no model is asked.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="request">The title, ingredient lines, steps and tags of the recipe as it stands.</param>
    /// <response code="200">The suggested tags, each with whether it is new to the household.</response>
    /// <response code="400">The title is blank (`recipe-invalid`), or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    /// <response code="429">The household has spent its model budget for the month (`model-budget-spent`), or every household together has reached the server's model ceiling (`model-ceiling-reached`); the model was not asked.</response>
    /// <response code="502">The model did not answer in the form asked for, or no tag it answered could be used (`model-answer-not-usable`).</response>
    /// <response code="503">No model is available (`model-unavailable`), or the household's own AI key cannot be used (`household-model-key-not-usable`).</response>
    [HttpPost("tag-suggestions", Name = "SuggestRecipeTags")]
    [ProducesResponseType<RecipeTagSuggestionsDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status429TooManyRequests,
        Problems.ContentType
    )]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status503ServiceUnavailable,
        Problems.ContentType
    )]
    public async Task<ActionResult<RecipeTagSuggestionsDetail>> SuggestTags(
        Guid householdId,
        RecipeTagSuggestionRequest request,
        CancellationToken cancellationToken
    )
    {
        var suggested = await bus.InvokeAsync<Result<IReadOnlyList<SuggestedRecipeTag>>>(
            request.ToQuery(HttpContext.GetCaller()),
            cancellationToken
        );
        return suggested.IsSuccess ? Ok(suggested.Value.ToDetail()) : ToRefusal(suggested);
    }

    /// <summary>Renames a tag on every recipe of the household that has it, or merges it into another tag.</summary>
    /// <remarks>
    /// Each recipe that has the tag gets the new name in the same place and is saved as a new version, so its history shows the old tag removed and the new one added.
    /// When another tag already has the new name, ignoring case and accents, the two become one: each recipe has the surviving tag once, with its existing spelling.
    /// Other households' tags are not touched.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="request">The tag to rename and its new name.</param>
    /// <response code="200">The tag as it is now, with how many recipes have it.</response>
    /// <response code="400">The new name is blank, over 40 characters, or has a comma or a control character.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no recipe of it has the tag.</response>
    /// <response code="409">A recipe was changed by someone else while the tag was being renamed. Ask again to finish.</response>
    [HttpPost("tags/rename", Name = "RenameRecipeTag")]
    [ProducesResponseType<RecipeTagItem>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<RecipeTagItem>> RenameTag(
        Guid householdId,
        TagRename request,
        CancellationToken cancellationToken
    )
    {
        var renamed = await bus.InvokeAsync<Result<RecipeTagCount>>(
            new RenameTag(HttpContext.GetCaller(), request.From ?? "", request.To ?? ""),
            cancellationToken
        );
        return renamed.IsSuccess
            ? Ok(new RecipeTagItem(renamed.Value.Label, renamed.Value.Count))
            : ToRefusal(renamed);
    }

    /// <summary>Reads one recipe with its groups, lines and steps.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="200">The recipe, its groups, lines and steps in order.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it.</response>
    [HttpGet("{recipeId:guid}", Name = "GetRecipe")]
    [ProducesResponseType<RecipeDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<RecipeDetail>> Get(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<Recipe>>(
            new GetRecipe(HttpContext.GetCaller(), recipeId),
            cancellationToken
        );
        return read.IsSuccess ? Ok(read.Value.ToDetail()) : ToRefusal(read);
    }

    /// <summary>Creates a recipe from parts the caller has already structured.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <remarks>
    /// With an `importId` the recipe is saved from that import: it is made from the parts sent, which the member has reviewed, and carries the import's provenance.
    /// Provenance is never taken from the request. The import records that it was saved and as which recipe.
    /// If the import holds a kept copy of its page's photo, the recipe's photo is that copy (processing, then ready) unless `keepPhoto` is false. A photo still being fetched when the recipe is saved is dropped.
    /// </remarks>
    /// <param name="request">The title, ingredient groups and step groups. A step may link ingredient lines by span, naming each line by the `ref` of a line in this request. Optionally the import to save from.</param>
    /// <response code="201">The new recipe.</response>
    /// <response code="400">A part is missing or not valid; the problem's field names it. Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household or the signed-in account is not a member of it, or the household has no import with the given id.</response>
    /// <response code="409">The import has no draft, or a recipe was already saved from it. Nothing was saved.</response>
    [HttpPost(Name = "CreateRecipe")]
    [ProducesResponseType<RecipeDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<RecipeDetail>> Create(
        Guid householdId,
        NewRecipe request,
        CancellationToken cancellationToken
    )
    {
        var created = await bus.InvokeAsync<Result<Recipe>>(
            request.ToCommand(HttpContext.GetCaller()),
            cancellationToken
        );
        return created.IsSuccess
            ? CreatedAtRoute(
                "GetRecipe",
                new { householdId, recipeId = created.Value.Id },
                created.Value.ToDetail()
            )
            : ToRefusal(created);
    }

    /// <summary>Replaces a recipe's title, ingredient groups, lines and steps, in the order given.</summary>
    /// <remarks>
    /// A group, line or step that carries the id of one in this recipe keeps that id and may move to another group or place.
    /// One without an id is new. One the request leaves out is removed.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="request">The version the edit started from, the title, ingredient groups and step groups.</param>
    /// <response code="200">The updated recipe, with the next version.</response>
    /// <response code="400">A part is missing or not valid, or an id is not one of this recipe's or is used twice; the problem's field names it.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it.</response>
    /// <response code="409">The recipe changed since the version the edit started from. Read it again and redo the edit.</response>
    [HttpPut("{recipeId:guid}", Name = "UpdateRecipe")]
    [ProducesResponseType<RecipeDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<RecipeDetail>> Update(
        Guid householdId,
        Guid recipeId,
        RecipeUpdate request,
        CancellationToken cancellationToken
    )
    {
        var updated = await bus.InvokeAsync<Result<Recipe>>(
            request.ToCommand(HttpContext.GetCaller(), recipeId),
            cancellationToken
        );
        return updated.IsSuccess ? Ok(updated.Value.ToDetail()) : ToRefusal(updated);
    }

    /// <summary>Lists the saves of a recipe, newest first.</summary>
    /// <remarks>Every save is a version. A recipe saved before history was kept has an empty list.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="200">The saves with who made each and when, newest first.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it.</response>
    [HttpGet("{recipeId:guid}/versions", Name = "ListRecipeVersions")]
    [ProducesResponseType<IReadOnlyList<RecipeVersionSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<RecipeVersionSummary>>> ListVersions(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var listed = await bus.InvokeAsync<Result<IReadOnlyList<RecipeVersionListing>>>(
            new ListRecipeVersions(HttpContext.GetCaller(), recipeId),
            cancellationToken
        );
        return listed.IsSuccess
            ? Ok((IReadOnlyList<RecipeVersionSummary>)[.. listed.Value.Select(v => v.ToSummary())])
            : ToRefusal(listed);
    }

    /// <summary>Tells what changed in a recipe from one saved version to another, in recipe terms.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="version">The version to compare to.</param>
    /// <param name="since">The version to compare from.</param>
    /// <response code="200">The changes from <c>since</c> to <c>version</c>; empty when they match.</response>
    /// <response code="400">The <c>since</c> version is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, no such recipe in it, or the recipe has no saved version with one of those numbers.</response>
    [HttpGet("{recipeId:guid}/versions/{version:int}/changes", Name = "ListRecipeVersionChanges")]
    [ProducesResponseType<IReadOnlyList<RecipeChangeDetail>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<RecipeChangeDetail>>> ListVersionChanges(
        Guid householdId,
        Guid recipeId,
        int version,
        [FromQuery] [BindRequired] int since,
        CancellationToken cancellationToken
    )
    {
        var compared = await bus.InvokeAsync<Result<IReadOnlyList<RecipeChange>>>(
            new CompareRecipeVersions(HttpContext.GetCaller(), recipeId, since, version),
            cancellationToken
        );
        return compared.IsSuccess
            ? Ok((IReadOnlyList<RecipeChangeDetail>)[.. compared.Value.Select(c => c.ToDetail())])
            : ToRefusal(compared);
    }

    /// <summary>Makes a recipe match one of its saved versions and saves that as a new version.</summary>
    /// <remarks>The restored parts keep the ids they had in that version.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="version">The saved version to restore.</param>
    /// <param name="request">The version the caller last saw.</param>
    /// <response code="200">The restored recipe, with the next version.</response>
    /// <response code="400">The version the caller last saw is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, no such recipe in it, or the recipe has no saved version with that number.</response>
    /// <response code="409">The recipe changed since the version the caller last saw. Read it again and decide again.</response>
    [HttpPost("{recipeId:guid}/versions/{version:int}/restore", Name = "RestoreRecipeVersion")]
    [ProducesResponseType<RecipeDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<RecipeDetail>> RestoreVersion(
        Guid householdId,
        Guid recipeId,
        int version,
        RecipeRestore request,
        CancellationToken cancellationToken
    )
    {
        var restored = await bus.InvokeAsync<Result<Recipe>>(
            new RestoreRecipeVersion(HttpContext.GetCaller(), recipeId, version, request.Version),
            cancellationToken
        );
        return restored.IsSuccess ? Ok(restored.Value.ToDetail()) : ToRefusal(restored);
    }

    /// <summary>Deletes a recipe with its history.</summary>
    /// <remarks>
    /// The recipe's groups, lines, steps, links and saved versions go with it. A recipe saved from an import also takes the page that import kept;
    /// the import stays as a record in the state recipe deleted, with who deleted the recipe and when. Nothing asks for confirmation here: the caller does.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="204">The recipe is deleted.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it, including one that was already deleted.</response>
    [HttpDelete("{recipeId:guid}", Name = "DeleteRecipe")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> Delete(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var deleted = await bus.InvokeAsync<Result>(
            new DeleteRecipe(HttpContext.GetCaller(), recipeId),
            cancellationToken
        );
        return deleted.IsSuccess ? NoContent() : ToRefusal(deleted);
    }

    /// <summary>Records that the signed-in person opened a recipe now.</summary>
    /// <remarks>Only the person's own list carries the time, as `lastViewedAt`. One time is kept for each recipe, the latest.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="200">The time now stored.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it.</response>
    [HttpPut("{recipeId:guid}/view", Name = "RecordRecipeView")]
    [ProducesResponseType<RecipeViewDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<RecipeViewDetail>> RecordView(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var recorded = await bus.InvokeAsync<Result<DateTimeOffset>>(
            new RecordRecipeView(HttpContext.GetCaller(), recipeId),
            cancellationToken
        );
        return recorded.IsSuccess ? Ok(new RecipeViewDetail(recorded.Value)) : ToRefusal(recorded);
    }

    private ActionResult ToRefusal(ResultBase result)
    {
        switch (result.Errors[0])
        {
            case RecipeInvalid or RecipeTagInvalid or RecipeVersionConflict:
                var saving = RecipeRefusals.ToProblem(result.Errors[0])!;
                return StatusCode(saving.Status!.Value, saving);
            case TagNameInvalid refusal:
                var nameProblem = Problems.TagNameInvalid.CreateProblemDetails(
                    $"The new tag name is not valid: {RecipeRefusals.DescribeTagProblem(refusal.Problem)}."
                );
                nameProblem.Extensions["reason"] = RecipeRefusals.GetTagReasonCode(refusal.Problem);
                return StatusCode(Problems.TagNameInvalid.Status, nameProblem);
            case NoSuchTag:
                return StatusCode(
                    Problems.NoSuchTag.Status,
                    Problems.NoSuchTag.CreateProblemDetails(
                        "No recipe in this household has that tag."
                    )
                );
            case TooManyTagFilters:
                return StatusCode(
                    Problems.RecipeTagFilterTooMany.Status,
                    Problems.RecipeTagFilterTooMany.CreateProblemDetails(
                        $"A list can be filtered by at most {RecipeTags.FilterMax} tags."
                    )
                );
            case TooManyRecipeCopies:
                return StatusCode(
                    Problems.RecipeCopiesTooMany.Status,
                    Problems.RecipeCopiesTooMany.CreateProblemDetails(
                        $"At most {RecipeRules.CopiesMax} recipes can be read at once."
                    )
                );
            case NoSuchCookbook:
                return StatusCode(
                    Problems.NoSuchCookbook.Status,
                    Problems.NoSuchCookbook.CreateProblemDetails(
                        "There is no cookbook with that id in this household."
                    )
                );
            case NoSuchRecipe:
                return StatusCode(
                    Problems.NoSuchRecipe.Status,
                    Problems.NoSuchRecipe.CreateProblemDetails(
                        "There is no recipe with that id in this household."
                    )
                );
            case NoSuchImport:
                return StatusCode(
                    Problems.NoSuchImport.Status,
                    Problems.NoSuchImport.CreateProblemDetails(
                        "There is no import with that id in this household."
                    )
                );
            case ImportHasNoDraft:
                return StatusCode(
                    Problems.ImportHasNoDraft.Status,
                    Problems.ImportHasNoDraft.CreateProblemDetails(
                        "The import has no draft to save a recipe from."
                    )
                );
            case ImportAlreadySaved:
                return StatusCode(
                    Problems.ImportAlreadySaved.Status,
                    Problems.ImportAlreadySaved.CreateProblemDetails(
                        "A recipe was already saved from that import."
                    )
                );
            case NoSuchRecipeVersion:
                return StatusCode(
                    Problems.NoSuchRecipeVersion.Status,
                    Problems.NoSuchRecipeVersion.CreateProblemDetails(
                        "The recipe has no saved version with that number."
                    )
                );
            case SearchTooLong:
                return StatusCode(
                    Problems.RecipeSearchTooLong.Status,
                    Problems.RecipeSearchTooLong.CreateProblemDetails(
                        $"A search can be at most {RecipeRules.SearchMaxLength} characters."
                    )
                );
            default:
                return ModelRefusals.ToProblem(result.Errors[0]) is { Status: { } status } model
                    ? StatusCode(status, model)
                    : StatusCode(StatusCodes.Status500InternalServerError);
        }
    }
}
