import {
  getHouseholdModelKey,
  removeHouseholdModelKey,
  saveHouseholdModelKey,
  testHouseholdModelKey,
  type HouseholdModelKeySave,
  type HouseholdModelKeyStatus,
} from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'

export async function loadHouseholdModelKey(): Promise<HouseholdModelKeyStatus> {
  const householdId = await useHouseholdStore().resolve()
  return (await getHouseholdModelKey({ path: { householdId } })).data
}

export async function saveModelKey(householdId: string, key: HouseholdModelKeySave) {
  await saveHouseholdModelKey({ path: { householdId }, body: key })
}

export async function removeModelKey(householdId: string) {
  await removeHouseholdModelKey({ path: { householdId } })
}

export async function testModelKey(householdId: string) {
  await testHouseholdModelKey({ path: { householdId } })
}
