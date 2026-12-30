import { Link, useRouterState } from '@tanstack/react-router'
import { useState } from 'react'
import { useAuth } from '../../hooks/useAuth'
import { useI18n } from '../../i18n/i18nContext'
import { useRole } from '../../hooks/useRole'
import { useBranding } from '../../hooks/useBranding'
import { pushService } from '../../services/pushService'
import { IosInstallSheet } from '../notifications/IosInstallSheet'
import { Icon } from './icons'
import { isActivePath, type NavSection } from './navigation'

interface SidebarProps {
  sections: NavSection[]
  /** Called after a navigation so the mobile drawer can close itself. */
  onNavigate?: () => void
}

/**
 * The persistent workspace navigation. Rendered twice: fixed on desktop and
 * inside the slide-over drawer on small screens.
 */
export function Sidebar({ sections, onNavigate }: SidebarProps) {
  const { user, logout } = useAuth()
  const { label } = useRole()
  const branding = useBranding()
  const { t } = useI18n()
  const pathname = useRouterState({ select: (state) => state.location.pathname })
  const [loggingOut, setLoggingOut] = useState(false)
  // iPhone/iPad in a browser tab: a direct "Add to Home Screen" entry in the menu.
  const [canInstall] = useState(() => pushService.shouldOfferInstall())
  const [installOpen, setInstallOpen] = useState(false)

  // The session is read from the JWT, which carries a username but no name parts.
  const name = user?.username || t('Signed in')
  const initials = (name.match(/\b\w/g) ?? ['F']).slice(0, 2).join('').toUpperCase()

  async function handleLogout() {
    setLoggingOut(true)
    try {
      await logout()
    } finally {
      setLoggingOut(false)
    }
  }

  return (
    <div className="flex h-full flex-col bg-base-100 pb-[var(--fastbip-statusbar-height,0px)]">
      <div className="flex items-center gap-2.5 px-4 py-5">
        {branding?.logoUrl ? (
          <img
            src={branding.logoUrl}
            alt=""
            className="h-9 w-9 shrink-0 rounded-xl border border-base-300 bg-base-100 object-cover"
          />
        ) : (
          <span className="grid h-9 w-9 shrink-0 place-items-center rounded-xl bg-primary text-sm font-bold text-primary-content">
            FB
          </span>
        )}
        <div className="min-w-0">
          <p className="truncate text-sm font-semibold leading-tight">
            {branding?.tenantName || 'FastBip'}
          </p>
          <p className="text-[11px] uppercase tracking-wider text-base-content/50">
            {t('Order workspace')}
          </p>
        </div>
      </div>

      <div className="mx-4 mb-3 rounded-xl border border-base-300 bg-base-200/70 px-3 py-2">
        <p className="text-[11px] font-medium uppercase tracking-wider text-base-content/50">
          {t('Signed in as')}
        </p>
        <p className="truncate text-sm font-medium">{name}</p>
        <span className="mt-1 inline-flex rounded-full bg-primary/10 px-2 py-0.5 text-[11px] font-semibold text-primary">
          {t(label)}
        </span>
      </div>

      <nav aria-label={t('Main')} className="flex-1 overflow-y-auto px-2 pb-4">
        {sections.map((section) => (
          <div key={section.title} className="mb-4">
            <p className="px-3 pb-1 text-[11px] font-semibold uppercase tracking-wider text-base-content/40">
              {t(section.title)}
            </p>
            <ul className="flex flex-col gap-0.5">
              {section.items.map((item) => {
                const active = isActivePath(item.to, pathname)

                return (
                  <li key={item.to}>
                    <Link
                      to={item.to}
                      onClick={onNavigate}
                      aria-current={active ? 'page' : undefined}
                      className={`flex items-center gap-3 rounded-lg px-3 py-2 text-sm font-medium transition-colors ${
                        active
                          ? 'bg-primary/10 text-primary'
                          : 'text-base-content/70 hover:bg-base-200 hover:text-base-content'
                      }`}
                    >
                      <Icon name={item.icon} />
                      <span className="truncate">{t(item.label)}</span>
                    </Link>
                  </li>
                )
              })}
            </ul>
          </div>
        ))}
      </nav>

      <div className="border-t border-base-300 p-2">
        <div className="flex items-center gap-2 rounded-lg px-2 py-2">
          <span className="grid h-8 w-8 shrink-0 place-items-center rounded-full bg-base-300 text-xs font-semibold">
            {initials}
          </span>
          <div className="min-w-0 flex-1">
            <p className="truncate text-sm font-medium">{name}</p>
            <p className="truncate text-xs text-base-content/60">
              {user?.email || t('No email on this session')}
            </p>
          </div>
        </div>
        {canInstall && (
          <button
            type="button"
            className="mt-1 flex min-h-11 w-full items-center gap-3 rounded-lg px-3 py-2 text-sm font-medium text-primary transition-colors hover:bg-primary/10"
            onClick={() => setInstallOpen(true)}
          >
            <svg
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              strokeWidth="1.7"
              strokeLinecap="round"
              strokeLinejoin="round"
              className="h-4 w-4"
              aria-hidden="true"
            >
              <path d="M12 3v11" />
              <path d="M8.5 6.5 12 3l3.5 3.5" />
              <path d="M6.5 11H5a1 1 0 0 0-1 1v8a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-8a1 1 0 0 0-1-1h-1.5" />
            </svg>
            {t('Add to Home Screen')}
          </button>
        )}
        <button
          type="button"
          className="mt-1 flex w-full items-center gap-3 rounded-lg px-3 py-2 text-sm font-medium text-base-content/70 transition-colors hover:bg-base-200 hover:text-base-content disabled:opacity-60"
          onClick={handleLogout}
          disabled={loggingOut}
        >
          {loggingOut ? (
            <span className="loading loading-spinner loading-xs" />
          ) : (
            <Icon name="logout" />
          )}
          {t('Sign out')}
        </button>
      </div>

      <IosInstallSheet open={installOpen} onClose={() => setInstallOpen(false)} />
    </div>
  )
}
