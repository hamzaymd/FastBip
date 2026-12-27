import type { IconName } from './icons'

/** Every route the app shell can link to; keeps Link's typed routes happy. */
export type NavPath =
  | '/'
  | '/orders'
  | '/stores'
  | '/tenant'
  | '/profile'
  | '/admin/users'
  | '/admin/tenants'

export interface NavItem {
  to: NavPath
  label: string
  icon: IconName
}

export interface NavSection {
  title: string
  items: NavItem[]
}

interface RoleFlags {
  isAdmin: boolean
  isEmployee: boolean
}

/**
 * The sidebar menu, grouped the way a SaaS workspace is: day-to-day work first,
 * platform administration last. Staff (employees) only take orders, so they do
 * not see business or platform sections at all.
 */
export function navigationFor({ isAdmin, isEmployee }: RoleFlags): NavSection[] {
  // Staff (employees) work on the order pad only; they have no other pages.
  if (isEmployee) {
    return [{ title: 'Workspace', items: [{ to: '/orders', label: 'Orders', icon: 'orders' }] }]
  }

  const workspace: NavItem[] = [
    { to: '/', label: 'Dashboard', icon: 'home' },
    { to: '/orders', label: 'Orders', icon: 'orders' },
    // The workspace and its stores share one page.
    { to: '/stores', label: 'Business', icon: 'business' },
  ]

  const sections: NavSection[] = [
    { title: 'Workspace', items: workspace },
    { title: 'Account', items: [{ to: '/profile', label: 'Profile', icon: 'profile' }] },
  ]

  if (isAdmin) {
    sections.push({
      title: 'Administration',
      items: [
        { to: '/admin/users', label: 'Users', icon: 'users' },
        { to: '/admin/tenants', label: 'Tenants', icon: 'tenants' },
      ],
    })
  }

  return sections
}

export function isActivePath(to: NavPath, pathname: string): boolean {
  return to === '/' ? pathname === '/' : pathname === to || pathname.startsWith(`${to}/`)
}

/** Page name for the topbar; falls back to the product name. */
export function pageTitle(sections: NavSection[], pathname: string): string {
  for (const section of sections) {
    for (const item of section.items) {
      if (isActivePath(item.to, pathname)) return item.label
    }
  }

  return 'FastBip'
}
