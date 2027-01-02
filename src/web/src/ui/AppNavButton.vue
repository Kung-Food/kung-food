<script setup lang="ts">
import { computed } from 'vue'
import AppIcon from './AppIcon.vue'
import type { AppIconName } from './icons'
import { formatTally, getNavItemClasses } from './navItemLook'

const props = defineProps<{
  label: string
  icon: AppIconName
  /** Marks the button when the page shown is one it leads to. */
  current?: boolean
  /** A count shown on the button. Give `accessibleName` with it, since the badge itself is hidden from assistive technology. */
  badge?: number
  accessibleName?: string
}>()

const badgeText = computed(() => formatTally(props.badge))
</script>

<template>
  <button
    type="button"
    :aria-current="current ? 'true' : undefined"
    :aria-label="accessibleName"
    :class="[getNavItemClasses('stacked', !!current), current ? '' : 'data-[state=open]:bg-white/10']"
  >
    <AppIcon :name="icon" class="size-5.5 shrink-0" />
    <span class="max-w-full min-w-0 truncate">{{ label }}</span>
    <span
      v-if="badgeText"
      aria-hidden="true"
      class="absolute top-0.5 left-1/2 ml-2.5 rounded-full bg-mark px-1.5 text-xs leading-5 font-semibold text-mark-ink tabular-nums"
      data-nav-badge
    >
      {{ badgeText }}
    </span>
  </button>
</template>
