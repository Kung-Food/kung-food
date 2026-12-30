import { computed, onBeforeUnmount, ref, shallowRef, watch } from 'vue'
import { ApiProblem, type SuggestedRecipeTagItem } from '@/api'
import { checkModelAvailable } from '@/features/models/modelUsageSource'
import { toFailure } from '@/shared/failure'
import { useOnline } from '@/shared/useOnline'
import { loadTagSuggestions } from '../recipeSource'
import { buildTagKey, TAGS_MAX } from '../tags/tags'
import type { RecipeEditor } from './recipeEditor'

const limitReached = ['urn:kungfood:problem:model-budget-spent', 'urn:kungfood:problem:model-ceiling-reached']

/** What a model suggested as tags for the recipe in the editor. Kept only while the editor is open, and only asked for when the member presses the button. */
export function useTagSuggestions(editor: RecipeEditor) {
  const online = useOnline()
  const modelOffered = ref(false)
  const asking = ref(false)
  const refusal = ref<string | null>(null)
  const answered = shallowRef<SuggestedRecipeTagItem[]>([])
  let gone = false
  onBeforeUnmount(() => (gone = true))

  watch(
    online,
    async (now) => {
      if (now && !modelOffered.value) modelOffered.value = await checkModelAvailable()
    },
    { immediate: true },
  )

  const full = computed(() => editor.draft.tags.length >= TAGS_MAX)
  const offered = computed(() => modelOffered.value && online.value && !full.value && editor.draft.title.trim() !== '')
  const suggestions = computed(() => {
    if (full.value) return []
    const held = new Set(editor.draft.tags.map(buildTagKey))
    return answered.value.filter((suggestion) => !held.has(buildTagKey(suggestion.label)))
  })

  watch([online, () => editor.draft.title, () => editor.draft.tags.length], () => (refusal.value = null))

  /** Asks for a new list in place of the one before; true when it came. */
  async function ask() {
    if (asking.value) return false
    asking.value = true
    refusal.value = null
    try {
      const answer = await loadTagSuggestions(editor.toTagSuggestionRequest())
      if (gone) return false
      answered.value = answer.tags
      return true
    } catch (error) {
      if (!gone) refusal.value = toFailure(error).message
      if (error instanceof ApiProblem && limitReached.includes(error.type ?? '')) modelOffered.value = false
      return false
    } finally {
      asking.value = false
    }
  }

  return { offered, asking, ask, suggestions, refusal }
}
