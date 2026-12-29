import type { RecipeListItem } from '@/api'
import { sortByFewestToBuy, sortBySoonestExpiry } from '@/features/pantry/pantryFit'
import type { Fits } from './recipeFilters'

/** The orders of the menu, group by group. */
export const orderGroups = [
  ['name', 'name-desc', 'newest', 'edited', 'viewed'],
  ['not-cooked', 'cooked', 'liked', 'quickest'],
  ['pantry', 'expiring'],
] as const

export type ListOrder = (typeof orderGroups)[number][number]

export const orderLabels: Record<ListOrder, string> = {
  name: 'Name A–Z',
  'name-desc': 'Name Z–A',
  newest: 'Newest added',
  edited: 'Recently edited',
  viewed: 'Recently viewed',
  'not-cooked': 'Not cooked lately',
  cooked: 'Recently cooked',
  liked: 'Best liked',
  quickest: 'Quickest',
  pantry: 'Fewest to buy',
  expiring: 'Use soon',
}

export const bestMatchLabel = 'Best match'

export const parseOrderFromAddress = (sort: unknown): ListOrder | null => orderGroups.flat().find((order) => order === sort) ?? null

/** The order when a search is to be sorted by it on the server, which decides the matches it returns. */
export const findServerSort = (order: ListOrder | null) => (order === 'name' || order === 'name-desc' || order === 'newest' || order === 'edited' ? order : undefined)

const collator = new Intl.Collator(undefined, { sensitivity: 'base' })

export const compareByTitle = (a: RecipeListItem, b: RecipeListItem) => collator.compare(a.title, b.title)

/** The week planner's points for a verdict. */
const verdictPoints = { Loved: 3, Liked: 2, Tolerated: 0, Refused: -8 }

const sumVerdictPoints = (recipe: RecipeListItem) => (recipe.verdicts ?? []).reduce((sum, { verdict }) => sum + verdictPoints[verdict], 0)

/** Compares two values, one that is absent going last. */
function compareAbsentLast<T>(a: T | null | undefined, b: T | null | undefined, compare: (a: T, b: T) => number) {
  if (a == null || b == null) return Number(a == null) - Number(b == null)
  return compare(a, b)
}

const compareNumbers = (a: number, b: number) => a - b
const compareDates = (a: string, b: string) => (a < b ? -1 : a > b ? 1 : 0)
const parseMinutes = (recipe: RecipeListItem) => (recipe.totalMinutes == null ? null : Number(recipe.totalMinutes))

const comparers: Record<Exclude<ListOrder, 'pantry' | 'expiring'>, (a: RecipeListItem, b: RecipeListItem) => number> = {
  name: compareByTitle,
  'name-desc': (a, b) => compareByTitle(b, a),
  newest: (a, b) => Date.parse(b.createdAt) - Date.parse(a.createdAt),
  // A copy kept on the device from before the list said when a recipe was saved has only the day it was added.
  edited: (a, b) => Date.parse(b.updatedAt ?? b.createdAt) - Date.parse(a.updatedAt ?? a.createdAt),
  viewed: (a, b) => compareAbsentLast(a.lastViewedAt, b.lastViewedAt, (x, y) => Date.parse(y) - Date.parse(x)),
  'not-cooked': (a, b) => compareAbsentLast(a.lastCookedOn, b.lastCookedOn, compareDates),
  cooked: (a, b) => compareAbsentLast(a.lastCookedOn, b.lastCookedOn, (x, y) => compareDates(y, x)),
  liked: (a, b) => sumVerdictPoints(b) - sumVerdictPoints(a),
  quickest: (a, b) => compareAbsentLast(parseMinutes(a), parseMinutes(b), compareNumbers),
}

/** The recipes in an order; equal ones, and all of them without an order or the pantry it needs, stay as they came. */
export function sortRecipes(recipes: readonly RecipeListItem[], order: ListOrder | null, fits: Fits): RecipeListItem[] {
  if (order === 'pantry' || order === 'expiring') {
    if (!fits) return [...recipes]
    return (order === 'pantry' ? sortByFewestToBuy : sortBySoonestExpiry)(recipes, (recipe) => fits.get(recipe.id))
  }
  return order ? [...recipes].sort(comparers[order]) : [...recipes]
}
