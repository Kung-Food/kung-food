/** Writes a count for a navigation item: nothing at 0 and "99+" above 99. */
export const formatTally = (tally = 0) => (tally <= 0 ? '' : tally > 99 ? '99+' : String(tally))

/** Lists the classes of a navigation item on a bar: an icon over its label, or beside it. */
export const getNavItemClasses = (layout: 'stacked' | 'inline', current: boolean) => [
  'relative flex items-center no-underline',
  layout === 'stacked'
    ? 'min-h-13 min-w-11 flex-col justify-center gap-1 rounded-xl px-1 py-1.5 text-xs font-semibold'
    : 'min-h-(--kf-target) min-w-(--kf-target) gap-3 rounded-[0.625rem] px-3 py-1 text-[0.9375rem]',
  current ? 'bg-bar-current font-semibold text-bar-current-ink' : ['text-bar-ink hover:bg-white/10', layout === 'inline' ? 'font-medium' : ''],
]

/** Says whether a path is a place or a page below it. */
export const isUnder = (path: string, place: string) => path === place || path.startsWith(`${place}/`)
