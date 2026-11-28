import { Loading } from '@carbon/react'
import { Navigate, Outlet, useLocation } from 'react-router-dom'
import { useAuth } from './context'

export function RequireAuth() {
  const { user, initializing } = useAuth()
  const location = useLocation()
  if (initializing) return <Loading withOverlay description="Loading session" />
  if (!user) return <Navigate to="/login" replace state={{ from: location }} />
  // FR-SEC-11/23: a new or reset password must be changed before anything else
  if (user.mustChangePassword && location.pathname !== '/change-password') return <Navigate to="/change-password" replace />
  return <Outlet />
}

export function RequireManager() {
  const { isManager } = useAuth()
  return isManager ? <Outlet /> : <Navigate to="/" replace />
}

export function RequireAdmin() {
  const { isAdmin } = useAuth()
  return isAdmin ? <Outlet /> : <Navigate to="/" replace />
}
