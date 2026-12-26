import type { ModelUsageDetail } from '@/api'

export const notConfigured = 'No model is set up on this server.'
export const notIncluded = 'AI is not included for this household.'

const dollars = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' })

/** Dollars to the cent for display; a spend under a cent is never shown as nothing. */
export const formatMoney = (usd: number | string) => {
  const amount = Number(usd)
  return amount > 0 && amount < 0.01 ? 'less than $0.01' : dollars.format(amount)
}

const formatResetDay = (at: string) => new Date(at).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', timeZone: 'UTC' })

const keyNeedsSaving = 'The household’s AI key needs saving again.'
const addOwnKey = 'Add a key of your own below.'

/** An owner is told where to add a key when the household has no AI at all. */
export const formatUsageSentence = (usage: ModelUsageDetail, owner = false) => {
  if (usage.householdKeyNeedsSaving) return keyNeedsSaving
  if (usage.usesHouseholdKey) return 'AI runs on this household’s own key.'
  const none = !usage.modelConfigured ? notConfigured : Number(usage.capUsd) === 0 ? notIncluded : null
  if (none) return owner ? `${none} ${addOwnKey}` : none
  if (usage.serverPaused) return `AI is paused on this server until ${formatResetDay(usage.resetsAt)} (UTC).`
  if (usage.budgetSpent) return `The budget is spent. It starts again on ${formatResetDay(usage.resetsAt)} (UTC).`
  return `${formatMoney(usage.spentUsd)} of ${formatMoney(usage.capUsd)}`
}
