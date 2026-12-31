const weekdays = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday']

export const toDayNumber = (date: string) => {
  const [year, month, day] = date.split('-').map(Number)
  return Date.UTC(year!, month! - 1, day!) / 86_400_000
}

export const formatDateInWords = (date: string) =>
  new Date(toDayNumber(date) * 86_400_000).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' })

/** The weekday of a `yyyy-MM-dd` date. */
export const getWeekday = (date: string) => weekdays[new Date(toDayNumber(date) * 86_400_000).getUTCDay()]!

/** "14:05", by the reader's own clock. */
export const formatTimeOfDay = (date: Date) => date.toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' })

/** "today", "yesterday", "3 days ago", "5 weeks ago", then the date in words. */
export function formatTimeSince(date: string, today: string): string {
  const days = toDayNumber(today) - toDayNumber(date)
  if (days <= 0) return 'today'
  if (days === 1) return 'yesterday'
  if (days < 14) return `${days} days ago`
  if (days < 60) return `${Math.floor(days / 7)} weeks ago`
  return `on ${formatDateInWords(date)}`
}
