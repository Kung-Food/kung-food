using FluentResults;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Models;
using KungFood.Domain.Pantry;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Interactors.Models;
using KungFood.Interactors.Recipes;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Planning;

/// <summary>Proposes meals for a week, checks them and adds the ones a member accepts.</summary>
[WolverineHandler]
public static class WeekProposalHandlers
{
    public static async Task<Result<WeekWishes>> Handle(
        ReadWeekWishes query,
        IRecipeRepository recipes,
        IFoodCatalogue foods,
        ModelCaller models,
        CancellationToken cancellationToken
    )
    {
        if (WeekPlanRules.FindWeekProblem(query.Monday) is { } problem)
            return Result.Fail<WeekWishes>(new WeekInvalid(problem));
        if (!WeekWishReading.TextFits(query.Text))
            return Result.Fail<WeekWishes>(new WishTextInvalid(WeekWishReading.MaxTextLength));
        if (
            query.Days.Count == 0
            || query.Days.Distinct().Count() != query.Days.Count
            || query.Days.Any(d => !WeekPlanRules.IsInWeek(query.Monday, d))
        )
            return Result.Fail<WeekWishes>(new ProposalDaysInvalid());

        var tags = (await recipes.ListTagsAsync(query.Caller.HouseholdId, cancellationToken))
            .Select(t => t.Label)
            .ToList();
        var asked = await models.AskAsync<WeekWishesAnswer>(
            query.Caller,
            ModelCapability.ReadWeekWishes,
            WeekWishPrompt.Instructions,
            WeekWishPrompt.BuildInput(query.Text, tags, query.Days),
            cancellationToken
        );
        if (asked.IsFailed)
            return asked.ToResult<WeekWishes>();

        return Result.Ok(
            WeekWishReading.Read(
                query.Text,
                asked.Value.Value,
                tags,
                query.Days,
                await foods.GetAsync(cancellationToken)
            )
        );
    }

    public static async Task<Result<PlanningContext>> Handle(
        GetPlanningContext query,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        ICookLogRepository cookLog,
        IPantryRepository pantry,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        if (WeekPlanRules.FindWeekProblem(query.Monday) is { } problem)
            return Result.Fail<PlanningContext>(new WeekInvalid(problem));

        var householdId = query.Caller.HouseholdId;
        return Result.Ok(
            PlanningContextRules.From(
                new PlanningContextFacts(
                    await plans.GetAsync(householdId, query.Monday, cancellationToken),
                    query.Today,
                    await WeekPlanReading.ReadRosterAsync(
                        householdId,
                        households,
                        eaters,
                        cancellationToken
                    ),
                    await recipes.ListAsync(householdId, cancellationToken: cancellationToken),
                    await cookLog.ListLastCookedAsync(householdId, cancellationToken),
                    await cookLog.ListRecentVerdictsAsync(householdId, cancellationToken),
                    await pantry.GetAsync(householdId, cancellationToken),
                    await foods.GetAsync(cancellationToken),
                    await recipes.ListTagsAsync(householdId, cancellationToken)
                )
            )
        );
    }

