<script setup lang="ts">
import type { StartPage } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import AppSegmentedControl from '@/ui/AppSegmentedControl.vue'
import { useAppToast } from '@/ui/useAppToast'
import { useSessionStore } from './useSessionStore'

const session = useSessionStore()
const online = useOnline()
const toast = useAppToast()

const options: { label: string; value: StartPage }[] = [
  { label: 'Tonight', value: 'Tonight' },
  { label: 'Recipes', value: 'Recipes' },
  { label: 'Shopping', value: 'Shopping' },
]

/** Saves the page pressed, saying so when it cannot be saved. */
async function choosePage(page: string | undefined) {
  const failure = await session.chooseStartPage(page as StartPage)
  if (failure) toast.fail(failure.message)
}
</script>

<template>
  <AppSegmentedControl
    label="Start page"
    :options="options"
    :model-value="session.startPage"
    :disabled="!online || !session.account"
    @update:model-value="choosePage"
  />
</template>
