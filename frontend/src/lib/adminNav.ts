import type { Permission } from '../api/auth'

export interface AdminNavItem {
  label: string
  to: string
  permission?: Permission
  group?: 'Settings'
}

export const adminNav: AdminNavItem[] = [
  { label: 'Sky', to: '/admin/sky', permission: 'AI.Use' },
  { label: 'Social posts', to: '/admin/social', permission: 'AI.Use' },
  { label: 'Studio Facts', to: '/admin/studio-facts', permission: 'Studio.Edit' },
  { label: 'Users', to: '/admin/users', permission: 'Users.Manage', group: 'Settings' },
]

export function visibleNav(permissions: readonly Permission[]): AdminNavItem[] {
  return adminNav.filter((item) => !item.permission || permissions.includes(item.permission))
}