    public static async Task<Result<WeekProposal>> Handle(
        ProposeWeek query,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        ICookLogRepository cookLog,
        IPantryRepository pantry,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (WeekPlanRules.FindWeekProblem(query.Monday) is { } problem)
            return Result.Fail<WeekProposal>(new WeekInvalid(problem));
        if (query.Days is not null && !WeekProposer.DaysFit(query.Monday, query.Days, query.Today))
            return Result.Fail<WeekProposal>(new ProposalDaysInvalid());
        if (query.Without.Count > WeekProposer.MaxWithout)
            return Result.Fail<WeekProposal>(new ProposalWithoutTooLong(WeekProposer.MaxWithout));

        var thisWeek = await plans.GetAsync(householdId, query.Monday, cancellationToken);
        var days = query.Days ?? WeekProposer.FindEmptyDays(thisWeek, query.Today);
        var asked = query.Nights ?? [];
        if (
            asked.Select(n => n.Day).Distinct().Count() != asked.Count
            || asked.Any(n => !days.Contains(n.Day))
        )
            return Result.Fail<WeekProposal>(new ProposalDaysInvalid());
        if (asked.Any(n => n.BudgetMinutes is { } minutes && !NightRules.BudgetFits(minutes)))
            return Result.Fail<WeekProposal>(
                new ProposalBudgetInvalid(NightRules.MinBudget, NightRules.MaxBudget)
            );
        var cooking = Math.Max(days.Count - 1, 0);
        if (query.LeftoversNights < 0 || query.LeftoversNights > cooking)
            return Result.Fail<WeekProposal>(new ProposalLeftoversInvalid(cooking));
        var locked = query.Locked ?? [];
        if (
            locked.Select(l => l.Day).Distinct().Count() != locked.Count
            || locked.Any(l => !days.Contains(l.Day))
        )
            return Result.Fail<WeekProposal>(new ProposalDaysInvalid());
        if (
            locked.Select(l => l.RecipeId).Distinct().Count() != locked.Count
            || locked.Any(l => thisWeek.Meals.Any(m => m.RecipeId == l.RecipeId))
        )
            return Result.Fail<WeekProposal>(
                new ProposalPicksInvalid(ProposalPicksProblem.RecipeRepeated)
            );
        var preferences = query.Preferences ?? [];
        if (
            WeekPreferenceRules.FindProblem(preferences, days, [.. locked.Select(l => l.Day)]) is
            { } preferenceProblem
        )
            return Result.Fail<WeekProposal>(new ProposalPreferenceInvalid(preferenceProblem));
        var resolved = await ResolvePreferencesAsync(
            householdId,
            preferences,
            recipes,
            foods,
            cancellationToken
        );
        if (resolved.IsFailed)
            return resolved.ToResult<WeekProposal>();
        if (days.Count == 0)
            return Result.Ok(new WeekProposal([]));

        var roster = await WeekPlanReading.ReadRosterAsync(
            householdId,
            households,
            eaters,
            cancellationToken
        );
        List<ProposalNight> nights = [];
        foreach (var day in days)
        {
            var night = asked.FirstOrDefault(n => n.Day == day);
            var eating = WeekPlanReading.ResolveEaters(night?.EaterIds, roster);
            if (eating.IsFailed)
                return eating.ToResult<WeekProposal>();
            nights.Add(
                new ProposalNight(
                    day,
                    [.. roster.Where(e => eating.Value.Contains(e.Id))],
                    night?.BudgetMinutes
                )
            );
        }

        var lastWeek = await plans.GetAsync(
            householdId,
            query.Monday.AddDays(-7),
            cancellationToken
        );
        var listed = await recipes.ListAsync(householdId, cancellationToken: cancellationToken);
        if (locked.Any(l => listed.All(r => r.Id != l.RecipeId)))
            return Result.Fail<WeekProposal>(new NoSuchRecipe());
        var lastCooked = await cookLog.ListLastCookedAsync(householdId, cancellationToken);
        var verdicts = await ListVerdictsAsync(householdId, roster, cookLog, cancellationToken);
        var catalogue = await foods.GetAsync(cancellationToken);
        var lines = await recipes.ListIngredientLinesAsync(householdId, cancellationToken);
        var foodsByRecipe = RecipeFoods.MatchLinesByRecipe(lines, catalogue);
        var foodsToAvoid = LinkedFoods.IncludeLinkedFoods(foodsByRecipe, lines);
        var stocked =
            query.PantryFirst == PantryFirst.Off
                ? null
                : await pantry.GetAsync(householdId, cancellationToken);
        var onHand = stocked is null ? null : PantryRules.FindOnHandFoods(stocked);
        CandidateRecipe[] known = [.. listed.Select(CandidateRecipe.CreateFromListing)];

        var faulty = PlanCheck
            .Check(
                [
                    .. locked.Select(l => new PlanCheckMeal(
                        l.Day,
                        l.RecipeId,
                        nights.First(n => n.Day == l.Day).Eaters
                    )),
                ],
                nights
                    .Where(n => n.BudgetMinutes is not null)
                    .ToDictionary(n => n.Day, n => n.BudgetMinutes!.Value),
                new PlanCheckFacts(known, verdicts, foodsToAvoid)
            )
            .Where(m => m.Faults.Count > 0)
            .ToList();
        if (faulty.Count > 0)
            return Result.Fail<WeekProposal>(new LockedPicksRefused(faulty));

        return Result.Ok(
            WeekProposer.Propose(
                new WeekProposalFacts(
                    known,
                    verdicts,
                    lastCooked.ToDictionary(c => c.RecipeId, c => c.LastCookedOn),
                    [
                        .. thisWeek
                            .Meals.Where(m => m.Kind == PlannedMealKind.Recipe)
                            .Select(m => new PlannedRecipe(m.Day, m.RecipeId!.Value)),
                    ],
                    ListPlannedRecipeIds(lastWeek),
                    nights,
                    query.Today,
                    query.Without.ToHashSet(),
                    foodsByRecipe,
                    query.Monday,
                    locked,
                    query.LeftoversNights,
                    resolved.Value,
                    query.PantryFirst,
                    onHand,
                    stocked is null
                        ? null
                        : RecipeFoods.CountUnrecognisedLines(
                            lines,
                            catalogue,
                            PantryRules.FindOnHandOwnKeys(stocked)
                        ),
                    stocked is null ? null : PantryRules.FindOutOfStockFoods(stocked),
                    stocked is null ? null : PantryRules.FindUseByDates(stocked, query.Today),
                    foodsToAvoid
                )
            )
        );
    }

