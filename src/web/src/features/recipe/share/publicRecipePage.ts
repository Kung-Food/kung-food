import { getPublicRecipeLink, turnOffPublicRecipeLink, turnOnPublicRecipeLink } from '@/api'
import type { PublicPageSource } from '@/features/cookbookSharing/usePublicPage'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'

export const publicRecipePageInfo =
  "Use it to share this recipe with people who do not use Kung Food. It shows the recipe with its photo and notes, and changes you make show there too. Your household's name, your tags and the record of what you cooked are left out. Search engines are asked not to list it."

export const sharingNeedsConnection = 'Sharing needs a connection. Check your connection and try again.'

/** Makes what reads and changes the public page of one recipe. */
export const buildPublicRecipePageSource = (recipeId: string): PublicPageSource => ({
  unreachable: sharingNeedsConnection,
  async load() {
    const householdId = await useHouseholdStore().resolve()
    const { data } = await getPublicRecipeLink({ path: { householdId, recipeId } })
    return data.path ?? null
  },
  async turnOn() {
    const householdId = await useHouseholdStore().resolve()
    const { data } = await turnOnPublicRecipeLink({ path: { householdId, recipeId } })
    return data.path!
  },
  async turnOff() {
    const householdId = await useHouseholdStore().resolve()
    await turnOffPublicRecipeLink({ path: { householdId, recipeId } })
  },
})
