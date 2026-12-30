using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Models;
using KungFood.Application.Recipes;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Domain.Recipes;
using KungFood.Interactors.Models;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Recipes;

/// <summary>Lists tags, suggests them for a recipe and changes the tags of recipes.</summary>
[WolverineHandler]
public static class RecipeTagHandlers
{
    public static async Task<IReadOnlyList<RecipeTagCount>> Handle(
        ListRecipeTags query,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    ) => await recipes.ListTagsAsync(query.Caller.HouseholdId, cancellationToken);

    public static async Task<Result<IReadOnlyList<SuggestedRecipeTag>>> Handle(
        SuggestRecipeTags query,
        IRecipeRepository recipes,
        ModelCaller models,
        CancellationToken cancellationToken
    )
    {
        if (RecipeRules.CleanTitle(query.Title).Length == 0)
            return Result.Fail<IReadOnlyList<SuggestedRecipeTag>>(
                new RecipeInvalid("title", "is missing")
            );
        var current = RecipeTags.CleanAll(query.Tags);
        if (current.Count >= RecipeTags.Max)
            return Result.Ok<IReadOnlyList<SuggestedRecipeTag>>([]);

        var household = await recipes.ListTagsAsync(query.Caller.HouseholdId, cancellationToken);
        var asked = await models.AskAsync<RecipeTagSuggestionAnswer>(
            query.Caller,
            ModelCapability.SuggestRecipeTags,
            RecipeTagSuggestionPrompt.Instructions,
            RecipeTagSuggestionPrompt.BuildInput(query, household),
            cancellationToken
        );
        if (asked.IsFailed)
            return asked.ToResult<IReadOnlyList<SuggestedRecipeTag>>();

        var suggested = RecipeTagSuggestions.GuardAnswer(household, current, asked.Value.Value);
        return suggested.Count == 0
            ? Result.Fail<IReadOnlyList<SuggestedRecipeTag>>(
                new ModelAnswerNotUsable("no suggested tag can be used")
            )
            : Result.Ok(suggested);
    }

    public static async Task<Result<RecipeTagCount>> Handle(
        RenameTag command,
        IRecipeRepository recipes,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (RecipeTags.FindNameFault(command.To) is { } fault)
            return Result.Fail<RecipeTagCount>(new TagNameInvalid(fault));
        var to = RecipeTags.Clean(command.To)!;
        var fromKey = TagKey.BuildTagKey(command.From);
        var toKey = TagKey.BuildTagKey(to);

        var inUse = await recipes.ListTagsAsync(householdId, cancellationToken);
        if (inUse.All(t => TagKey.BuildTagKey(t.Label) != fromKey))
            return Result.Fail<RecipeTagCount>(new NoSuchTag());
        if (
            toKey != fromKey
            && inUse.FirstOrDefault(t => TagKey.BuildTagKey(t.Label) == toKey) is { } kept
        )
            to = kept.Label;

        foreach (
            var listed in await recipes.ListAsync(householdId, [fromKey], null, cancellationToken)
        )
        {
            var renamed = await SaveTagsAsync(
                recipes,
                clock,
                command.Caller,
                listed.Id,
                tags => Result.Ok(RecipeTags.Rename(tags, fromKey, to)),
                cancellationToken
            );
            if (renamed.IsFailed)
                return renamed.ToResult<RecipeTagCount>();
        }

        return Result.Ok(
            (await recipes.ListTagsAsync(householdId, cancellationToken)).FirstOrDefault(t =>
                TagKey.BuildTagKey(t.Label) == toKey
            ) ?? new RecipeTagCount(to, 0)
        );
    }

    public static async Task<Result<int>> Handle(
        AddSuggestedCookbookTags command,
        ICookbookRepository cookbooks,
        IRecipeRepository recipes,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await cookbooks.FindAsync(householdId, command.CookbookId, cancellationToken)
            is not { } cookbook
        )
            return Result.Fail<int>(new NoSuchCookbook());
        if (!CookbookRules.IsTagSuggestionFor(command.Tags, cookbook))
            return Result.Fail<int>(new SuggestedTagsMismatch());
        foreach (var tag in command.Tags)
            if (RecipeTags.FindNameFault(tag.Label) is { } fault)
                return Result.Fail<int>(new TagNameInvalid(fault));

