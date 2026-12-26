import { flushPromises } from '@vue/test-utils'
import { expect, vi } from 'vitest'

export async function openSortMenu(root: HTMLElement) {
  const trigger = root.querySelector<HTMLButtonElement>('[data-sort-open]')!
  trigger.focus()
  trigger.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }))
  await flushPromises()
  await vi.waitFor(() => expect(document.body.querySelector('[role="menu"]')).not.toBeNull())
}

export const findSortChoices = () => [...document.body.querySelectorAll<HTMLElement>('[data-sort-choice]')].map((words) => words.closest<HTMLElement>('[role^="menuitem"]')!)

export async function chooseOrder(root: HTMLElement, value: string) {
  await openSortMenu(root)
  findSortChoices()
    .find((choice) => choice.querySelector(`[data-sort-choice="${value}"]`))!
    .click()
  await vi.waitFor(() => expect(document.body.querySelector('[role="menu"]')).toBeNull())
}
