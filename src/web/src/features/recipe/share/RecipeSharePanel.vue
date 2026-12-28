<script setup lang="ts">
import PublicPageSection from '@/features/cookbookSharing/PublicPageSection.vue'
import { useOnline } from '@/features/export/useOnline'
import AppButton from '@/ui/AppButton.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { buildPublicRecipePageSource, publicRecipePageInfo, sharingNeedsConnection } from './publicRecipePage'

/** The panel that shares a recipe: its public page. */
const props = defineProps<{
  recipeId: string
  title: string
  focusAfterClose: () => HTMLElement | null | undefined
}>()
const open = defineModel<boolean>('open', { default: false })

const online = useOnline()
const source = buildPublicRecipePageSource(props.recipeId)
</script>

<template>
  <AppSidePanel v-model:open="open" beside :title="`Share ${title}`" :focus-after-close="focusAfterClose">
    <div class="space-y-3">
      <p v-if="!online" id="recipe-share-offline" class="text-ink-muted" data-recipe-share-offline>{{ sharingNeedsConnection }}</p>
      <PublicPageSection :source="source" :info="publicRecipePageInfo" offline-id="recipe-share-offline" :active="open" />
    </div>
    <template #foot>
      <AppButton class="flex-1" label="Done" data-recipe-share-close @click="open = false" />
    </template>
  </AppSidePanel>
</template>
