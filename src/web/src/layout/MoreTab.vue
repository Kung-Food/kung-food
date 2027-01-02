<script setup lang="ts">
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import { formatNavAccessibleName, formatTabAccessibleName } from '@/features/cookbookActivity/cookbookActivityText'
import { useCookbookActivity } from '@/features/cookbookActivity/useCookbookActivity'
import { useSessionStore } from '@/features/session/useSessionStore'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import AppNavButton from '@/ui/AppNavButton.vue'
import { isUnder } from '@/ui/navItemLook'
import { accountNavItem, adminNavItem, moreNavItems } from './navItems'

const route = useRoute()
const session = useSessionStore()
const activity = useCookbookActivity()

const items = computed(() => {
  const personal = session.isInstanceAdmin ? [adminNavItem, accountNavItem] : [accountNavItem]
  return [...moreNavItems, ...personal].map((item): MenuItem => {
    const news = item.to === '/cookbooks' ? activity.total : 0
    return {
      ...item,
      current: isUnder(route.path, item.to),
      startsGroup: item === personal[0],
      badge: news,
      accessibleName: news > 0 ? formatNavAccessibleName(item.label, news) : undefined,
    }
  })
})
const current = computed(() => items.value.some((item) => item.current))
</script>

<template>
  <AppMenu label="More" :items="items">
    <template #trigger>
      <AppNavButton
        label="More"
        icon="lucide:ellipsis"
        :current="current"
        :badge="activity.total"
        :accessible-name="activity.total > 0 ? formatTabAccessibleName('More', activity.total) : undefined"
        data-more-tab
      />
    </template>
  </AppMenu>
</template>
