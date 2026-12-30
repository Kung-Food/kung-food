<script setup lang="ts">
import { computed, nextTick, onMounted, ref, useTemplateRef, watch } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppSuggestionChip from '@/ui/AppSuggestionChip.vue'
import AppTagInput from '@/ui/AppTagInput.vue'
import { isRepeatedClick, stopHeldEnter } from '@/ui/repeatedPress'
import { loadRecipeTags } from '../recipeSource'
import { SUGGESTIONS_MAX, suggestTags, TAGS_MAX, type TagCount } from '../tags/tags'
import type { RecipeEditor } from './recipeEditor'
import { formatPlural, useEditorMoves } from './useEditorMoves'
import { useTagSuggestions } from './useTagSuggestions'

const props = defineProps<{ editor: RecipeEditor; errors: Record<string, string> }>()

const { announce } = useEditorMoves()
const query = ref('')
const notice = ref('')
const household = ref<TagCount[]>([])
const root = useTemplateRef<HTMLElement>('root')
const { offered, asking, ask, suggestions: suggested, refusal } = useTagSuggestions(props.editor)

onMounted(async () => {
  household.value = (await loadRecipeTags()) ?? []
})

const suggestions = computed(() => suggestTags(household.value, query.value, props.editor.draft.tags).slice(0, SUGGESTIONS_MAX))

const problem = computed(
  () =>
    props.errors.tags ??
    Object.entries(props.errors)
      .filter(([name]) => name.startsWith('tags['))
      .map(([, message]) => message)[0],
)

function say(message: string) {
  notice.value = message
  if (message) announce(message)
}

async function submit(text: string) {
  say(props.editor.addTag(text))
  await nextTick()
  query.value = ''
}

function remove(label: string) {
  say(props.editor.removeTag(label))
}

const noneLeft = 'No other tag to suggest.'

watch(
  () => suggested.value.length,
  (count) => {
    if (count > 0 && notice.value === noneLeft) notice.value = ''
  },
)

async function suggest(event: MouseEvent) {
  if (isRepeatedClick(event)) return
  notice.value = ''
  const hadFocus = root.value?.contains(document.activeElement)
  const answered = await ask()
  if (answered && suggested.value.length > 0) announce(`${formatPlural(suggested.value.length, 'tag')} suggested.`)
  else if (answered && props.editor.draft.tags.length < TAGS_MAX) say(noneLeft)
  await nextTick()
  if (hadFocus && document.activeElement === document.body) (root.value?.querySelector<HTMLElement>('[data-suggest-tags]') ?? root.value)?.focus({ preventScroll: true })
}

async function accept(label: string, at: number) {
  say(props.editor.addTag(label))
  await nextTick()
  const left = [...(root.value?.querySelectorAll<HTMLElement>('[data-suggested-tag]') ?? [])]
  ;(left[at] ?? left.at(-1) ?? root.value)?.focus()
}
</script>

<template>
  <div ref="root" role="group" aria-label="Tags" tabindex="-1" data-tags-editor>
    <AppTagInput
      v-model:query="query"
      label="Add a tag"
      placeholder="Add a tag"
      underline
      name="tags"
      :tags="editor.draft.tags"
      :suggestions="suggestions"
      :notice="notice"
      :error="problem"
      @submit="submit"
      @pick="submit"
      @announce="announce"
      @remove="remove"
    >
      <template #after>
        <AppButton v-if="offered" class="pointer-coarse:min-h-11" variant="secondary" small icon="lucide:sparkles" label="Suggest tags" :loading="asking" :disabled="asking" data-suggest-tags @click="suggest" @keydown="stopHeldEnter" />
      </template>
    </AppTagInput>
    <div v-if="suggested.length > 0" class="mt-2 flex flex-wrap items-center gap-2 pointer-coarse:gap-3" data-suggested-tags>
      <span class="text-sm text-ink-muted">Suggested</span>
      <AppSuggestionChip
        v-for="(suggestion, at) in suggested"
        :key="suggestion.label"
        :label="suggestion.label"
        :is-new="suggestion.isNew"
        :name="`Add ${suggestion.isNew ? 'new tag' : 'tag'} ${suggestion.label}`"
        data-suggested-tag
        @pick="accept(suggestion.label, at)"
      />
    </div>
    <p v-if="refusal" class="mt-2 text-sm text-error" role="alert" data-suggest-tags-refusal>{{ refusal }}</p>
  </div>
</template>
