<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import type { OAuthConsentDetail } from '@/api'
import { useSessionStore } from '@/features/session/useSessionStore'
import { toFailure } from '@/shared/failure'
import { readPermission, tokenPermissions } from '@/features/mcp/connectClaudeText'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckboxGroup, { type CheckboxOption } from '@/ui/AppCheckboxGroup.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppSelect from '@/ui/AppSelect.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { answerConsent, continueAuthorization, loadConsent, type ConsentRequest } from './consentSource'
import { aboutAppSignIn, aboutConsent, allowLabel, appSignInCaution, appSignInTitle, cancelSignInLabel, formatPhoneSignIn, signInLabel, formatAskingTitle, formatSelfGivenName, denyLabel, householdLabel, loopbackWarning, noRequest, notAccepted, permissionsLabel, formatReturnNotice } from './consentText'

const route = useRoute()
const session = useSessionStore()
const asText = (value: unknown) => (typeof value === 'string' ? value : '')
const request = computed<ConsentRequest>(() => ({
  clientId: asText(route.query.client_id),
  redirectUri: asText(route.query.redirect_uri),
  scope: asText(route.query.scope),
  phoneName: [route.query.phone_name ?? []].flat().join(','),
  query: route.fullPath.split('?')[1] ?? '',
}))

const details = ref<OAuthConsentDetail | null>(null)
const failure = ref<string | null>(null)
useErrorToast(() => (details.value ? failure.value : null))
const household = ref('')
const chosen = ref<string[]>([readPermission])
const working = ref(false)
const state = computed(() => (!request.value.clientId || !request.value.redirectUri ? 'empty' : details.value ? 'ready' : failure.value ? 'refused' : 'loading'))

const options: CheckboxOption[] = tokenPermissions.map((permission) => ({
  label: permission.label,
  value: permission.value,
  description: permission.allows,
  fixed: permission.value === readPermission,
  attrs: permission.hook ? { [permission.hook]: '' } : undefined,
}))
/** Set when the Kung Food app asks: there is nothing to choose then. */
const phone = computed(() => details.value?.phoneName ?? null)
const households = computed(() => (details.value?.households ?? []).map((h) => ({ label: h.name, value: h.id })))

onMounted(async () => {
  if (state.value === 'empty') return
  try {
    details.value = await loadConsent(request.value)
    household.value = details.value.households[0]?.id ?? ''
    chosen.value = [readPermission, ...details.value.requested]
  } catch (error) {
    failure.value = toFailure(error).message
  }
})

async function answer(allow: boolean) {
  if (working.value) return
  working.value = true
  failure.value = null
  try {
    await answerConsent(
      request.value,
      allow,
      allow && !phone.value ? household.value : undefined,
      allow && !phone.value ? chosen.value.filter((value) => value !== readPermission) : undefined,
    )
    continueAuthorization(request.value.query)
  } catch (error) {
    failure.value = toFailure(error).message
    working.value = false
  }
}
</script>

<template>
  <div class="mx-auto flex min-h-dvh max-w-md flex-col justify-center gap-5 p-4 sm:p-6" data-consent :data-state="state">
    <p class="font-heading text-xl font-bold">Kung Food</p>

    <p v-if="state === 'empty'" class="text-ink-muted" data-consent-empty>{{ noRequest }}</p>
    <p v-else-if="state === 'loading'" class="text-ink-muted">Loading…</p>
    <AppAlert v-else-if="state === 'refused'" data-consent-refused>{{ failure || notAccepted }}</AppAlert>

    <template v-else-if="phone">
      <div>
        <div class="flex items-center gap-1">
          <h1 class="text-title font-semibold">{{ appSignInTitle }}</h1>
          <AppInfo label="About signing in the app" data-consent-about>
            <p v-for="line in aboutAppSignIn" :key="line">{{ line }}</p>
          </AppInfo>
        </div>
        <p class="mt-1 text-ink-muted break-words" data-consent-phone>{{ formatPhoneSignIn(phone, session.account?.email ?? '') }}</p>
      </div>

      <AppAlert tone="caution" data-consent-caution>{{ appSignInCaution }}</AppAlert>

      <form class="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end" novalidate @submit.prevent="answer(true)">
        <AppButton variant="secondary" :label="cancelSignInLabel" :disabled="working" data-consent-deny @click="answer(false)" />
        <AppButton type="submit" :label="signInLabel" :loading="working" data-consent-allow />
      </form>
    </template>

    <template v-else-if="details">
      <div>
        <div class="flex items-center gap-1">
          <h1 class="text-title font-semibold break-words" data-consent-who>{{ formatAskingTitle(details.clientHost) }}</h1>
          <AppInfo label="About connecting an app" data-consent-about>
            <p v-for="line in aboutConsent" :key="line">{{ line }}</p>
          </AppInfo>
        </div>
        <p class="mt-1 text-ink-muted" data-consent-name>{{ formatSelfGivenName(details.clientName) }}</p>
        <p class="mt-1 text-ink-muted break-words" data-consent-redirect>{{ formatReturnNotice(details.redirectHost) }}</p>
      </div>

      <AppAlert v-if="details.onlyLoopbackRedirects" tone="caution" data-consent-loopback>{{ loopbackWarning }}</AppAlert>

      <form class="space-y-4" novalidate @submit.prevent="answer(true)">
        <AppSelect v-if="households.length > 1" v-model="household" :label="householdLabel" :options="households" data-consent-household />
        <div class="space-y-2" data-consent-permissions>
          <p class="text-base font-medium text-ink">{{ permissionsLabel }}</p>
          <AppCheckboxGroup v-model="chosen" :label="permissionsLabel" :options="options" />
        </div>
        <div class="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
          <AppButton variant="secondary" :label="denyLabel" :disabled="working" data-consent-deny @click="answer(false)" />
          <AppButton type="submit" :label="allowLabel" :loading="working" :disabled="!household" data-consent-allow />
        </div>
      </form>
    </template>
  </div>
</template>