    public static async Task<Result<WeekPlanView>> Handle(
        AcceptWeekProposal command,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (WeekPlanRules.FindWeekProblem(command.Monday) is { } problem)
            return Result.Fail<WeekPlanView>(new WeekInvalid(problem));
        if (
            WeekProposer.ProblemWithPicks(
                [.. command.Picks.Where(p => !p.Leftovers).Select(p => p.RecipeId)],
                command.Picks.Count(p => p.Leftovers),
                command.MaxPicks
            ) is
            { } picks
        )
            return Result.Fail<WeekPlanView>(new ProposalPicksInvalid(picks));

        var listed = (await recipes.ListAsync(householdId, cancellationToken: cancellationToken))
            .Select(CandidateRecipe.CreateFromListing)
            .ToList();
        var titles = listed.ToDictionary(r => r.Id, r => r.Title);
        var roster = await WeekPlanReading.ReadRosterAsync(
            householdId,
            households,
            eaters,
            cancellationToken
        );
        IReadOnlyList<Guid> everyone = [.. roster.Select(e => e.Id)];

        List<ProposalPickRefusal> refusals = [];
        var meals = new PlannedMeal?[command.Picks.Count];
        for (var index = 0; index < command.Picks.Count; index++)
        {
            var pick = command.Picks[index];
            var made = CreateMeal(pick, command.Monday, titles, roster, everyone);
            if (made.IsFailed)
                refusals.Add(new ProposalPickRefusal(index, made.Errors[0]));
            else
                meals[index] = made.Value;
        }
        if (refusals.Count > 0)
            return Result.Fail<WeekPlanView>(new ProposalPicksRefused(refusals));

        var checkedMeals = await CheckMealsAsync(
            householdId,
            [
                .. meals.Select(
                    (m, i) =>
                        new PlanCheckMeal(
                            m!.Day,
                            command.Picks[i].RecipeId,
                            [.. roster.Where(e => m.EaterIds.Contains(e.Id))]
                        )
                ),
            ],
            new Dictionary<DateOnly, int>(),
            listed,
            roster,
            recipes,
            cookLog,
            foods,
            cancellationToken
        );
        var blocked = checkedMeals.Where(m => m.Blocked).ToList();
        if (blocked.Count > 0)
            return Result.Fail<WeekPlanView>(
                new ProposalPicksRefused([
                    .. blocked.Select(m => new ProposalPickRefusal(
                        m.Index,
                        new PickHasAllergyConflict(m)
                    )),
                ])
            );

        var kept = await plans.UpdateAsync(
            householdId,
            command.Monday,
            plan =>
            {
                var held = command
                    .Picks.Select(p => p.Day)
                    .Distinct()
                    .ToDictionary(day => day, day => WeekPlanRules.CountMealsOn(plan, day));
                foreach (
                    var index in Enumerable
                        .Range(0, meals.Length)
                        .OrderBy(i => command.Picks[i].Leftovers)
                )
                {
                    var meal = meals[index]!;
                    if (held[meal.Day]++ >= WeekPlanRules.MaxMealsPerDay)
                        refusals.Add(
                            new ProposalPickRefusal(
                                index,
                                new PlanDayFull(WeekPlanRules.MaxMealsPerDay)
                            )
                        );
                    else if (!command.Picks[index].Leftovers)
                        plan = WeekPlanRules.Add(plan, meal);
                    else
                    {
                        var source = FindLeftoversSource(
                            plan,
                            command.Picks[index].RecipeId,
                            meal.Day
                        );
                        if (source.IsFailed)
                            refusals.Add(new ProposalPickRefusal(index, source.Errors[0]));
                        else
                            plan = WeekPlanRules.Add(
                                plan,
                                meal with
                                {
                                    LeftoversOf = source.Value,
                                }
                            );
                    }
                }
                return refusals.Count > 0 ? null : plan;
            },
            cancellationToken
        );
        return kept is null
            ? Result.Fail<WeekPlanView>(new ProposalPicksRefused(refusals))
            : Result.Ok(
                await WeekPlanReading.BuildWeekPlanViewAsync(
                    kept,
                    householdId,
                    households,
                    eaters,
                    recipes,
                    photos,
                    cookLog,
                    foods,
                    cancellationToken
                )
            );
    }

