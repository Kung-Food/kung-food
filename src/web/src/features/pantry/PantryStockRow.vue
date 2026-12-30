<script setup lang="ts">
import { computed } from 'vue'
import type { PantryStockDetail, StockState } from '@/api'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'

const props = defineProps<{
  stock: PantryStockDetail
  /** The state shown, which may not be saved yet. */
  state: StockState
  /** The item's panel is open. */
  selected: boolean
  offline: boolean
  /** There is another location to move or copy to. */
  movable: boolean
  onList: boolean
  /** The item can be put on the shopping list now. */
  shoppable: boolean
}>()
const emit = defineEmits<{ open: []; choose: [state: StockState]; addToShopping: []; move: []; copy: [] }>()

const states: StockState[] = ['Have', 'Low', 'Out']
const tones: Partial<Record<StockState, string>> = {
  Low: 'bg-tone-caution text-tone-caution-ink',
  Out: 'bg-tone-bad text-tone-bad-ink',
}

const items = computed(() => {
  const entries: MenuItem[] = states.map((state) => ({
    label: state,
    checked: state === props.state,
    data: { 'data-pantry-choose-state': state },
    onSelect: () => emit('choose', state),
  }))
  entries.push({
    label: props.onList ? 'On your shopping list' : 'Add to shopping list',
    startsGroup: true,
    disabled: props.onList || !props.shoppable,
    data: { 'data-pantry-menu-shopping': '' },
    onSelect: () => emit('addToShopping'),
  })
  if (props.movable) {
    entries.push(
      { label: 'Move to…', startsGroup: true, data: { 'data-pantry-move': '' }, onSelect: () => emit('move') },
      { label: 'Copy to…', data: { 'data-pantry-copy': '' }, onSelect: () => emit('copy') },
    )
  }
  return entries
})
</script>

<template>
  <li
    class="flex items-center gap-2 border-t border-line"
    :class="selected ? '-mx-2.5 rounded-xl bg-accent-soft px-2.5' : ''"
    data-pantry-stock
    :data-stock-id="stock.id"
    :data-food-id="stock.foodId ?? undefined"
    :data-own-item="stock.foodId ? undefined : ''"
    :data-state="state"
    :data-selected="selected || undefined"
  >
    <button type="button" class="flex min-h-12 min-w-0 flex-1 items-center gap-2 py-1 text-left leading-tight" data-pantry-open @click="emit('open')">
      <span class="min-w-0 [overflow-wrap:anywhere]" data-pantry-stock-name>{{ stock.name }}</span>
      <template v-if="state !== 'Have'">
        <span class="sr-only">, </span>
        <span class="shrink-0 rounded-[7px] px-2.5 py-1 text-sm font-semibold" :class="tones[state]" data-pantry-state-tag>{{ state }}</span>
      </template>
    </button>
    <AppMenu :label="`More for ${stock.name}`" :items="items">
      <template #trigger>
        <AppIconButton icon="lucide:ellipsis" :label="`More for ${stock.name}`" :disabled="offline" data-pantry-menu />
      </template>
    </AppMenu>
  </li>
</template>
