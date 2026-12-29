using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Recipes;

/// <summary>Saves a recipe that an assistant wrote.</summary>
[WolverineHandler]
public static class AssistantRecipeHandlers
{
    public static async Task<Result<AssistantRecipeSaved>> Handle(
        SaveRecipeFromAssistant command,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IImportRepository imports,
        IFoodCatalogue foods,
        IHouseholdFoodWeightRepository weights,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var making = command.RecipeId is null;
        if (making && command.Version is not null)
            return Fail("version", "is only given when changing a recipe, with its id");
        if (!making && command.Version is null)
            return Fail("version", "is missing; give the version get_recipe returned");

        var facts = ReadAssistantFacts(command);
        if (facts.IsFailed)
            return facts.ToResult<AssistantRecipeSaved>();

        Uri? source = null;
        if (making && !string.IsNullOrWhiteSpace(command.SourceUrl))
        {
            source = ImportRules.ParseSource(command.SourceUrl);
            if (source is null)
                return Fail(
                    "sourceUrl",
                    "must be a web address starting with http:// or https://, without a user name or password"
                );
        }

        var (ingredients, read, unsure) = AssistantRecipeLines.Read(command.IngredientGroups ?? []);
        var steps = (command.StepGroups ?? [])
            .Select(group => new StepGroupInput(
                group.Name,
                [.. (group.Steps ?? []).Select(text => new StepInput((text ?? "").Trim()))]
            ))
            .ToList();

        Result<Recipe> saved;
        ImportDuplicate? resembles = null;
        if (making)
        {
            var known = await recipes.ListFingerprintsAsync(
                command.Caller.HouseholdId,
                DuplicateCheck.RecipesCompared,
                cancellationToken
            );
            resembles = DuplicateCheck
                .Find(
                    new ImportDraft
                    {
                        Title = command.Title,
                        IngredientGroups = read,
                        Method = ExtractionSource.AssistantSaved,
                        Completeness = new CompletenessScore(true, true, true, false),
                    },
                    source is null ? [] : [source],
                    known
                )
                .FirstOrDefault();
            saved = (
                await RecipeWriting.CreateAsync(
                    new CreateRecipe(
                        command.Caller,
                        command.Title,
                        ingredients,
                        steps,
                        Facts: facts.Value,
                        Provenance: new RecipeProvenance(
                            source,
                            ExtractionSource.AssistantSaved,
                            null,
                            clock.GetUtcNow(),
                            IngredientLineParser.Version,
                            AssistantTokenName: command.Assistant.TokenName,
                            AssistantTokenId: command.Assistant.TokenId
                        )
                    ),
                    recipes,
                    photos,
                    imports,
                    foods,
                    weights,
                    clock,
                    cancellationToken
                )
            ).Item1;
        }
        else
            saved = await RecipeWriting.UpdateAsync(
                new UpdateRecipe(
                    command.Caller,
                    command.RecipeId!.Value,
                    command.Version,
                    command.Title,
                    ingredients,
                    steps,
                    facts.Value
                ),
                recipes,
                photos,
                cookLog,
                foods,
                weights,
                clock,
                cancellationToken
            );

        return saved.IsFailed
            ? saved.ToResult<AssistantRecipeSaved>()
            : Result.Ok(
                new AssistantRecipeSaved(
                    RecipeScaling.Scale(saved.Value, Rational.One, RecipeUnits.Us),
                    making,
                    unsure,
                    resembles
                )
            );

        static Result<AssistantRecipeSaved> Fail(string field, string reason) =>
            Result.Fail<AssistantRecipeSaved>(new RecipeInvalid(field, reason));
    }

    private static Result<RecipeFactsInput> ReadAssistantFacts(SaveRecipeFromAssistant command)
    {
        YieldInput? yield = null;
        if (!string.IsNullOrWhiteSpace(command.Yield))
        {
            var read = YieldReader.Read(command.Yield);
            if (read is null || !FitsLong(read.Amount) || !FitsLong(read.AmountTo))
                return Result.Fail<RecipeFactsInput>(
                    new RecipeInvalid(
                        "yield",
                        $"could not be read; write it as words of at most {RecipeRules.YieldUnitMaxLength} characters, such as \"4 servings\" or \"Makes 24 cookies\""
                    )
                );
            yield = new YieldInput(
                (long?)read.Amount?.Numerator,
                (long?)read.Amount?.Denominator,
                (long?)read.AmountTo?.Numerator,
                (long?)read.AmountTo?.Denominator,
                read.Unit
            );
        }

        return Result.Ok(
            new RecipeFactsInput(
                yield,
                command.PrepMinutes,
                command.CookMinutes,
                command.TotalMinutes,
                command.Notes,
                command.Tags
            )
        );

        static bool FitsLong(Rational? amount) =>
            amount is not { } value
            || (value.Numerator <= long.MaxValue && value.Denominator <= long.MaxValue);
    }
}
