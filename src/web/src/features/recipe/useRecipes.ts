import { ref, shallowRef } from 'vue'
import type { RecipeDetail, RecipeListItem } from '@/api'
import { recipeFromApi } from './recipeFromApi'
import { loadRecipe, loadRecipeList, recordRecipeView } from './recipeSource'
import { type Failure, toFailure } from '@/shared/failure'
import type { LoadedCopy } from '@/shared/savedCopy'
import type { Recipe } from './recipeModel'

function useLoaded<T, R>(load: () => Promise<LoadedCopy<T>>, map: (data: T) => R) {
  const status = ref<'loading' | 'ready' | 'failed'>('loading')
  const data = shallowRef<R | null>(null)
  const failure = ref<Failure | null>(null)
  const fromCache = ref(false)

  async function run(quietly = false) {
    if (!quietly) status.value = 'loading'
    try {
      const loaded = await load()
      data.value = map(loaded.data)
      fromCache.value = loaded.fromCache
      status.value = 'ready'
    } catch (error) {
      if (quietly && data.value) return
      failure.value = toFailure(error)
      status.value = 'failed'
    }
  }

  void run()
  return { status, data, failure, fromCache, retry: () => run(), reload: () => run(true) }
}

/** The household's recipes, in the order the API gives them. */
export const useRecipeList = () => useLoaded<RecipeListItem[], RecipeListItem[]>(loadRecipeList, (items) => items)

/** The recipe as the API holds it, for the editor. */
export const useRecipeDetail = (recipeId: string) => useLoaded(() => loadRecipe(recipeId), (detail: RecipeDetail) => detail)

/** A recipe as it is shown to be read; one view is recorded for it, once it has come from the server. */
export function useRecipeRead(recipeId: string) {
  let recorded = false
  async function loadAndRecordView() {
    const loaded = await loadRecipe(recipeId)
    if (!recorded && !loaded.fromCache) {
      recorded = true
      void recordRecipeView(recipeId)
    }
    return loaded
  }
  return useLoaded(loadAndRecordView, (detail): Recipe => recipeFromApi(detail))
}
