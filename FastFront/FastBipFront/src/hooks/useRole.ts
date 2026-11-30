import { useAuth } from './useAuth'

/**
 * Role helpers derived from the JWT.
 *
 * "Employee" means staff only: a boss keeps the Client role, and platform
 * administrators are excluded even when they also hold Employee.
 */
export function useRole() {
  const { user } = useAuth()
  const roles = user?.roles ?? []

  const isAdmin = Boolean(user?.isAdmin)
  const isClient = roles.includes('Client')
  const isEmployee = roles.includes('Employee') && !isClient && !isAdmin

  return {
    isAdmin,
    isClient,
    isEmployee,
    canManageBusiness: isAdmin || isClient,
    label: isAdmin ? 'Admin' : isClient ? 'Owner' : isEmployee ? 'Employee' : 'Guest',
  }
}
