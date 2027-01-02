<script setup lang="ts">
import { computed, onBeforeUnmount } from 'vue'
import UDropdownMenu from '@nuxt/ui/components/DropdownMenu.vue'
import type { DropdownMenuItem } from '@nuxt/ui'
import AppIconButton from './AppIconButton.vue'
import type { AppIconName } from './icons'
import { formatTally } from './navItemLook'

export interface MenuItem {
  label: string
  icon?: AppIconName
  danger?: boolean
  disabled?: boolean
  /** Draws a line above the item. */
  startsGroup?: boolean
  /** Makes the item a menu item checkbox that says whether it is on; choosing the one that is on does nothing. */
  checked?: boolean
  to?: string
  /** Marks the link of the page that is shown. */
  current?: boolean
  /** A count of what is new there, hidden from assistive technology: give `accessibleName` with it. */
  badge?: number
  accessibleName?: string
  external?: boolean
  download?: boolean
  /** Hooks for the journeys, such as `{ 'data-recipe-edit': '' }`. */
  data?: Record<string, string>
  onSelect?: () => void
}

const props = defineProps<{ label: string; items: MenuItem[]; portal?: string }>()

// A chosen item runs once the menu has closed and given focus back to its button, so what it opens or focuses is not undone.
let pending: (() => void) | null = null
let fallback: ReturnType<typeof setTimeout> | undefined

function flush() {
  clearTimeout(fallback)
  const run = pending
  pending = null
  run?.()
}

/** Runs the chosen item after Reka has returned focus, two timers later. */
const runAfterClose = () => void setTimeout(() => setTimeout(flush, 0), 0)
onBeforeUnmount(() => clearTimeout(fallback))

const entries = computed<DropdownMenuItem[]>(() => {
  const toEntry = (item: MenuItem): DropdownMenuItem => ({
    label: item.label,
    icon: item.icon,
    to: item.to,
    external: item.external,
    download: item.download,
    badge: formatTally(item.badge),
    active: item.current,
    'aria-current': item.current ? 'page' : undefined,
    'aria-label': item.accessibleName,
    disabled: item.disabled,
    color: item.danger ? 'error' : undefined,
    // A menu checkbox does not pass attributes on, so its hooks go on the words.
    ...(item.checked === undefined ? item.data : { type: 'checkbox' as const, checked: item.checked, hooks: item.data }),
    onSelect:
      item.onSelect && !item.checked
        ? () => {
            pending = item.onSelect!
            fallback = setTimeout(flush, 1000)
          }
        : undefined,
  })
  const plain = props.items.filter((item) => !item.danger).flatMap((item): DropdownMenuItem[] => (item.startsGroup ? [{ type: 'separator' }, toEntry(item)] : [toEntry(item)]))
  const danger = props.items.filter((item) => item.danger).map(toEntry)
  return plain.length > 0 && danger.length > 0 ? [...plain, { type: 'separator' }, ...danger] : [...plain, ...danger]
})
</script>

<template>
  <UDropdownMenu
    :items="entries"
    :portal="portal ?? true"
    :content="{ align: 'end', sideOffset: 4, collisionPadding: 8, onCloseAutoFocus: runAfterClose }"
    :ui="{
      content: 'min-w-44',
      item: 'min-h-8 pointer-coarse:min-h-11 items-center px-2 text-sm pointer-coarse:text-base',
      itemLeadingIcon: 'size-4',
    }"
  >
    <slot name="trigger"><AppIconButton icon="lucide:ellipsis" :label="label" /></slot>
    <template #item-label="{ item }"><span v-bind="item.hooks" :class="{ 'font-semibold': item['aria-current'] }">{{ item.label }}</span></template>
    <template v-if="items.some((item) => item.badge)" #item-trailing="{ item }">
      <span v-if="item.badge" aria-hidden="true" class="rounded-full bg-mark px-1.5 text-xs leading-5 font-semibold text-mark-ink tabular-nums" data-menu-badge>{{ item.badge }}</span>
    </template>
  </UDropdownMenu>
</template>
