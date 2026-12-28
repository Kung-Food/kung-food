import type { HouseholdModelKeyDetail, HouseholdModelProvider } from '@/api'

export const rowLabel = 'AI key'
export const panelTitle = 'AI key'
export const noKeyValue = 'None'
export const needsSavingValue = 'Needs saving again'

export const addSentence = 'Add a key to run AI features on your own provider account.'
export const aboutKeyLabel = 'About your own AI key'
export const aboutKey = [
  'This household’s AI features then run on your key, and its provider bills you. This server’s monthly limit no longer applies.',
  'The key is kept encrypted and never shown again. If it stops working, AI features stop until you fix it; they do not go back to this server’s key.',
]

export const needsSavingSentence = 'The saved key can no longer be opened. Save it again.'
export const unknownProviderSentence = 'This server does not know the saved provider. Choose one and save the key again.'

const providerNames: Record<HouseholdModelProvider, string> = {
  Anthropic: 'Anthropic',
  OpenAI: 'OpenAI',
  Bedrock: 'Amazon Bedrock',
  OpenAICompatible: 'Another service (OpenAI-compatible)',
}

export const providerOptions = Object.entries(providerNames).map(([value, label]) => ({ value, label }))
export const chooseProviderOption = { value: '', label: 'Choose a provider', disabled: true }
export const formatProviderName = (provider: HouseholdModelProvider) => providerNames[provider]

export const providerLabel = 'Provider'
export const addressLabel = 'Address'
export const addressPlaceholder = 'https://openrouter.ai/api/v1'
export const regionLabel = 'Region'
export const regionPlaceholder = 'us-east-1'
export const modelLabel = 'Model'

/** The models the server asks when the household names none, as in its `ModelRouting.cs`. */
const suggestedModels: Partial<Record<HouseholdModelProvider, string>> = {
  Anthropic: 'claude-haiku-5-5',
  Bedrock: 'global.anthropic.claude-haiku-5-5',
}

/** Names the model used when none is typed, or nothing for a provider that has none. */
export function describeSuggestedModel(provider: HouseholdModelProvider) {
  const model = suggestedModels[provider]
  return model && `We suggest ${model}. Leave empty to use it.`
}

export const keyLabel = 'API key'
export const keyRevealName = 'key'
export const optionalKeyHint = 'Leave empty if the service needs none.'
export const retypedKeyHint = 'Type it again.'
export const savedOnLabel = 'Saved'

export const saveLabel = 'Save'
export const cancelLabel = 'Cancel'
export const testLabel = 'Test'
export const replaceLabel = 'Replace'
export const removeLabel = 'Remove'

export const aboutTestLabel = 'About the test'
export const aboutTest = 'Asks the provider one short question, which it may charge for. It does not check reading photos.'
export const testPassed = 'The key works.'

export const savedToast = 'AI key saved.'
export const removedToast = 'AI key removed.'
export const saveFailedTitle = 'Could not save the AI key'
export const testFailedTitle = 'Could not test the AI key'
export const removeFailedTitle = 'Could not remove the AI key'

export const removeTitle = 'Remove the AI key?'
export const removeText = 'This household goes back to this server’s AI, if it has any, and its limits. To use this key again you have to type it.'

export const tryAgainLabel = 'Try again'
export const loadingText = 'Loading…'

export const needsSavingAgain = (key: HouseholdModelKeyDetail) => key.needsSavingAgain || key.provider === null

export const formatSavedDay = (at: string) => new Date(at).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric' })

/** What the account row says of the kept key. */
export function formatKeyValue(key: HouseholdModelKeyDetail | null) {
  if (!key) return noKeyValue
  if (needsSavingAgain(key)) return needsSavingValue
  if (key.provider === 'OpenAICompatible') return new URL(key.address!).host
  return formatProviderName(key.provider!)
}
