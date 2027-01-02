import { useState } from 'react'
import type { ReactNode } from 'react'
import { useI18n } from '../../i18n/i18nContext'
import { pushService } from '../../services/pushService'

interface Props {
  open: boolean
  onClose: () => void
  /** Called when the customer confirms the icon is on the Home Screen. */
  onInstalled?: () => void
}

function ShareIcon() {
  return (
    <svg
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.8"
      strokeLinecap="round"
      strokeLinejoin="round"
      className="h-5 w-5"
      aria-hidden="true"
    >
      <path d="M12 3v11" />
      <path d="M8.5 6.5 12 3l3.5 3.5" />
      <path d="M6.5 11H5a1 1 0 0 0-1 1v8a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-8a1 1 0 0 0-1-1h-1.5" />
    </svg>
  )
}

function Step({
  number,
  title,
  children,
}: {
  number: number
  title: string
  children: ReactNode
}) {
  return (
    <li className="flex gap-3">
      <span className="mt-0.5 flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-primary text-xs font-semibold text-primary-content">
        {number}
      </span>
      <div className="min-w-0 flex-1">
        <p className="text-sm font-medium">{title}</p>
        <div className="mt-1 text-xs text-base-content/70">{children}</div>
      </div>
    </li>
  )
}

/**
 * iOS only allows Web Push from an app that was added to the Home Screen, and
 * Apple gives no API to install it for the user. This sheet shows the exact
 * taps for the browser the customer is using: in Safari it walks through the
 * Share menu, and in Chrome / social apps it first gets the link into Safari.
 */
export function IosInstallSheet({ open, onClose, onInstalled }: Props) {
  const { t } = useI18n()

  // Browser and mode do not change while the sheet is used: read them once.
  const [environment] = useState(() => ({
    browser: pushService.iosBrowser(),
    needsInstall: pushService.needsHomeScreenInstall(),
  }))
  const [copied, setCopied] = useState(false)

  if (!open) return null

  // Chrome, Firefox, Edge, or a link opened inside another app: only Safari
  // can create a Home Screen app that receives notifications.
  const wrongBrowser = environment.needsInstall && environment.browser.key !== 'safari'

  async function copyLink() {
    try {
      await navigator.clipboard.writeText(window.location.href)
      setCopied(true)
      window.setTimeout(() => setCopied(false), 2000)
    } catch {
      // Clipboard access can be denied; the link stays in the address bar.
    }
  }

  return (
    <div
      className="fixed inset-0 z-[120] flex items-end justify-center bg-black/60 sm:items-center sm:p-4"
      role="dialog"
      aria-modal="true"
      aria-labelledby="ios-install-title"
      onClick={onClose}
    >
      <div
        className="max-h-[90vh] w-full max-w-md overflow-y-auto rounded-t-box bg-base-100 p-5 shadow-2xl sm:rounded-box"
        onClick={(event) => event.stopPropagation()}
      >
        <div className="flex items-start justify-between gap-3">
          <div className="min-w-0">
            <h2 id="ios-install-title" className="text-lg font-semibold">
              {t('Add FastBip to your Home Screen')}
            </h2>
            <p className="mt-1 text-sm text-base-content/70">
              {t(
                'iPhone and iPad can only send push notifications from the installed app. This takes two taps, and you only do it once.',
              )}
            </p>
          </div>
          <button
            type="button"
            className="btn btn-ghost btn-sm btn-circle shrink-0"
            onClick={onClose}
            aria-label={t('Close')}
          >
            ✕
          </button>
        </div>

        {wrongBrowser && (
          <div className="mt-4 rounded-field border border-warning/40 bg-warning/10 p-3 text-xs text-base-content/80">
            <p className="font-medium">
              {t(
                'You are using {browser} on iPhone. Add FastBip from Safari so it can receive notifications.',
                { browser: environment.browser.label },
              )}
            </p>
            <p className="mt-1">
              {t('Open the link in Safari (paste it into the address bar), then follow the steps below.')}
            </p>
            <button type="button" className="btn btn-primary btn-sm mt-2" onClick={copyLink}>
              {copied ? t('Link copied') : t('Copy link')}
            </button>
          </div>
        )}

        <ol className="mt-5 space-y-4">
          <Step number={1} title={t('Tap the Share button')}>
            <span className="inline-flex items-center gap-1.5 rounded-field border border-base-300 bg-base-200/60 px-2 py-1 font-medium text-base-content/80">
              <ShareIcon /> {t('Share')}
            </span>
            <p className="mt-1.5">
              {t(
                'It is the square with an arrow pointing up, at the bottom of the screen on iPhone. If you do not see it, tap ••• next to the address bar.',
              )}
            </p>
          </Step>

          <Step number={2} title={t('Choose “Add to Home Screen”')}>
            <p>{t('Scroll down the share menu until you see it, then tap “Add”.')}</p>
            <p className="mt-1.5">
              {t('If you do not see it, tap Edit Actions at the bottom of the list.')}
            </p>
            <p className="mt-1.5">
              {t(
                'If you see “Open as Web App”, leave it on. When it is off, the icon opens a bookmark and cannot send notifications.',
              )}
            </p>
            <div className="mt-2 flex items-center gap-2 rounded-field border border-base-300 bg-base-200/60 px-3 py-2 text-xs text-base-content/80">
              <span className="flex h-6 w-6 items-center justify-center rounded-md border border-base-300 bg-base-100 text-base-content/60">
                +
              </span>
              {t('Add to Home Screen')}
            </div>
          </Step>

          <Step number={3} title={t('Open FastBip from the new icon')}>
            <p>
              {t(
                'Leave Safari, tap the FastBip icon on your Home Screen, and press {button} there. That is when iPhone lets the app ask for permission.',
                { button: t('Enable notifications') },
              )}
            </p>
          </Step>
        </ol>

        <div className="mt-5 rounded-field border border-warning/40 bg-warning/10 p-3 text-xs text-base-content/80">
          <p className="font-medium">{t('Already added the app?')}</p>
          <p className="mt-1">
            {t(
              'Open it from the Home Screen icon rather than this Safari tab — notifications stay unavailable in the browser tab.',
            )}
          </p>
        </div>

        <div className="mt-4 flex flex-wrap justify-end gap-2">
          {onInstalled && (
            <button type="button" className="btn btn-primary btn-sm" onClick={onInstalled}>
              {t('I added it to my Home Screen')}
            </button>
          )}
          <button type="button" className="btn btn-ghost btn-sm" onClick={onClose}>
            {t('Got it')}
          </button>
        </div>
      </div>
    </div>
  )
}
