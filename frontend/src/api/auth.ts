import { http } from '../lib/http'

export type Permission =
  | 'Pilots.View'
  | 'Pilots.Edit'
  | 'Finance.View'
  | 'Finance.Edit'
  | 'Orders.View'
  | 'Orders.Manage'
  | 'Users.Manage'
  | 'AI.Use'
  | 'Studio.Edit'

export interface Me {
  email: string
  displayName: string
  roles: string[]
  permissions: Permission[]
  twoFactorEnabled: boolean
}

export interface LoginResult {
  me: Me | null
  requiresTwoFactor: boolean
}

export interface LoginInput {
  email: string
  password: string
}

export const authKeys = {
  me: ['auth', 'me'] as const,
}

export const fetchMe = () => http<Me>('/api/auth/me')

const post = <T>(url: string, body?: unknown) => http<T>(url, { method: 'POST', body: body === undefined ? undefined : JSON.stringify(body) })

export const login = (input: LoginInput) => post<LoginResult>('/api/auth/login', input)

export const loginTwoFactor = (input: { code: string; isRecoveryCode: boolean }) => post<LoginResult>('/api/auth/login-2fa', input)

export interface TwoFactorStatus {
  enabled: boolean
  sharedKey: string | null
  authenticatorUri: string | null
  recoveryCodesLeft: number
}

export const accountKeys = { twoFactor: ['account', '2fa'] as const, audit: ['audit'] as const }
export const fetchTwoFactor = () => http<TwoFactorStatus>('/api/account/2fa')
export const enableTwoFactor = (code: string) => post<{ recoveryCodes: string[] }>('/api/account/2fa/enable', { code })
export const disableTwoFactor = (password: string) => post<void>('/api/account/2fa/disable', { password })
export const changePassword = (input: { currentPassword: string; newPassword: string }) => post<void>('/api/account/password', input)
export const fetchAudit = () => http<{ at: string; actor: string; action: string; target: string }[]>('/api/audit')

export const logout = () => http<void>('/api/auth/logout', { method: 'POST' })
