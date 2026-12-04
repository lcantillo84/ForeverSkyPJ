import type { ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router-dom'
import type { Permission } from '../api/auth'
import { useMe } from '../hooks/useAuth'
import { FullPageMessage } from './FullPageMessage'

interface Props {
  children: ReactNode
  permission?: Permission
}

export function RequireAuth({ children, permission }: Props) {
  const { data: me, isPending, isError } = useMe()
  const location = useLocation()

  if (isPending) return <FullPageMessage text="Loading…" />
  if (isError) return <FullPageMessage text="Could not reach the server. Try again in a moment." />
  if (!me) return <Navigate to="/login" replace state={{ from: location.pathname }} />
  if (permission && !me.permissions.includes(permission)) {
    return <FullPageMessage text="You don't have access to this page." />
  }
  return <>{children}</>
}
