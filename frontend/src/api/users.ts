import { http } from '../lib/http'

export type Role = 'Owner' | 'Admin' | 'Viewer'
export const roles: Role[] = ['Owner', 'Admin', 'Viewer']

export interface UserSummary {
  id: string
  email: string
  displayName: string
  roles: Role[]
  isActive: boolean
  hasPassword: boolean
}

export interface PasswordLink {
  user: UserSummary
  link: string
  expiresAt: string
}

export interface UserInput {
  displayName: string
  role: Role
}

export const userKeys = {
  all: ['users'] as const,
  list: () => [...userKeys.all, 'list'] as const,
}

const json = (method: string, body?: unknown) => ({ method, body: body === undefined ? undefined : JSON.stringify(body) })

export const fetchUsers = () => http<UserSummary[]>('/api/users')
export const createUser = (input: UserInput & { email: string }) => http<PasswordLink>('/api/users', json('POST', input))
export const updateUser = ({ id, ...input }: UserInput & { id: string; isActive: boolean }) => http<UserSummary>(`/api/users/${id}`, json('PUT', input))
export const resetPassword = (id: string) => http<PasswordLink>(`/api/users/${id}/reset-password`, json('POST'))
export const deleteUser = (id: string) => http<void>(`/api/users/${id}`, json('DELETE'))
export const setPassword = (input: { userId: string; token: string; password: string }) => http<void>('/api/auth/set-password', json('POST', input))
