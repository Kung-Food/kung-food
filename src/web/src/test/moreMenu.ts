import { findMenuEntries, openMenu } from './menus'

export const findMoreTab = (root: HTMLElement) => root.querySelector<HTMLButtonElement>('nav[aria-label="Main"] [data-more-tab]')!

/** Opens More in the phone's bottom bar and returns its entries. */
export async function openMoreMenu(root: HTMLElement) {
  await openMenu(findMoreTab(root))
  return findMenuEntries()
}
