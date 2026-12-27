import { useEffect, useMemo, useState } from 'react'
import { Outlet, useRouterState } from '@tanstack/react-router'
import { useRole } from '../../hooks/useRole'
import { useI18n } from '../../i18n/i18nContext'
import { NotificationStatusBar } from '../notifications/NotificationStatusBar'
import { Sidebar } from './Sidebar'
import { Topbar } from './Topbar'
import { navigationFor, pageTitle } from './navigation'

/**
 * SaaS workspace frame: fixed sidebar + sticky topbar on desktop, the same
 * sidebar in a slide-over drawer on phones and tablets. Pages only render their
 * own content, so the frame is the single place that owns navigation.
 */
export function AppShell() {
  const { isAdmin, isEmployee } = useRole()
  const { t } = useI18n()
  const pathname = useRouterState({ select: (state) => state.location.pathname })
  // Remember which path opened the drawer: navigating to another path closes
  // it automatically, without an effect writing state on every route change.
  const [menuOpenFor, setMenuOpenFor] = useState<string | null>(null)
  const menuOpen = menuOpenFor === pathname
  const closeMenu = () => setMenuOpenFor(null)

  const sections = useMemo(() => navigationFor({ isAdmin, isEmployee }), [isAdmin, isEmployee])
  const title = pageTitle(sections, pathname)

  // While the drawer is open, Escape closes it and the page behind stays put.
  useEffect(() => {
    if (!menuOpen) return

    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') closeMenu()
    }

    const previousOverflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    window.addEventListener('keydown', onKeyDown)

    return () => {
      document.body.style.overflow = previousOverflow
      window.removeEventListener('keydown', onKeyDown)
    }
  }, [menuOpen, pathname])

  return (
    <div className="min-h-screen bg-base-200">
      <aside className="fixed inset-y-0 start-0 z-30 hidden w-64 border-e border-base-300 lg:block">
        <Sidebar sections={sections} />
      </aside>

      <div className="flex min-h-screen flex-col lg:ps-64">
        <Topbar title={title} onOpenMenu={() => setMenuOpenFor(pathname)} />

        <main
          className={`${
            isEmployee ? '' : 'fastbip-statusbar-space '
          }flex-1 px-4 py-6 sm:px-6 lg:px-8 lg:py-8`}
        >
          <div className="mx-auto w-full max-w-6xl">
            <Outlet />
          </div>
        </main>
      </div>

      {/* Staff (employees) send the order updates, so they get no notifications. */}
      {!isEmployee && <NotificationStatusBar />}

      {menuOpen && (
        <div className="lg:hidden">
          <button
            type="button"
            aria-label={t('Close navigation')}
            className="fixed inset-0 z-40 bg-black/40"
            onClick={closeMenu}
          />
          <div
            role="dialog"
            aria-modal="true"
            aria-label={t('Navigation')}
            className="fastbip-panel fixed inset-y-0 start-0 z-50 w-72 max-w-[85vw] border-e border-base-300 shadow-2xl"
          >
            <Sidebar sections={sections} onNavigate={closeMenu} />
          </div>
        </div>
      )}
    </div>
  )
}
