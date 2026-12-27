<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import { ApiProblem, type HouseholdModelKeyStatus } from '@/api'
import { findPanelControl } from '@/features/account/findPanelControl'
import { focusIfFree } from '@/features/account/focusIfFree'
import PanelFoot from '@/features/account/PanelFoot.vue'
import { findReadState, type Read } from '@/features/account/readingText'
import { needsConnectionToChange } from '@/features/household/householdNames'
import { toFailure } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppInfo from '@/ui/AppInfo.vue'
import { useAppToast } from '@/ui/useAppToast'
import AiKeyForm from './AiKeyForm.vue'
import * as text from './aiKeyText'
import RemoveAiKeyDialog from './RemoveAiKeyDialog.vue'
import { testModelKey } from './householdModelKeySource'

const props = defineProps<{
  householdId: string
  reading: Read<HouseholdModelKeyStatus>
  online: boolean
  /** Reads that household's key, and what follows from it, again. */
  refresh: (householdId: string) => Promise<unknown>
  /** The same, keeping what is shown until the answer comes. */
  reread: (householdId: string) => Promise<unknown>
  reloadHousehold: () => Promise<unknown>
}>()

const toast = useAppToast()
const state = computed(() => findReadState(props.reading, props.online))
const stored = computed(() => props.reading.value?.key ?? null)
const broken = computed(() => !!stored.value && text.needsSavingAgain(stored.value))
const blocked = computed(() => !props.online)

const parts = computed(() => {
  const key = stored.value
  if (!key?.provider) return []
  return [
    { label: text.providerLabel, value: text.formatProviderName(key.provider) },
    { label: text.addressLabel, value: key.address },
    { label: text.regionLabel, value: key.region },
    { label: text.modelLabel, value: key.model },
    { label: text.keyLabel, value: key.hasKey ? null : text.noKeyValue },
    { label: text.savedOnLabel, value: text.formatSavedDay(key.savedAt) },
  ].filter((part) => part.value)
})

const replacing = ref(false)
const removing = ref(false)
const testing = ref(false)
const result = ref<{ passed: boolean; message: string } | null>(null)
let turn = 0
let gone = false

onBeforeUnmount(() => (gone = true))
void props.reread(props.householdId)

function forgetResult() {
  turn++
  result.value = null
  testing.value = false
}

watch(() => stored.value?.savedAt, forgetResult)

async function focusControl(...selectors: string[]) {
  await nextTick()
  if (!gone) findPanelControl(...selectors)?.focus()
}

/** Focuses a control after the server has answered, unless the person has since moved elsewhere. */
async function returnFocus(...selectors: string[]) {
  await nextTick()
  if (!gone) focusIfFree(findPanelControl(...selectors))
}

async function replace() {
  forgetResult()
  replacing.value = true
  await focusControl('[data-ai-key-form] select')
}

async function cancelReplacing() {
  replacing.value = false
  await focusControl('[data-ai-key-replace]')
}

async function showChange() {
  forgetResult()
  replacing.value = false
  await props.refresh(props.householdId)
  await returnFocus('[data-ai-key-test]', '[data-ai-key-form] select')
}

async function retry() {
  await Promise.all([props.reloadHousehold(), props.refresh(props.householdId)])
  await returnFocus('[data-ai-key-test]', '[data-ai-key-form] select', '[data-ai-key-retry]')
}

async function test() {
  if (testing.value || blocked.value) return
  forgetResult()
  testing.value = true
  const mine = turn
  try {
    await testModelKey(props.householdId)
    if (mine === turn) result.value = { passed: true, message: text.testPassed }
  } catch (error) {
    await showTestRefusal(error, mine)
  } finally {
    if (mine === turn) testing.value = false
  }
  await returnFocus('[data-ai-key-test]', '[data-ai-key-form] select')
}