        var labelsFor = new Dictionary<Guid, List<string>>();
        var sent = new Dictionary<string, string>();
        foreach (var tag in command.Tags)
        {
            var label = RecipeTags.Clean(tag.Label)!;
            label = sent.TryAdd(TagKey.BuildTagKey(label), label)
                ? label
                : sent[TagKey.BuildTagKey(label)];
            foreach (var id in tag.RecipeIds)
            {
                var labels = labelsFor.TryGetValue(id, out var held) ? held : labelsFor[id] = [];
                if (!labels.Contains(label))
                    labels.Add(label);
            }
        }

        var listings = (
            await recipes.ListAsync(householdId, cancellationToken: cancellationToken)
        ).ToDictionary(r => r.Id);
        if (
            labelsFor.Any(
                (recipe) =>
                    listings.TryGetValue(recipe.Key, out var listing)
                    && RecipeTags.Add(listing.Tags ?? [], recipe.Value) is null
            )
        )
            return Result.Fail<int>(new SuggestedTagsMismatch());

        var changed = 0;
        foreach (var recipeId in cookbook.RecipeIds.Where(labelsFor.ContainsKey))
        {
            var labels = labelsFor[recipeId];
            var saved = await SaveTagsAsync(
                recipes,
                clock,
                command.Caller,
                recipeId,
                tags =>
                    RecipeTags.Add(tags, labels) is { } added
                        ? Result.Ok(added)
                        : Result.Fail<IReadOnlyList<string>>(new SuggestedTagsMismatch()),
                cancellationToken
            );
            if (saved.IsFailed)
                return saved.ToResult<int>();
            if (saved.Value)
                changed++;
        }
        return Result.Ok(changed);
    }

    public static async Task<Result<RecipeTagsSet>> Handle(
        SetRecipeTags command,
        IRecipeRepository recipes,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var tags = RecipeFactsBuilder.BuildTags(command.Tags);
        if (tags.IsFailed)
            return tags.ToResult<RecipeTagsSet>();

        IReadOnlyList<string> before = [];
        var saved = await SaveTagsAsync(
            recipes,
            clock,
            command.Caller,
            command.RecipeId,
            current =>
            {
                before = current;
                return tags;
            },
            cancellationToken
        );
        if (saved.IsFailed)
            return saved.ToResult<RecipeTagsSet>();

        return
            await recipes.FindAsync(command.Caller.HouseholdId, command.RecipeId, cancellationToken)
                is { } recipe
            ? Result.Ok(
                new RecipeTagsSet(recipe.Id, recipe.Title, recipe.Version, recipe.Tags, before)
            )
            : Result.Fail<RecipeTagsSet>(new NoSuchRecipe());
    }

    /// <summary>Saves the recipe with the tags <paramref name="change"/> makes of its own, as its next version by the caller, read again up to three times. False when nothing changed.</summary>
    private static async Task<Result<bool>> SaveTagsAsync(
        IRecipeRepository recipes,
        TimeProvider clock,
        Caller caller,
        Guid recipeId,
        Func<IReadOnlyList<string>, Result<IReadOnlyList<string>>> change,
        CancellationToken cancellationToken
    )
    {
        for (var attempt = 0; attempt < TagSaveAttempts; attempt++)
        {
            if (
                await recipes.FindAsync(caller.HouseholdId, recipeId, cancellationToken)
                is not { } current
            )
                return Result.Ok(false);
            var tags = change(current.Tags);
            if (tags.IsFailed)
                return tags.ToResult<bool>();
            if (tags.Value.SequenceEqual(current.Tags))
                return Result.Ok(false);
            if (
                await recipes.ReplaceAsync(
                    caller.HouseholdId,
                    current with
                    {
                        Tags = tags.Value,
                        UpdatedAt = clock.GetUtcNow(),
                        Version = current.Version + 1,
                    },
                    current.Version,
                    new RecipeSavedBy(caller.AccountId, TagsOnly: true),
                    cancellationToken
                )
            )
                return Result.Ok(true);
        }
        return Result.Fail<bool>(new RecipeVersionConflict());
    }

    private const int TagSaveAttempts = 3;
}
