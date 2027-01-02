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

/** "@name" from an Instagram profile URL, or null when the URL has no name. */
function instagramHandle(href: string): string | null {
  try {
    const part = new URL(href).pathname.split('/').filter(Boolean)[0]
    if (!part) return null
    return `@${decodeURIComponent(part)}`
  } catch {
    return null
  }
}

function InstagramIcon({ className }: { className?: string }) {
  return (
    <svg
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.9"
      strokeLinecap="round"
      strokeLinejoin="round"
      className={className}
      aria-hidden="true"
    >
      <rect x="3" y="3" width="18" height="18" rx="5.5" />
      <circle cx="12" cy="12" r="4" />
      <circle cx="17.4" cy="6.6" r="1.1" fill="currentColor" stroke="none" />
    </svg>
  )
}

function GlobeIcon({ className }: { className?: string }) {
  return (
    <svg
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.8"
      strokeLinecap="round"
      strokeLinejoin="round"
      className={className}
      aria-hidden="true"
    >
      <circle cx="12" cy="12" r="9" />
      <path d="M3 12h18" />
      <path d="M12 3a14 14 0 0 1 0 18" />
      <path d="M12 3a14 14 0 0 0 0 18" />
    </svg>
  )
}

function ArrowIcon({ className }: { className?: string }) {
  return (
    <svg
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="2"
      strokeLinecap="round"
      strokeLinejoin="round"
      className={className}
      aria-hidden="true"
    >
      <path d="M7 17 17 7" />
      <path d="M8 7h9v9" />
    </svg>
  )
}

interface FollowLinksProps {
  websiteUrl?: string | null
  instagramUrl?: string | null
}

/**
 * Follow buttons for the customer pages behind the QR code. Each tenant sets
 * its own links; an empty link hides its button. Inline SVG icons only: the app
 * Content-Security-Policy does not allow third-party images or scripts.
 */
export function FollowLinks({ websiteUrl, instagramUrl }: FollowLinksProps) {
  const { t } = useI18n()
  const website = safeHttpUrl(websiteUrl)
  const instagram = safeHttpUrl(instagramUrl)

  if (!website && !instagram) return null

  const handle = instagram ? instagramHandle(instagram) : null

  return (
    <div className="flex flex-col gap-2.5 border-t border-base-300 pt-4">
      <p className="text-xs font-medium uppercase tracking-wide text-base-content/60">
        {t('Follow us')}
      </p>

      <div className="flex flex-col gap-2">
        {instagram && (
          <a
            href={instagram}
            target="_blank"
            rel="noopener noreferrer"
            className="group flex h-12 w-full items-center gap-3 rounded-field px-3.5 text-white shadow-sm ring-1 ring-black/10 transition hover:shadow-md hover:brightness-110 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
            style={{
              backgroundImage:
                'linear-gradient(100deg, #f9ce34 0%, #ee2a7b 48%, #6228d7 100%)',
            }}
            aria-label={t('Follow us on Instagram')}
          >
            <span className="grid h-8 w-8 shrink-0 place-items-center rounded-full bg-white/20">
              <InstagramIcon className="h-5 w-5" />
            </span>
            <span className="min-w-0 flex-1 text-left leading-tight">
              <span className="block text-sm font-semibold">Instagram</span>
              <span className="block truncate text-[11px] font-medium text-white/85">
                {handle ?? t('Follow us on Instagram')}
              </span>
            </span>
            <ArrowIcon className="h-4 w-4 shrink-0 opacity-80 transition group-hover:opacity-100" />
          </a>
        )}

        {website && (
          <a
            href={website}
            target="_blank"
            rel="noopener noreferrer"
            className="group flex h-12 w-full items-center gap-3 rounded-field border border-base-300 bg-base-100 px-3.5 text-base-content shadow-sm transition hover:border-primary/50 hover:bg-primary/5 hover:shadow-md focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
            aria-label={t('Visit our website')}
          >
            <span className="grid h-8 w-8 shrink-0 place-items-center rounded-full bg-primary/10 text-primary">
              <GlobeIcon className="h-5 w-5" />
            </span>
            <span className="min-w-0 flex-1 text-left leading-tight">
              <span className="block text-sm font-semibold">{t('Visit our website')}</span>
              <span className="block truncate text-[11px] font-medium text-base-content/60">
                {siteLabel(website)}
              </span>
            </span>
            <ArrowIcon className="h-4 w-4 shrink-0 text-base-content/50 transition group-hover:text-primary" />
          </a>
        )}
      </div>
    </div>
  )
}