async function showTestRefusal(error: unknown, mine: number) {
  const { message } = toFailure(error)
  const status = error instanceof ApiProblem ? error.status : null
  if (status === 403 || status === 404) {
    const noKey = error instanceof ApiProblem && error.type === 'urn:kungfood:problem:no-model-key'
    toast.fail(message, text.testFailedTitle)
    if (!noKey) await props.reloadHousehold()
    else if (mine === turn) await props.reread(props.householdId)
    return
  }
  // A later answer about an earlier test must not redraw what is now being typed in.
  if (mine !== turn) return
  result.value = { passed: false, message }
  if (error instanceof ApiProblem && error.body.reason === 'needs-saving-again') await props.reread(props.householdId)
}
</script>

<template>
  <div class="space-y-5" data-ai-key>
    <p class="sr-only" role="status" aria-live="polite" data-ai-key-announcement>{{ result?.message }}</p>
    <p v-if="blocked" class="text-ink-muted" data-ai-key-offline>{{ needsConnectionToChange }}</p>

    <div v-if="state === 'failed'" class="space-y-3">
      <AppAlert tone="caution" data-ai-key-load-failed>{{ reading.failure }}</AppAlert>
      <AppButton variant="secondary" :label="text.tryAgainLabel" data-ai-key-retry @click="retry" />
    </div>
    <p v-else-if="state === 'loading'" class="text-ink-muted">{{ text.loadingText }}</p>
    <template v-else-if="state === 'ready'">
      <template v-if="!stored">
        <div class="flex items-start gap-1">
          <p>{{ text.addSentence }}</p>
          <AppInfo :label="text.aboutKeyLabel">
            <p v-for="line in text.aboutKey" :key="line">{{ line }}</p>
          </AppInfo>
        </div>
        <AiKeyForm :household-id="householdId" :stored="null" :blocked="blocked" :saved="showChange" :reload-household="reloadHousehold" />
      </template>

      <template v-else-if="broken">
        <AppAlert tone="caution" data-ai-key-broken>{{ stored.provider === null ? text.unknownProviderSentence : text.needsSavingSentence }}</AppAlert>
        <AiKeyForm :household-id="householdId" :stored="stored" :blocked="blocked" :saved="showChange" :reload-household="reloadHousehold" />
        <AppButton variant="quiet" class="-ml-(--kf-px) text-tone-bad-ink" :label="text.removeLabel" :disabled="blocked" data-ai-key-remove @click="removing = true" />
      </template>

      <AiKeyForm v-else-if="replacing" :household-id="householdId" :stored="stored" :blocked="blocked" cancellable :saved="showChange" :reload-household="reloadHousehold" @cancel="cancelReplacing" />

      <template v-else>
        <dl class="divide-y divide-line border-y border-line" data-ai-key-saved>
          <div v-for="part in parts" :key="part.label" class="flex gap-3 py-2">
            <dt class="shrink-0 text-ink-muted">{{ part.label }}</dt>
            <dd class="ml-auto min-w-0 text-right [overflow-wrap:anywhere]">{{ part.value }}</dd>
          </div>
        </dl>
        <div class="flex flex-wrap items-center gap-2">
          <AppButton :label="text.testLabel" :loading="testing" :disabled="blocked" data-ai-key-test @click="test" />
          <AppInfo :label="text.aboutTestLabel">
            <p>{{ text.aboutTest }}</p>
          </AppInfo>
          <AppButton class="ml-auto" variant="secondary" :label="text.replaceLabel" :disabled="blocked" data-ai-key-replace @click="replace" />
          <AppButton variant="quiet" class="text-tone-bad-ink" :label="text.removeLabel" :disabled="blocked" data-ai-key-remove @click="removing = true" />
        </div>
        <AppAlert v-if="result" role="none" :tone="result.passed ? 'good' : 'bad'" data-ai-key-result>{{ result.message }}</AppAlert>
        <PanelFoot />
      </template>
    </template>

    <RemoveAiKeyDialog v-if="removing" v-model:open="removing" :household-id="householdId" :blocked="blocked" :removed="showChange" :reload-household="reloadHousehold" />
    <PanelFoot v-if="state !== 'ready'" />
  </div>
</template>
