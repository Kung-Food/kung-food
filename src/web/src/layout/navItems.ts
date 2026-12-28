import type { AppIconName } from '@/ui/icons'

interface NavItem {
  label: string
  to: string
  icon: AppIconName
  alsoUnder?: string[]
}

const tonight: NavItem = { label: 'Tonight', to: '/tonight', icon: 'lucide:flame' }
const recipes: NavItem = { label: 'Recipes', to: '/recipes', icon: 'lucide:book-open' }
const plan: NavItem = { label: 'Plan', to: '/plan', icon: 'lucide:calendar-days' }
const rest: NavItem[] = [
  { label: 'Pantry', to: '/pantry', icon: 'lucide:refrigerator' },
  { label: 'Shopping', to: '/shopping', icon: 'lucide:list-checks' },
]

export const sideNavItems: NavItem[] = [
  tonight,
  recipes,
  { label: 'Cookbooks', to: '/cookbooks', icon: 'lucide:library' },
  plan,
  { label: 'Menus', to: '/menus', icon: 'lucide:utensils-crossed' },
  ...rest,
]

// The bottom bar has no room for more entries, so cookbooks sit under Recipes and menus under Plan there.
export const tabNavItems: NavItem[] = [tonight, { ...recipes, alsoUnder: ['/cookbooks'] }, { ...plan, alsoUnder: ['/menus'] }, ...rest]
