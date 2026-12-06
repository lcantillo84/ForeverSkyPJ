import type { Permission } from '../api/auth'

export interface AdminNavItem {
  label: string
  to: string
  permission?: Permission
  group?: 'Settings'
}

export const adminNav: AdminNavItem[] = [
  { label: 'Plan my week', to: '/admin/plan', permission: 'AI.Use' },
  { label: 'Sky', to: '/admin/sky', permission: 'AI.Use' },
  { label: 'Social posts', to: '/admin/social', permission: 'AI.Use' },
  { label: 'Picture maker', to: '/admin/picture-maker', permission: 'AI.Use' },
  { label: 'Studio Facts', to: '/admin/studio-facts', permission: 'Studio.Edit' },
  { label: 'Users', to: '/admin/users', permission: 'Users.Manage', group: 'Settings' },
]

export function visibleNav(permissions: readonly Permission[]): AdminNavItem[] {
  return adminNav.filter((item) => !item.permission || permissions.includes(item.permission))
}

export type TabIconName = 'social' | 'today' | 'sell' | 'clients' | 'more'

export interface BottomTab {
  label: string
  icon: TabIconName
  to?: string
  permission?: Permission
}

export const bottomTabs: BottomTab[] = [
  { label: 'Social', icon: 'social', to: '/admin/social', permission: 'AI.Use' },
  { label: 'Today', icon: 'today' },
  { label: 'Sell', icon: 'sell' },
  { label: 'Clients', icon: 'clients' },
  { label: 'More', icon: 'more', to: '/admin/more' },
]

export function tabIsOpen(tab: BottomTab, permissions: readonly Permission[]): boolean {
  return tab.to !== undefined && (!tab.permission || permissions.includes(tab.permission))
}

export function activeTab(pathname: string): string {
  if (pathname === '/admin/social' || pathname.startsWith('/admin/social/')) return 'Social'
  return 'More'
}

export function moreNav(permissions: readonly Permission[]): AdminNavItem[] {
  const inTabs = new Set(bottomTabs.map((t) => t.to))
  return visibleNav(permissions).filter((item) => !inTabs.has(item.to))
}
