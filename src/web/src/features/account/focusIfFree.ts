/** Focuses an element unless the person has moved focus elsewhere: it has to be nowhere, on a dialog itself, or still within `from`. */
export function focusIfFree(target: HTMLElement | null | undefined, ...from: (HTMLElement | null | undefined)[]) {
  const active = document.activeElement
  if (active && active !== document.body && !active.matches('[role="dialog"]') && !from.some((part) => part?.contains(active))) return
  target?.focus()
}
