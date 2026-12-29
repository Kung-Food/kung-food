# 0210: A night's time limit uses the time the recipe list shows

Date: 2026-12-27. Area: planning. Status: accepted.

## Context

Issue 631. The planner read only a recipe's stored total ([ADR 0076](0076-the-week-solver.md)), and [ADR 0085](0085-side-bar-leads-to-cookbooks-and-tags.md) kept it so when the recipe list began to add prep and cook. Many recipes give only prep and cook. One with 20 and 40 minutes was "1 hr" in the list and had no time in the planner, so it was suggested for a 20-minute night and `validate_week_plan` found nothing wrong.

## Decision

1. The planner's time for a recipe is `RecipeListing.ShownMinutes`: the stored total, or prep plus cook when both are given. This replaces the last clause of ADR 0085 point 8.
2. `CandidateRecipe.CreateFromListing` is the one place that reads it, so the time limit, "Ready in 25 minutes", the 2 points a recipe with no time loses on a limited night, and the plan check cannot differ.
3. The sum is still never stored.

## Costs accepted

1. Prep and cook can overlap, so a recipe that could be done within the limit may be kept from the night. Its total time, when entered, is used instead.
2. A recipe with only prep, only cook, or neither still has no time and passes every limit, as ADR 0076 decided.
