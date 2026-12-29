<script setup lang="ts">
import { computed } from 'vue'
import type { PantryLocationDetail, PantryStockDetail } from '@/api'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { isSameStock } from './pantryFoods'

const props = defineProps<{
  mode: 'move' | 'copy'
  stock: PantryStockDetail
  locations: PantryLocationDetail[]
  /** A change of the pantry is on its way. */
  busy: boolean
  offline: boolean
  focusAfterClose: () => HTMLElement | null | undefined
}>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ choose: [locationId: string] }>()

const locked = computed(() => props.busy || props.offline)
const title = computed(() => `${props.mode === 'move' ? 'Move' : 'Copy'} ${props.stock.name} to`)
const places = computed(() =>
  props.locations
    .filter((location) => !location.stock.some((held) => held.id === props.stock.id))
    .map((location) => ({ id: location.id, name: location.name, taken: location.stock.some((held) => isSameStock(held, props.stock)) })),
)
</script>

<template>
  <AppDialog v-model:open="open" :title="title" :persistent="busy" :focus-after-close="focusAfterClose">
    <div class="space-y-2" data-pantry-place-dialog>
      <AppButton
        v-for="place in places"
        :key="place.id"
        class="w-full"
        variant="secondary"
        :disabled="locked || place.taken"
        :data-pantry-place="place.id"
        @click="emit('choose', place.id)"
      >
        <span class="min-w-0 [overflow-wrap:anywhere]">{{ place.name }}</span>
        <template v-if="place.taken">
          <span class="sr-only">, </span>
          <span class="shrink-0 text-sm font-normal text-ink-muted">Already there</span>
        </template>
      </AppButton>
    </div>
    <template #actions>
      <AppButton variant="quiet" label="Cancel" :disabled="locked" data-pantry-place-cancel @click="open = false" />
    </template>
  </AppDialog>
</template>
