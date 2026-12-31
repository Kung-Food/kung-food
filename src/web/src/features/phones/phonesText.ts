import type { PhoneDetail } from '@/api'
import { formatDateInWords, formatTimeOfDay, formatTimeSince } from '@/shared/dateWords'
import { formatDayMonth, getTodayDate } from '@/shared/weekDates'

/** The one phone's name, or "2 phones". */
export const describePhones = (phones: readonly PhoneDetail[]) => (phones.length === 1 ? phones[0]!.name : `${phones.length} phones`)

const readSignInDate = (phone: PhoneDetail) => getTodayDate(new Date(phone.signedInAt))

/** "signed in 3 January", with the year when it is another one, and the time when another listed phone would read the same. */
export function describeSignIn(phone: PhoneDetail, listed: readonly PhoneDetail[], now: Date = new Date()): string {
  const signedIn = readSignInDate(phone)
  const day = signedIn.slice(0, 4) === getTodayDate(now).slice(0, 4) ? formatDayMonth(signedIn) : formatDateInWords(signedIn)
  const looksAlike = listed.some((other) => other.id !== phone.id && other.name === phone.name && readSignInDate(other) === signedIn)
  return looksAlike ? `signed in ${day} at ${formatTimeOfDay(new Date(phone.signedInAt))}` : `signed in ${day}`
}

/** "Signed in 3 January, last used today", by the reader's own days. */
export function describeTimes(phone: PhoneDetail, listed: readonly PhoneDetail[], now: Date = new Date()): string {
  const signedIn = describeSignIn(phone, listed, now)
  const lastUsed = formatTimeSince(getTodayDate(new Date(phone.lastUsedAt)), getTodayDate(now))
  return `${signedIn[0]!.toUpperCase()}${signedIn.slice(1)}, last used ${lastUsed}`
}

export const needsConnection = 'Phones need a connection.'
