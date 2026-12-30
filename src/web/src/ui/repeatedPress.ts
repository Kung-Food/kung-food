/** Whether a click follows another in the same spot, as the second of a double click or double tap does. */
export const isRepeatedClick = (event: MouseEvent) => event.detail > 1

/** Stops an Enter key held down from pressing a button again. */
export function stopHeldEnter(event: KeyboardEvent) {
  if (event.repeat && event.key === 'Enter') event.preventDefault()
}
