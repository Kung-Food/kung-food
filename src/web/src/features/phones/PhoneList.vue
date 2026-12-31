<script setup lang="ts">
import { computed, ref } from 'vue'
import type { PhoneDetail } from '@/api'
import { findPanelControl } from '@/features/account/findPanelControl'
import PanelFoot from '@/features/account/PanelFoot.vue'
import { findReadState } from '@/features/account/readingText'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { describeSignIn, describeTimes, needsConnection } from './phonesText'
import type { Phones } from './usePhones'

const props = defineProps<{ phones: Phones; online: boolean }>()

const leaving = ref<PhoneDetail | null>(null)
const state = computed(() => findReadState(props.phones.list, props.online))
const askOpen = computed({
  get: () => leaving.value !== null,
  set: (open: boolean) => {
    if (!open) leaving.value = null
  },
})

let signedOut: string | null = null

const focusAfterSigningOut = () => {
  const gone = signedOut !== null && !props.phones.list.value?.some((phone) => phone.id === signedOut)
  signedOut = null
  // The panel closes with the last phone, so focus goes where the page puts it then.
  if (gone && props.phones.list.value?.length === 0) return document.querySelector<HTMLElement>('[data-account-opens="add"]')
  return gone ? findPanelControl('[data-phone-sign-out]:not(:disabled)') : null
}

async function signOut() {
  const phone = leaving.value
  if (!phone || !props.online) return
  signedOut = phone.id
  await props.phones.signOut(phone)
  leaving.value = null
}
</script>

<template>
  <div data-phones :data-state="state">
    <p class="sr-only" role="status" aria-live="polite" data-phones-announcement>{{ phones.announcement }}</p>

    <ul v-if="phones.list.value?.length" class="divide-y divide-line border-y border-line">
      <li v-for="phone in phones.list.value" :key="phone.id" class="flex min-h-[3.375rem] items-center gap-3 py-2" data-phone>
        <span class="min-w-0 flex-1 [overflow-wrap:anywhere]">
          <span class="block font-semibold" data-phone-name>{{ phone.name }}</span>
          <span class="block text-sm text-ink-muted" data-phone-times>{{ describeTimes(phone, phones.list.value) }}</span>
        </span>
        <AppButton
          variant="secondary"
          small
          class="shrink-0"
          label="Sign out"
          :aria-label="`Sign out ${phone.name}, ${describeSignIn(phone, phones.list.value)}`"
          :disabled="!online || phones.working"
          data-phone-sign-out
          @click="leaving = phone"
        />
      </li>
    </ul>

    <p v-if="!online" class="mt-2 text-sm text-ink-muted" data-phones-offline>{{ needsConnection }}</p>
    <p v-else-if="state === 'loading'" class="text-ink-muted">Loading…</p>
    <div v-else-if="state === 'failed'" class="space-y-3">
      <AppAlert tone="caution" data-phones-load-failed>{{ phones.list.failure }}</AppAlert>
      <AppButton variant="secondary" label="Try again" data-phones-retry @click="phones.list.load()" />
    </div>

    <AppDialog v-model:open="askOpen" title="Sign out this phone?" :focus-after-close="focusAfterSigningOut">
      <p data-phone-sign-out-confirm>
        <strong>{{ leaving?.name }}</strong>, {{ leaving && describeSignIn(leaving, phones.list.value ?? []) }}, has to sign in again.
      </p>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="phones.working" data-phone-sign-out-cancel @click="leaving = null" />
        <AppButton variant="danger" label="Sign out" :loading="phones.working" data-phone-sign-out-yes @click="signOut" />
      </template>
    </AppDialog>
    <PanelFoot />
  </div>
</template>
