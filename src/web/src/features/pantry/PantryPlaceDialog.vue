<script setup lang="ts">
import { computed, nextTick, ref, shallowRef, watch } from 'vue'
import type { PantryLocationDetail, PantryStockDetail } from '@/api'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { isSameStock } from './pantryFoods'
import { needsConnection } from './pantrySource'

const props = defineProps<{
  mode: 'move' | 'copy'
  stock: PantryStockDetail
  locations: PantryLocationDetail[]
  /** A change of the pantry is on its way. */
  busy: boolean
  offline: boolean
  focusAfterClose: () => Pick<HTMLElement, 'focus'> | null | undefined
}>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ choose: [locationId: string] }>()

const locked = computed(() => props.busy || props.offline)
const title = computed(() => `${props.mode === 'move' ? 'Move' : 'Copy'} ${props.stock.name} to`)
const listPlaces = () =>
  props.locations
    .filter((location) => !location.stock.some((held) => held.id === props.stock.id))
    .map((location) => ({ id: location.id, name: location.name, taken: location.stock.some((held) => isSameStock(held, props.stock)) }))
/** Listed on opening, then held still while a change runs and while the dialog fades, so that nothing moves under a second press. */
const places = shallowRef(listPlaces())
watch([open, () => props.locations, () => props.stock, () => props.busy], ([isOpen, , , busy], [wasOpen]) => {
  if (!isOpen || (busy && wasOpen)) return
  places.value = listPlaces()
  if (places.value.length === 0) open.value = false
})

const settleAfter = 400
/** Off for a moment after opening: the second press of a double press on the menu lands here. */
const settled = ref(false)
let settling: ReturnType<typeof setTimeout> | undefined
watch(
  open,
  (isOpen) => {
    clearTimeout(settling)
    settled.value = false
    if (isOpen) settling = setTimeout(() => (settled.value = true), settleAfter)
  },
  { immediate: true },
)
const findCancel = (content: HTMLElement) => content.querySelector<HTMLElement>('[data-pantry-place-cancel]')

let pressed: HTMLElement | null = null
function choose(locationId: string, event: MouseEvent) {
  pressed = event.currentTarget as HTMLElement
  emit('choose', locationId)
}
// A button loses focus while it is off; a refusal leaves the dialog open, so give it back.
watch(
  () => props.busy,
  async (busy) => {
    if (busy || !open.value) return
    await nextTick()
    pressed?.focus()
    pressed = null
  },
)
</script>

<template>
  <AppDialog v-model:open="open" :title="title" :persistent="busy || !settled" :focus-on-open="findCancel" :focus-after-close="focusAfterClose">
    <div class="space-y-2" :class="{ 'pointer-events-none': !settled }" data-pantry-place-dialog>
      <AppButton
        v-for="place in places"
        :key="place.id"
        class="w-full"
        variant="secondary"
        :disabled="!open || locked || place.taken"
        :data-pantry-place="place.id"
        @click="choose(place.id, $event)"
      >
        <span class="min-w-0 [overflow-wrap:anywhere]">{{ place.name }}</span>
        <template v-if="place.taken">
          <span class="sr-only">, </span>
          <span class="shrink-0 text-sm font-normal text-ink-muted">Already there</span>
        </template>
      </AppButton>
      <p v-if="offline" class="text-sm text-ink-muted" data-pantry-place-offline>{{ needsConnection }}</p>
    </div>
    <template #actions>
      <AppButton variant="quiet" label="Cancel" :disabled="busy" data-pantry-place-cancel @click="open = false" />
    </template>
  </AppDialog>
</template>
