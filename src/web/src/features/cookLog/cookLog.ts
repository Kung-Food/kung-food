import type { CookLogVerdictKind, Fraction } from '@/api'
import { createRational, equals, formatYield, ratioToString, scaleYield } from '@/kitchen'
import { parseScale, type RecipeYield } from '@/features/recipe/recipeModel'
import { formatDateInWords } from '@/shared/dateWords'
import { computeServings, formatFactor, getServingsUnit } from '@/features/recipe/scale/servings'

export const NOTE_MAX_LENGTH = 1000
export const VERDICT_NOTE_MAX_LENGTH = 200

export const verdictOptions: { label: string; value: CookLogVerdictKind }[] = [
  { label: 'Loved', value: 'Loved' },
  { label: 'Liked', value: 'Liked' },
  { label: 'Tolerated', value: 'Tolerated' },
  { label: 'Refused', value: 'Refused' },
]

export const getVerdictTone = (verdict: CookLogVerdictKind) =>
  ({ Loved: 'good', Liked: 'good', Tolerated: 'caution', Refused: 'bad' } as const)[verdict]

/** The date of a cook in words, with its year only when it is not this year. */
export const formatCookDate = (date: string, today: string) =>
  date.slice(0, 4) === today.slice(0, 4) ? formatDateInWords(date).replace(/ \d{4}$/, '') : formatDateInWords(date)

/** What a cook made: the recipe's yield at its scale, or the scale alone when the yield has no amount and it was not 1. */
export function describeMadeAmount(recipeYield: RecipeYield | undefined, scale: Fraction): string | null {
  const factor = parseScale(formatScaleText(scale))
  if (!recipeYield?.amount) return equals(factor, createRational(1n)) ? null : formatFactor(factor)
  const made = scaleYield(recipeYield.amount, recipeYield.amountTo, factor)
  const unit = made.amountTo ? recipeYield.unit || 'servings' : getServingsUnit(recipeYield, computeServings(recipeYield.amount, factor))
  return `${formatYield(made)} ${unit}`
}

export const formatTimesCooked = (times: number) => (times === 1 ? 'Cooked once' : `Cooked ${times} times`)

/** The scale as the recipe page keeps it ("1", "1/2") from the API's exact fraction. */
export const formatScaleText = (fraction: Fraction) => {
  const text = `${fraction.numerator}/${fraction.denominator}`
  return ratioToString(parseScale(text))
}

/** The exact fraction for a scale text, or null when it is not a whole number or fraction above zero. */
export function parseScaleFraction(text: string): Fraction | null {
  const match = /^\s*([1-9]\d{0,5})(?:\s*\/\s*([1-9]\d{0,5}))?\s*$/.exec(text)
  if (!match) return null
  return { numerator: Number(match[1]), denominator: Number(match[2] ?? 1) }
}
