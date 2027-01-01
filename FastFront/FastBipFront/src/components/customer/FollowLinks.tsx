import { useI18n } from '../../i18n/i18nContext'

export const INSTAGRAM_URL = 'https://www.instagram.com/pampam.ma/'
export const WEBSITE_URL = 'https://pampam.ma'

/**
 * Follow buttons for the customer pages behind the QR code. Plain links only:
 * the app Content-Security-Policy does not allow third-party images or scripts.
 */
export function FollowLinks() {
  const { t } = useI18n()

  return (
    <div className="flex flex-col gap-2 border-t border-base-300 pt-4">
      <p className="text-xs font-medium uppercase tracking-wide text-base-content/60">
        {t('Follow us')}
      </p>
      <div className="flex flex-wrap gap-2">
        <a
          href={INSTAGRAM_URL}
          target="_blank"
          rel="noopener noreferrer"
          className="btn btn-outline btn-sm flex-1"
          aria-label={t('Follow us on Instagram')}
        >
          Instagram
        </a>
        <a
          href={WEBSITE_URL}
          target="_blank"
          rel="noopener noreferrer"
          className="btn btn-outline btn-sm flex-1"
          aria-label={t('Visit pampam.ma')}
        >
          pampam.ma
        </a>
      </div>
    </div>
  )
}
