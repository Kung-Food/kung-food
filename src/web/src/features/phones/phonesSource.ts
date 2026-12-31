import { listPhones, signOutPhone, type PhoneDetail } from '@/api'

export async function loadPhones(): Promise<PhoneDetail[]> {
  return (await listPhones()).data
}

export async function endPhoneSignIn(phoneId: string): Promise<void> {
  await signOutPhone({ path: { phoneId } })
}
