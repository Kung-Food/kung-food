import { reactive, ref } from 'vue'
import { ApiProblem, type PhoneDetail } from '@/api'
import { useReading } from '@/features/account/useReading'
import { toFailure } from '@/shared/failure'
import { useErrorToast } from '@/ui/useErrorToast'
import { endPhoneSignIn, loadPhones } from './phonesSource'

/** The phones signed in to the account with the mobile app. */
export function usePhones() {
  const list = useReading(loadPhones)
  const working = ref(false)
  const problem = ref<string | null>(null)
  const announcement = ref('')
  useErrorToast(problem, 'Could not sign the phone out')

  async function signOut(phone: PhoneDetail) {
    if (working.value) return
    working.value = true
    problem.value = null
    announcement.value = ''
    // Before reading again, so that a read that fails never leaves a signed-out phone listed.
    const drop = () => (list.value = list.value?.filter((other) => other.id !== phone.id) ?? null)
    try {
      await endPhoneSignIn(phone.id)
      drop()
      await list.load()
      announcement.value = `${phone.name} is signed out.`
    } catch (error) {
      problem.value = toFailure(error).message
      if (error instanceof ApiProblem && error.status === 404) {
        drop()
        await list.load()
      }
    } finally {
      working.value = false
    }
  }

  return reactive({ list, working, announcement, signOut })
}

export type Phones = ReturnType<typeof usePhones>
