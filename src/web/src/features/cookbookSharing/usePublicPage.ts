import { nextTick, ref } from 'vue'
import { toFailure } from '@/features/recipe/recipeSource'
import { buildPublicPageLink } from './sharingText'

/** What reads and changes one public page; `load` and `turnOn` answer the page's path. */
export interface PublicPageSource {
  load: () => Promise<string | null>
  turnOn: () => Promise<string>
  turnOff: () => Promise<void>
  /** What is said when the server cannot be reached. */
  unreachable: string
}

/** A public page of a cookbook or a recipe: its link while it is on, and turning it on and off. */
export function usePublicPage(source: PublicPageSource) {
  const link = ref<string | null>(null)
  const loaded = ref(false)
  const working = ref(false)
  const problem = ref<string | null>(null)
  const announcement = ref('')

  const readFailure = (error: unknown) => {
    const failure = toFailure(error)
    return failure.kind === 'unreachable' ? source.unreachable : failure.message
  }

  async function announce(text: string) {
    announcement.value = ''
    await nextTick()
    announcement.value = text
  }

  async function load() {
    problem.value = null
    try {
      const path = await source.load()
      link.value = path ? buildPublicPageLink(path, window.location.origin) : null
      loaded.value = true
    } catch (error) {
      problem.value = readFailure(error)
    }
  }

  async function run(action: () => Promise<void>) {
    if (working.value) return
    working.value = true
    problem.value = null
    try {
      await action()
    } catch (error) {
      problem.value = readFailure(error)
    } finally {
      working.value = false
    }
  }

  const turnOn = () =>
    run(async () => {
      link.value = buildPublicPageLink(await source.turnOn(), window.location.origin)
      await announce('Public page on.')
    })

  const turnOff = () =>
    run(async () => {
      await source.turnOff()
      link.value = null
      await announce('Public page off.')
    })

  async function copy(field: HTMLInputElement | null) {
    if (!link.value) return
    try {
      await navigator.clipboard.writeText(link.value)
      await announce('The link was copied.')
    } catch {
      field?.select()
      await announce('The link could not be copied. It is selected: copy it yourself.')
    }
  }

  function reset() {
    link.value = null
    loaded.value = false
    problem.value = null
    announcement.value = ''
  }

  return { link, loaded, working, problem, announcement, load, turnOn, turnOff, copy, reset }
}
