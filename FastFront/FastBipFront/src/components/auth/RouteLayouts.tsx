import { Navigate, Outlet } from '@tanstack/react-router'
import { Alert } from '../ui/Alert'
import { RequireRole } from './RequireRole'
import { useI18n } from '../../i18n/i18nContext'
import { useRole } from '../../hooks/useRole'
import { getErrorMessage } from '../../services/apiClient'
import { DashboardPage } from '../../pages/DashboardPage'
import { ProfilePage } from '../../pages/ProfilePage'

export function RootLayout() {
  return <Outlet />
}

export function RouteError({ error }: { error: unknown }) {
  const { t } = useI18n()

  return (
    <div className="mx-auto max-w-xl p-8">
      <Alert
        messages={[
          error instanceof Error ? getErrorMessage(error) : t('An unexpected error occurred.'),
        ]}
      />
    </div>
  )
}

/** Staff (Employee) accounts only use the Orders page; home sends them there. */
export function DashboardRoute() {
  const { isEmployee } = useRole()
  return isEmployee ? <Navigate to="/orders" replace /> : <DashboardPage />
}

/** Staff (Employee) accounts have no Profile page; they go back to the order pad. */
export function ProfileRoute() {
  const { isEmployee } = useRole()
  return isEmployee ? <Navigate to="/orders" replace /> : <ProfilePage />
}

export function AdminOnlyLayout() {
  const { t } = useI18n()
  return <RequireRole roles="Admin" title={t('This page is restricted to administrators.')} />
}

export function BusinessOnlyLayout() {
  const { t } = useI18n()
  return (
    <RequireRole
      roles={['Client', 'Admin']}
      title={t('Stores and business settings are managed by the owner (or an administrator).')}
    />
  )
}
