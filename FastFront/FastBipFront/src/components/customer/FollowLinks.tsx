import { useI18n } from '../../i18n/i18nContext'

/** Only http and https links are allowed; anything else is ignored. */
function safeHttpUrl(value: string | null | undefined): string | null {
  const text = (value ?? '').trim()
  if (!text) return null

  try {
    const url = new URL(text)
    return url.protocol === 'http:' || url.protocol === 'https:' ? url.href : null
  } catch {
    return null
  }
}

function siteLabel(href: string): string {
  try {
    return new URL(href).hostname.replace(/^www\./, '')
  } catch {
    return href
  }
}

interface FollowLinksProps {
  websiteUrl?: string | null
  instagramUrl?: string | null
}

/**
 * Follow buttons for the customer pages behind the QR code. Each tenant sets
 * its own links; an empty link hides its button. Plain links only: the app
 * Content-Security-Policy does not allow third-party images or scripts.
 */
export function FollowLinks({ websiteUrl, instagramUrl }: FollowLinksProps) {
  const { t } = useI18n()
  const website = safeHttpUrl(websiteUrl)
  const instagram = safeHttpUrl(instagramUrl)

  if (!website && !instagram) return null

  return (
    <div className="flex flex-col gap-2 border-t border-base-300 pt-4">
      <p className="text-xs font-medium uppercase tracking-wide text-base-content/60">
        {t('Follow us')}
      </p>
      <div className="flex flex-wrap gap-2">
        {instagram && (
          <a
            href={instagram}
            target="_blank"
            rel="noopener noreferrer"
            className="btn btn-outline btn-sm flex-1"
            aria-label={t('Follow us on Instagram')}
          >
            Instagram
          </a>
        )}
        {website && (
          <a
            href={website}
            target="_blank"
            rel="noopener noreferrer"
            className="btn btn-outline btn-sm flex-1"
            aria-label={t('Visit our website')}
          >
            {siteLabel(website)}
          </a>
        )}
      </div>
    </div>
  )
}
