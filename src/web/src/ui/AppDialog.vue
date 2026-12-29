<script setup lang="ts">
import { computed } from 'vue'
import UModal from '@nuxt/ui/components/Modal.vue'

const open = defineModel<boolean>('open', { default: false })

const props = defineProps<{
  title: string
  description?: string
  /** Escape and a press outside leave it open, as while its action runs. */
  persistent?: boolean
  /** A selector for where the dialog is drawn instead of the page body, such as cook mode's night scope. */
  portal?: string
  /** Where focus goes when the dialog opens, given its content, instead of to its first control. */
  focusOnOpen?: (content: HTMLElement) => HTMLElement | null | undefined
  /** Where focus goes when the dialog closes, instead of back to what opened it; return nothing to use the default. */
  focusAfterClose?: () => Pick<HTMLElement, 'focus'> | null | undefined
}>()

const content = computed(() => ({
  onOpenAutoFocus: (event: Event) => {
    const target = props.focusOnOpen?.(event.target as HTMLElement)
    if (!target || target.matches(':disabled')) return
    event.preventDefault()
    target.focus()
  },
  onCloseAutoFocus: (event: Event) => {
    const target = props.focusAfterClose?.()
    if (!target) return
    event.preventDefault()
    target.focus()
  },
}))
</script>

<template>
  <UModal v-model:open="open" :title="title" :description="description" :close="false" :dismissible="!persistent" :portal="portal ?? true" :content="content" :ui="{ content: 'max-w-md', title: '[overflow-wrap:anywhere]', description: '[overflow-wrap:anywhere]', body: '[overflow-wrap:anywhere]' }">
    <template #body>
      <slot />
    </template>
    <template #footer>
      <div class="flex w-full flex-wrap justify-end gap-2">
        <slot name="actions" />
      </div>
    </template>
  </UModal>
</template>
