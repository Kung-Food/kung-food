import { describe, expect, it } from 'vitest'
import type { PantryDetail, ShoppingItemDetail, StockState } from '@/api'
import { listLowFoods } from './lowFoods'

const makePantry = (...places: [string, StockState][][]): PantryDetail => ({
  version: 1,
  locations: places.map((stock, at) => ({
    id: `p${at}`,
    name: `Place ${at}`,
    stock: stock.map(([name, state]) => ({ id: `${at}-${name}`, foodId: name.toLowerCase(), name, state })),
  })),
})
const describeFoods = (pantry: PantryDetail, items: Partial<ShoppingItemDetail>[] = []) =>
  listLowFoods(pantry, items.map((item) => ({ contributions: [], ...item })) as unknown as ShoppingItemDetail[]).map((food) => `${food.name}: ${food.state}`)

describe('the low and out foods offered for the list', () => {
  it('lists those out first, then by name, and nothing that is Have anywhere', () => {
    const pantry = makePantry(
      [
        ['Milk', 'Low'],
        ['Eggs', 'Low'],
        ['Rice', 'Out'],
        ['Oil', 'Out'],
      ],
      [['Oil', 'Have']],
    )

    expect(describeFoods(pantry)).toEqual(['Rice: Out', 'Eggs: Low', 'Milk: Low'])
  })

  it('leaves out a food on the list, ticked or not, by its food or by its words', () => {
    const pantry = makePantry([
      ['Milk', 'Low'],
      ['Eggs', 'Low'],
    ])
    pantry.locations[0]!.stock.push({ id: 'own', name: 'Dog food', state: 'Out' })

    expect(describeFoods(pantry, [{ text: 'whole milk', foodId: 'milk', checked: true }, { text: 'dog  food' }])).toEqual(['Eggs: Low'])
  })

  it('leaves out an own item the list reads as a food, by the words it was added with', () => {
    const pantry = makePantry([['Eggs', 'Low']])
    pantry.locations[0]!.stock.push({ id: 'own', name: 'Big peas', state: 'Out' })
    const typed = { id: 'typed', lineText: 'Big peas', scale: { numerator: 1, denominator: 1 } }

    expect(describeFoods(pantry, [{ text: 'Peas', foodId: 'peas', contributions: [typed] }])).toEqual(['Eggs: Low'])
  })

  it('keeps a food whose name is only the words of a recipe line for another food', () => {
    const line = { id: 'line', lineText: 'Flour', scale: { numerator: 1, denominator: 1 }, recipeId: 'cake' }

    expect(describeFoods(makePantry([['Flour', 'Low']]), [{ text: 'Almond flour', foodId: 'almond-flour', contributions: [line] }])).toEqual(['Flour: Low'])
  })

  it('leaves out a food whose add waits to be sent, so that it has no food id yet', () => {
    expect(describeFoods(makePantry([['Milk', 'Low'], ['Eggs', 'Low']]), [{ text: 'Milk' }])).toEqual(['Eggs: Low'])
  })
})
