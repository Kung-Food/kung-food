<script setup lang="ts">
import { useTemplateRef, watch } from 'vue'
import UTabs from '@nuxt/ui/components/Tabs.vue'

type TabItem = { label: string; value: string }

const model = defineModel<string>()

const props = defineProps<{ items: TabItem[] }>()
defineSlots<{ default?: (props: { item: TabItem }) => unknown }>()

const tabs = useTemplateRef('tabs')

/** Scrolls the row so the chosen tab is in the middle, with its neighbours in view. */
function centerChosenTab() {
  const tab = tabs.value?.triggersRef[props.items.findIndex(({ value }) => value === model.value)]?.$el as HTMLElement | undefined
  const list = tab?.closest('[role="tablist"]')
  if (list && tab) list.scrollLeft = tab.offsetLeft - (list.clientWidth - tab.offsetWidth) / 2
}
watch(model, centerChosenTab, { flush: 'post' })
</script>

<template>
  <UTabs
    ref="tabs"
    v-model="model"
    :items="items"
    :content="Boolean($slots.default)"
    variant="link"
    size="md"
    class="w-full"
    :ui="{ list: 'overflow-x-auto overflow-y-hidden overscroll-x-contain motion-safe:scroll-smooth [scrollbar-width:none]', trigger: 'kf-hit shrink-0 min-h-(--kf-control) min-w-(--kf-control) justify-center text-(length:--kf-control-text)', indicator: 'bottom-0 bg-(--kf-link)' }"
  >
    <template v-if="$slots.default" #content="{ item }">
      <slot :item="item as TabItem" />
    </template>
  </UTabs>
</template>
