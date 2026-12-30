<script setup lang="ts">
import AppChip from './AppChip.vue'
import AppIcon from './AppIcon.vue'
import { isRepeatedClick, stopHeldEnter } from './repeatedPress'

/** A chip that adds what it names when pressed; dashed, so it is told from what is already added. */
defineProps<{ label: string; isNew?: boolean; name: string }>()
const emit = defineEmits<{ pick: [] }>()

function pick(event: MouseEvent) {
  if (!isRepeatedClick(event)) emit('pick')
}
</script>

<template>
  <button
    type="button"
    class="kf-hit inline-flex min-h-(--kf-chip) max-w-full cursor-pointer items-center gap-1.5 rounded-full border border-dashed border-line-strong pr-3 pl-2.5 text-sm font-semibold text-ink"
    :aria-label="name"
    @mousedown.prevent
    @click="pick"
    @keydown="stopHeldEnter"
  >
    <AppIcon name="lucide:plus" class="size-4 shrink-0" aria-hidden="true" />
    <span class="min-w-0 py-1 [overflow-wrap:anywhere]">{{ label }}</span>
    <AppChip v-if="isNew" label="New" />
  </button>
</template>