    public static async Task<Result<IReadOnlyList<CheckedMeal>>> Handle(
        CheckMealPicks query,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (
            WeekProposer.ProblemWithPicks(
                [.. query.Picks.Where(p => !p.Leftovers).Select(p => p.RecipeId)],
                query.Picks.Count(p => p.Leftovers),
                query.MaxPicks
            ) is
            { } picks
        )
            return Result.Fail<IReadOnlyList<CheckedMeal>>(new ProposalPicksInvalid(picks));
        if (query.Budgets.Select(b => b.Day).Distinct().Count() != query.Budgets.Count)
            return Result.Fail<IReadOnlyList<CheckedMeal>>(new ProposalDaysInvalid());
        if (query.Budgets.Any(b => !NightRules.BudgetFits(b.Minutes)))
            return Result.Fail<IReadOnlyList<CheckedMeal>>(
                new ProposalBudgetInvalid(NightRules.MinBudget, NightRules.MaxBudget)
            );

        var listed = (await recipes.ListAsync(householdId, cancellationToken: cancellationToken))
            .Select(CandidateRecipe.CreateFromListing)
            .ToList();
        var roster = await WeekPlanReading.ReadRosterAsync(
            householdId,
            households,
            eaters,
            cancellationToken
        );
        List<PlanCheckMeal> meals = [];
        foreach (var pick in query.Picks)
        {
            if (listed.All(r => r.Id != pick.RecipeId))
                return Result.Fail<IReadOnlyList<CheckedMeal>>(new NoSuchRecipe());
            var eating = WeekPlanReading.ResolveEaters(pick.EaterIds, roster);
            if (eating.IsFailed)
                return eating.ToResult<IReadOnlyList<CheckedMeal>>();
            meals.Add(
                new PlanCheckMeal(
                    pick.Day,
                    pick.RecipeId,
                    [.. roster.Where(e => eating.Value.Contains(e.Id))]
                )
            );
        }

        return Result.Ok(
            await CheckMealsAsync(
                householdId,
                meals,
                query.Budgets.ToDictionary(b => b.Day, b => b.Minutes),
                listed,
                roster,
                recipes,
                cookLog,
                foods,
                cancellationToken
            )
        );
    }

