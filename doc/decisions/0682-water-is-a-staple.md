# 0682: Water is a staple, named by its food and not by a category

Date: 2027-01-01. Area: pantry, recipes, planning. Status: accepted.

## Context

[ADR 0090](0090-pantry-fit-on-recipes.md) makes a line a staple by its food's category: spice, oil or fat, or baking staple. Water is in the food list as a beverage, so "1 cup cold water" was a thing to buy in every house that had not put water in its pantry.

## Decision

1. Water is a staple (`PantryRules.IsStaple`), named by its food id. The one line rule, the planner's `PantryFit` and a week's shopping list follow from it.
2. It behaves as any staple: a pantry that lists water as out makes it a thing to buy.
3. It keeps the category Beverage. Moving it to a staple category would be untrue of the food, and a new category for one food would reach the database, the API and the web app.

## Consequences

Ice is still a thing to buy: not every house makes it.
