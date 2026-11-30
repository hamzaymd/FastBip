import { Navigate, Outlet } from '@tanstack/react-router'
import { useAuth } from '../../hooks/useAuth'

/** Blocks the protected route tree and sends anonymous visitors to /login. */
export function RequireAuth() {
  const { isAuthenticated } = useAuth()

  if (!isAuthenticated) return <Navigate to="/login" replace />

  return <Outlet />
}
