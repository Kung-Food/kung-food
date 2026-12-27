import { describe, expect, it } from 'vitest'
import type { RecipeListItem } from '@/api'
import { parseOrderFromAddress, sortRecipes, type ListOrder } from './recipeOrder'

const makeItem = (title: string, over: Partial<RecipeListItem> = {}): RecipeListItem => ({ id: title, title, createdAt: '2026-12-01T00:00:00Z', tags: [], ...over })
const sortTitles = (recipes: RecipeListItem[], order: ListOrder | null) => sortRecipes(recipes, order, null).map((recipe) => recipe.title)
const judge = (...verdicts: ('Loved' | 'Liked' | 'Tolerated' | 'Refused')[]) =>
  verdicts.map((verdict, at) => ({ eaterId: `${at}`, eaterName: `${at}`, verdict, cookedOn: '2026-11-01' }))

describe('the order in the address', () => {
  it('is any of the eleven words, and nothing else', () => {
    const words = ['name', 'name-desc', 'newest', 'edited', 'viewed', 'not-cooked', 'cooked', 'liked', 'quickest', 'pantry', 'expiring']

    expect(words.map(parseOrderFromAddress)).toEqual(words)
    expect([parseOrderFromAddress('oldest'), parseOrderFromAddress(['name']), parseOrderFromAddress(undefined)]).toEqual([null, null, null])
  })
})

describe('sorting the recipes', () => {
  it('leaves them as they came when no order is chosen', () => {
    expect(sortTitles([makeItem('b'), makeItem('a')], null)).toEqual(['b', 'a'])
  })

  it('goes by title ignoring case and accents, and the reverse, equal titles staying as they came', () => {
    const list = [makeItem('cake'), makeItem('Éclair', { id: '1' }), makeItem('apple'), makeItem('eclair', { id: '2' }), makeItem('Dal')]
    const listIds = (order: ListOrder) => sortRecipes(list, order, null).map((recipe) => recipe.id)

    expect(listIds('name')).toEqual(['apple', 'cake', 'Dal', '1', '2'])
    expect(listIds('name-desc')).toEqual(['1', '2', 'Dal', 'cake', 'apple'])
  })

  it('puts the newest added first, and the last saved first, taking the day added where there is no saved day', () => {
    const list = [
      makeItem('old, saved in December', { createdAt: '2026-01-01T00:00:00Z', updatedAt: '2026-12-10T00:00:00Z' }),
      makeItem('newer, never saved since', { createdAt: '2026-11-01T00:00:00Z' }),
      makeItem('newest', { createdAt: '2026-12-05T00:00:00.5+00:00', updatedAt: '2026-12-05T00:00:00.5+00:00' }),
    ]

    expect(sortTitles(list, 'newest')).toEqual(['newest', 'newer, never saved since', 'old, saved in December'])
    expect(sortTitles(list, 'edited')).toEqual(['old, saved in December', 'newest', 'newer, never saved since'])
  })

  it('orders by the last cook either way, never cooked last both times', () => {
    const list = [makeItem('never'), makeItem('May', { lastCookedOn: '2026-05-02' }), makeItem('March', { lastCookedOn: '2026-03-09' })]

    expect(sortTitles(list, 'not-cooked')).toEqual(['March', 'May', 'never'])
    expect(sortTitles(list, 'cooked')).toEqual(['May', 'March', 'never'])
  })

  it('puts the last viewed first and never viewed last, equal ones as they came', () => {
    const list = [
      makeItem('never, first'),
      makeItem('noon', { lastViewedAt: '2026-12-26T12:00:00Z' }),
      makeItem('later', { lastViewedAt: '2026-12-26T12:00:00.5+00:00' }),
      makeItem('never, second'),
      makeItem('also noon', { lastViewedAt: '2026-12-26T12:00:00+00:00' }),
    ]

    expect(sortTitles(list, 'viewed')).toEqual(['later', 'noon', 'also noon', 'never, first', 'never, second'])
  })

  it('adds up the verdicts with the planner’s points, no verdict counting nothing', () => {
    const list = [
      makeItem('loved and refused', { verdicts: judge('Loved', 'Refused') }),
      makeItem('loved', { verdicts: judge('Loved') }),
      makeItem('not judged'),
      makeItem('liked by two', { verdicts: judge('Liked', 'Liked') }),
      makeItem('tolerated', { verdicts: judge('Tolerated') }),
    ]

    expect(sortTitles(list, 'liked')).toEqual(['liked by two', 'loved', 'not judged', 'tolerated', 'loved and refused'])
  })

  it('puts the shortest time first and no time last', () => {
    const list = [makeItem('no time'), makeItem('an hour', { totalMinutes: '60' }), makeItem('quick', { totalMinutes: 15 })]

    expect(sortTitles(list, 'quickest')).toEqual(['quick', 'an hour', 'no time'])
  })

  it('orders by what the pantry says, and leaves them as they came without it', () => {
    const list = [makeItem('two'), makeItem('soon'), makeItem('none')]
    const makeFit = (missing: string[], useBy?: string) => ({ missing, substituted: [], unrecognised: 0, useSoon: useBy ? [{ name: 'Milk', useBy }] : [] })
    const fits = new Map([
      ['two', makeFit(['a', 'b'])],
      ['soon', makeFit(['a'], '2026-12-18')],
      ['none', makeFit([])],
    ])

    expect(sortRecipes(list, 'pantry', fits).map((recipe) => recipe.id)).toEqual(['none', 'soon', 'two'])
    expect(sortRecipes(list, 'expiring', fits).map((recipe) => recipe.id)).toEqual(['soon', 'none', 'two'])
    expect(sortTitles(list, 'pantry')).toEqual(['two', 'soon', 'none'])
  })
})
