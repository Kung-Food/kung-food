<script setup lang="ts">
import type { PantryLocationDetail, PantryStockDetail, StockState } from '@/api'
import AppLongRows from '@/ui/AppLongRows.vue'
import PantryStockRow from './PantryStockRow.vue'

defineProps<{
  location: PantryLocationDetail
  readState: (stock: PantryStockDetail) => StockState
  selectedId: string | null
  offline: boolean
  movable: boolean
  isOnList: (stock: PantryStockDetail) => boolean
  /** An item can be put on the shopping list now. */
  shoppable: boolean
  /** The item last acted on, whose row is always drawn. */
  keep: string | null
  /** How many of the page's first rows are this location's. */
  drawnFirst: number
}>()
const emit = defineEmits<{ open: [stockId: string]; choose: [stockId: string, state: StockState]; addToShopping: [name: string]; move: [stockId: string]; copy: [stockId: string] }>()
</script>

<template>
  <section class="min-w-0" data-pantry-location :data-location-id="location.id">
    <div class="mb-2 flex items-baseline justify-between gap-2 md:block">
      <h2 class="min-w-0 text-[1.3125rem] break-words md:text-2xl">{{ location.name }}</h2>
      <p class="shrink-0 text-sm text-ink-muted" data-pantry-location-count>{{ location.stock.length }} {{ location.stock.length === 1 ? 'item' : 'items' }}</p>
    </div>
    <ul>
      <AppLongRows v-slot="{ item: stock }" :items="location.stock" :label="(stock) => stock.name" :first="drawnFirst" :keep="keep" remember="pantry">
        <PantryStockRow
          :stock="stock"
          :state="readState(stock)"
          :selected="selectedId === stock.id"
          :offline="offline"
          :movable="movable"
          :on-list="isOnList(stock)"
          :shoppable="shoppable"
          @open="emit('open', stock.id)"
          @choose="emit('choose', stock.id, $event)"
          @add-to-shopping="emit('addToShopping', stock.name)"
          @move="emit('move', stock.id)"
          @copy="emit('copy', stock.id)"
        />
      </AppLongRows>
    </ul>
  </section>
</template>
