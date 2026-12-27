<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, useTemplateRef, watch } from 'vue'
import { ApiProblem, type HouseholdModelKeyDetail, type HouseholdModelProvider } from '@/api'
import { focusIfFree } from '@/features/account/focusIfFree'
import PanelFoot from '@/features/account/PanelFoot.vue'
import { toFailure } from '@/features/recipe/recipeSource'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppSelect from '@/ui/AppSelect.vue'
import { useAppToast } from '@/ui/useAppToast'
import * as text from './aiKeyText'
import { saveModelKey } from './householdModelKeySource'

const props = defineProps<{
  householdId: string
  /** The kept key, whose parts but the key itself are filled in. */
  stored: HouseholdModelKeyDetail | null
  blocked: boolean
  cancellable?: boolean
  saved: () => unknown
  reloadHousehold: () => unknown
}>()

const emit = defineEmits<{ cancel: [] }>()
// Kept, because the panel can be closed by the time the server answers.
const { householdId, saved, reloadHousehold, stored: opened } = props

type Field = 'key' | 'region' | 'address' | 'model'

const toast = useAppToast()
const form = useTemplateRef<HTMLElement>('form')
const provider = ref<HouseholdModelProvider | ''>(props.stored ? (props.stored.provider ?? '') : 'Anthropic')
const address = ref(props.stored?.address ?? '')
const region = ref(props.stored?.region ?? '')
const model = ref(props.stored?.model ?? '')
const key = ref('')
const errors = ref<Partial<Record<Field, string>>>({})
const working = ref(false)
let gone = false

onBeforeUnmount(() => (gone = true))
watch(provider, (chosen) => {
  errors.value = {}
  key.value = ''
  model.value = chosen === props.stored?.provider ? (props.stored.model ?? '') : ''
})

const options = computed(() => (provider.value === '' ? [text.chooseProviderOption, ...text.providerOptions] : text.providerOptions))
const takesAddress = computed(() => provider.value === 'OpenAICompatible')
const takesRegion = computed(() => provider.value === 'Bedrock')
const needsModel = computed(() => provider.value === 'OpenAI' || provider.value === 'OpenAICompatible')
const modelHint = computed(() => (provider.value === '' ? undefined : text.describeSuggestedModel(provider.value)))
// Saving a service that has a key with none typed would remove that key; another owner can change it while this form is open.
const keyRetyped = computed(() => provider.value === 'OpenAICompatible' && [opened, props.stored].some((kept) => kept?.provider === 'OpenAICompatible' && kept.hasKey))
const keyOptional = computed(() => provider.value === 'OpenAICompatible' && !keyRetyped.value)
const keyHint = computed(() => {
  if (keyRetyped.value) return text.retypedKeyHint
  return keyOptional.value ? text.optionalKeyHint : undefined
})
const locked = computed(() => props.blocked || working.value)

const complete = computed(
  () =>
    provider.value !== '' &&
    (!takesAddress.value || !!address.value.trim()) &&
    (!takesRegion.value || !!region.value.trim()) &&
    (!needsModel.value || !!model.value.trim()) &&
    (keyOptional.value || !!key.value.trim()),
)

async function save() {
  if (working.value || props.blocked || !complete.value || provider.value === '') return
  working.value = true
  errors.value = {}
  try {
    await saveModelKey(householdId, {
      provider: provider.value,
      key: key.value.trim() || undefined,
      address: takesAddress.value ? address.value.trim() : undefined,
      region: takesRegion.value ? region.value.trim() : undefined,
      model: model.value.trim() || undefined,
    })
    toast.say(text.savedToast)
    saved()
  } catch (error) {
    await showRefusal(error)
  } finally {
    working.value = false
  }
}

/** Puts a refused part's sentence under it; anything else is a toast, and what was typed stays. */
async function showRefusal(error: unknown) {
  const { message } = toFailure(error)
  const invalid = error instanceof ApiProblem && error.type === 'urn:kungfood:problem:model-key-invalid'
  const drawn: Record<Field, boolean> = { key: true, address: takesAddress.value, region: takesRegion.value, model: provider.value !== '' }
  const field = invalid ? (error.field as Field) : undefined
  // The button is in the panel's foot, outside the form.
  const findSaveButton = () => document.querySelector<HTMLElement>('[data-ai-key-save]')
  // A disabled field takes no focus.
  working.value = false
  if (field && drawn[field] && !gone) {
    errors.value = { [field]: message }
    await nextTick()
    if (!gone) focusIfFree(form.value?.querySelector<HTMLElement>('[aria-invalid="true"]'), form.value, findSaveButton())
    return
  }
  toast.fail(message, text.saveFailedTitle)
  if (error instanceof ApiProblem && (error.status === 403 || error.status === 404)) reloadHousehold()
  await nextTick()
  if (!gone) focusIfFree(findSaveButton())
}
</script>

<template>
  <div>
    <form id="ai-key-form" ref="form" class="space-y-4" novalidate data-ai-key-form @submit.prevent="save">
      <AppSelect v-model="provider" class="[&_select]:pr-0 [&_select]:pl-1" :label="text.providerLabel" :options="options" name="model-provider" :disabled="locked" />
      <AppField v-if="takesAddress" v-model="address" :label="text.addressLabel" type="url" :placeholder="text.addressPlaceholder" name="model-address" autocomplete="off" :error="errors.address" :disabled="locked" />
      <AppField v-if="takesRegion" v-model="region" :label="text.regionLabel" :placeholder="text.regionPlaceholder" name="model-region" autocomplete="off" :error="errors.region" :disabled="locked" />
      <AppField v-if="provider !== ''" v-model="model" :label="text.modelLabel" name="model-name" autocomplete="off" :help="modelHint" :error="errors.model" :disabled="locked" />
      <AppField v-model="key" :label="text.keyLabel" type="password" :reveal-name="text.keyRevealName" name="model-api-key" autocomplete="new-password" :help="keyHint" :error="errors.key" :disabled="locked" />
    </form>
    <PanelFoot>
      <AppButton v-if="cancellable" variant="secondary" :label="text.cancelLabel" :disabled="working" data-ai-key-cancel @click="emit('cancel')" />
      <AppButton class="flex-1" type="submit" form="ai-key-form" :label="text.saveLabel" :disabled="blocked || !complete" :loading="working" data-ai-key-save />
    </PanelFoot>
  </div>
</template>
