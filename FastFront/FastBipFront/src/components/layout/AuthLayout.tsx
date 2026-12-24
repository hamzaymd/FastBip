import type { ReactNode } from 'react'
import { useI18n } from '../../i18n/I18nProvider'
import { LanguageSwitcher } from './LanguageSwitcher'

interface AuthLayoutProps {
  title: string
  subtitle: string
  children: ReactNode
  /** Secondary action under the form (e.g. "Create an account"). */
  footer?: ReactNode
  /** Wider card for the registration form. */
  wide?: boolean
}

/**
 * Split-screen entry point: brand panel on the left (desktop only), form on the
 * right. Both sign-in and registration share it so the product feels like one
 * workspace before and after login.
 */
export function AuthLayout({ title, subtitle, children, footer, wide }: AuthLayoutProps) {
  const { t } = useI18n()

  return (
    <div className="min-h-screen lg:grid lg:grid-cols-2">
      <aside className="hidden flex-col justify-between bg-primary p-10 text-primary-content lg:flex">
        <div className="flex items-center gap-2.5">
          <span className="grid h-9 w-9 place-items-center rounded-xl bg-primary-content/15 text-sm font-bold">
            FB
          </span>
          <span className="text-lg font-semibold tracking-tight">FastBip</span>
        </div>

        <div className="max-w-sm">
          <h2 className="text-2xl font-semibold leading-snug">
            {t('Take the order, hand over a QR, let the phone do the calling.')}
          </h2>
          <ul className="mt-6 flex flex-col gap-3 text-sm text-primary-content/80">
            <li>{t('Number pad, live order board and customer QR in one screen.')}</li>
            <li>{t('Customers follow their order without an account.')}</li>
            <li>{t('Stores and staff managed per business, from one login.')}</li>
          </ul>
        </div>

        <p className="text-xs text-primary-content/60">{t('Restaurant order workspace')}</p>
      </aside>

      <div className="flex min-h-screen items-center justify-center bg-base-200 px-4 py-10 sm:px-8">
        <div className={`w-full ${wide ? 'max-w-lg' : 'max-w-md'}`}>
          <div className="mb-6 flex items-center justify-between gap-2.5 lg:hidden">
            <div className="flex items-center gap-2.5">
              <span className="grid h-9 w-9 place-items-center rounded-xl bg-primary text-sm font-bold text-primary-content">
                FB
              </span>
              <span className="text-lg font-semibold tracking-tight">FastBip</span>
            </div>
          </div>

          <div className="mb-3 flex justify-end">
            <LanguageSwitcher />
          </div>

          <div className="rounded-2xl border border-base-300 bg-base-100 p-6 shadow-sm sm:p-8">
            <h1 className="text-xl font-semibold tracking-tight sm:text-2xl">{title}</h1>
            <p className="mt-1 text-sm text-base-content/70">{subtitle}</p>

            <div className="mt-6">{children}</div>

            {footer && (
              <div className="mt-6 border-t border-base-300 pt-4 text-sm text-base-content/70">
                {footer}
              </div>
            )}
          </div>
        </div>
      </div>
    </div>
  )
}
