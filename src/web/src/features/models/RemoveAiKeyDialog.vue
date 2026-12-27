<script setup lang="ts">
import { ref } from 'vue'
import { ApiProblem } from '@/api'
import { findPanelControl } from '@/features/account/findPanelControl'
import { toFailure } from '@/features/recipe/recipeSource'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { useAppToast } from '@/ui/useAppToast'
import * as text from './aiKeyText'
import { removeModelKey } from './householdModelKeySource'

const props = defineProps<{ householdId: string; blocked: boolean; removed: () => Promise<unknown>; reloadHousehold: () => Promise<unknown> }>()
const open = defineModel<boolean>('open', { default: false })
// Kept, because the dialog's owner can be gone by the time the server answers.
const { householdId, removed, reloadHousehold } = props

const toast = useAppToast()
const working = ref(false)

const findFocusTarget = () => findPanelControl('[data-ai-key-remove]:enabled', '[data-ai-key-test]:enabled', '[data-ai-key-form] select:enabled')

async function remove() {
  if (working.value || props.blocked) return
  working.value = true
  try {
    await removeModelKey(householdId)
  } catch (error) {
    toast.fail(toFailure(error).message, text.removeFailedTitle)
    if (error instanceof ApiProblem && (error.status === 403 || error.status === 404)) {
      open.value = false
      await reloadHousehold()
    }
    return
  } finally {
    working.value = false
  }
  toast.say(text.removedToast)
  open.value = false
  await removed()
}
</script>

<template>
  <AppDialog v-model:open="open" :title="text.removeTitle" :persistent="working" :focus-after-close="findFocusTarget">
    <p>{{ text.removeText }}</p>
    <template #actions>
      <AppButton variant="secondary" :label="text.cancelLabel" :disabled="working" @click="open = false" />
      <AppButton variant="danger" :label="text.removeLabel" :loading="working" :disabled="blocked" data-ai-key-remove-confirm @click="remove" />
    </template>
  </AppDialog>
</template>
