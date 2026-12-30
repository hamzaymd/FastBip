import { useEffect } from 'react'
import { Navigate, Outlet } from '@tanstack/react-router'
import { useAuth } from '../../hooks/useAuth'
import { applyBranding } from '../../services/branding'
import { tenantService } from '../../services/tenantService'

/** Blocks the protected route tree and sends anonymous visitors to /login. */
export function RequireAuth() {
  const { isAuthenticated, user } = useAuth()

  // Signed-in staff see the workspace logo on the Home Screen icon, in the
  // sidebar and on alerts. Members without a tenant keep the FastBip branding.
  useEffect(() => {
    if (!isAuthenticated) {
      applyBranding(null)
      return
    }

    let active = true

    tenantService
      .branding()
      .then((branding) => {
        if (active) {
          applyBranding({
            tenantId: branding.tenantId,
            tenantName: branding.tenantName,
            logoUrl: branding.logoUrl,
          })
        }
      })
      .catch(() => undefined)

    return () => {
      active = false
    }
  }, [isAuthenticated, user?.id])

  if (!isAuthenticated) return <Navigate to="/login" replace />

  return <Outlet />
}