    private static async Task<IReadOnlyList<CheckedMeal>> CheckMealsAsync(
        Guid householdId,
        IReadOnlyList<PlanCheckMeal> meals,
        IReadOnlyDictionary<DateOnly, int> budgets,
        IReadOnlyList<CandidateRecipe> listed,
        IReadOnlyList<Eater> roster,
        IRecipeRepository recipes,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        PlanCheck.Check(
            meals,
            budgets,
            new PlanCheckFacts(
                listed,
                await ListVerdictsAsync(householdId, roster, cookLog, cancellationToken),
                await RecipeFoodsToCheck.ReadAsync(
                    householdId,
                    roster,
                    [.. meals.Select(m => m.RecipeId).Distinct()],
                    recipes,
                    foods,
                    cancellationToken
                )
            )
        );

    private static async Task<IReadOnlyList<ProposalVerdict>> ListVerdictsAsync(
        Guid householdId,
        IReadOnlyList<Eater> roster,
        ICookLogRepository cookLog,
        CancellationToken cancellationToken
    )
    {
        var names = roster.ToDictionary(e => e.Id, e => e.Name);
        return
        [
            .. (await cookLog.ListRecentVerdictsAsync(householdId, cancellationToken))
                .Where(v => names.ContainsKey(v.EaterId))
                .GroupBy(v => (v.RecipeId, v.EaterId))
                .Select(g => new ProposalVerdict(
                    g.Key.RecipeId,
                    g.Key.EaterId,
                    names[g.Key.EaterId],
                    g.First().Verdict,
                    g.Skip(1).FirstOrDefault()?.Verdict
                )),
        ];
    }

    /// <summary>Resolves each preference's tag to the household's spelling and its food to the catalogue's.</summary>
    private static async Task<Result<IReadOnlyList<WeekPreference>>> ResolvePreferencesAsync(
        Guid householdId,
        IReadOnlyList<WeekPreference> preferences,
        IRecipeRepository recipes,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var tags = preferences.Any(p => p.Meal?.Type == MealKindType.Tag)
            ? await recipes.ListTagsAsync(householdId, cancellationToken)
            : [];
        var catalogue = preferences.Any(p => p.FoodId is not null)
            ? await foods.GetAsync(cancellationToken)
            : null;
        List<WeekPreference> resolved = [];
        foreach (var p in preferences)
        {
            var preference = p;
            if (p.Meal is { Type: MealKindType.Tag } kind)
            {
                var key = TagKey.BuildTagKey(kind.Tag!);
                if (tags.FirstOrDefault(t => TagKey.BuildTagKey(t.Label) == key) is not { } tag)
                    return Result.Fail<IReadOnlyList<WeekPreference>>(
                        new ProposalPreferenceInvalid(PreferenceProblem.UnknownTag)
                    );
                preference = p with { Meal = MealKind.FromTag(tag.Label) };
            }
            if (p.FoodId is { } foodId)
            {
                if (catalogue!.Find(foodId) is not { } food)
                    return Result.Fail<IReadOnlyList<WeekPreference>>(
                        new ProposalPreferenceInvalid(PreferenceProblem.UnknownFood)
                    );
                preference = preference with { FoodName = food.Name };
            }
            resolved.Add(preference);
        }
        return Result.Ok<IReadOnlyList<WeekPreference>>(resolved);
    }

    private static HashSet<Guid> ListPlannedRecipeIds(WeekPlan plan) =>
        [.. plan.Meals.Where(m => m.Kind == PlannedMealKind.Recipe).Select(m => m.RecipeId!.Value)];

    private static Result<PlannedMeal> CreateMeal(
        ProposalPick pick,
        DateOnly monday,
        Dictionary<Guid, string> titles,
        IReadOnlyList<Eater> roster,
        IReadOnlyList<Guid> everyone
    )
    {
        if (!WeekPlanRules.IsInWeek(monday, pick.Day))
            return Result.Fail<PlannedMeal>(new PlannedPlaceInvalid(true));
        if (!titles.TryGetValue(pick.RecipeId, out var title))
            return Result.Fail<PlannedMeal>(new NoSuchRecipe());

        var scale = pick.Leftovers ? Kitchen.Rational.One : CookLogRules.ParseScale(pick.Scale);
        if (scale is null)
            return Result.Fail<PlannedMeal>(new PlannedMealScaleInvalid(CookLogRules.ScalePartMax));

        var note = WeekPlanRules.CleanNote(pick.Note);
        if (note is { Length: > WeekPlanRules.NoteMaxLength })
            return Result.Fail<PlannedMeal>(
                new PlannedMealNoteTooLong(WeekPlanRules.NoteMaxLength)
            );

        var eating = pick.EaterIds is null
            ? Result.Ok(everyone)
            : WeekPlanReading.ResolveEaters(pick.EaterIds, roster);
        if (eating.IsFailed)
            return eating.ToResult<PlannedMeal>();

        return Result.Ok(
            new PlannedMeal(
                Guid.CreateVersion7(),
                pick.Day,
                0,
                pick.Leftovers ? PlannedMealKind.Leftovers : PlannedMealKind.Recipe,
                pick.Leftovers ? null : pick.RecipeId,
                pick.Leftovers ? null : title,
                scale.Value,
                eating.Value,
                note
            )
        );
    }

    /// <summary>Finds the latest meal of this recipe on or before <paramref name="day"/>.</summary>
    private static Result<Guid> FindLeftoversSource(WeekPlan plan, Guid recipeId, DateOnly day)
    {
        var of = plan
            .Meals.Where(m => m.Kind == PlannedMealKind.Recipe && m.RecipeId == recipeId)
            .ToList();
        if (of.Count == 0)
            return Result.Fail<Guid>(new NoSuchPlannedMeal());
        var before = of.Where(m => m.Day <= day)
            .OrderBy(m => m.Day)
            .ThenBy(m => m.Position)
            .ToList();
        return before.Count == 0
            ? Result.Fail<Guid>(new LeftoversBeforeSource(false))
            : Result.Ok(before[^1].Id);
    }
}
