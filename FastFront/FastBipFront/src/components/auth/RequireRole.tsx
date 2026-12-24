import { Link, Outlet } from '@tanstack/react-router'
import { useAuth } from '../../hooks/useAuth'
import { useI18n } from '../../i18n/I18nProvider'

interface RequireRoleProps {
  /** The visitor needs at least one of these roles. */
  roles: string | string[]
  /** Optional description of who the page is for. */
  title?: string
}

/** Renders its child routes only when the token carries one of the required roles. */
export function RequireRole({ roles, title }: RequireRoleProps) {
  const { user } = useAuth()
  const { t } = useI18n()
  const allowed = typeof roles === 'string' ? [roles] : roles

  if (!user || !allowed.some((role) => user.roles.includes(role))) {
    return (
      <div className="alert alert-warning">
        <div className="flex flex-col gap-2">
          <span>
            {title
              ? t(title)
              : t('This page is restricted to {roles} accounts.', {
                  roles: allowed.join(' / '),
                })}
          </span>
          <Link to="/" className="btn btn-sm">
            {t('Back to dashboard')}
          </Link>
        </div>
      </div>
    )
  }

  return <Outlet />
}
