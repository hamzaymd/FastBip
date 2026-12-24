import { Link } from '@tanstack/react-router'
import { useI18n } from '../i18n/I18nProvider'

export function NotFoundPage() {
  const { t } = useI18n()

  return (
    <div className="grid min-h-[60vh] place-items-center p-4">
      <div className="text-center">
        <p className="text-sm font-semibold uppercase tracking-wide text-base-content/60">404</p>
        <h1 className="mt-2 text-2xl font-semibold">{t('Page not found')}</h1>
        <p className="mt-2 text-sm text-base-content/70">
          {t('The page you are looking for does not exist.')}
        </p>
        <Link to="/" className="btn btn-primary btn-sm mt-4">
          {t('Back to dashboard')}
        </Link>
      </div>
    </div>
  )
}
