import { useCallback, useEffect, useRef, useState } from 'react'
import { apiRequest } from '../../services/apiClient'
import { useI18n } from '../../i18n/I18nProvider'
import { startAlarm, stopAlarm, unlockAlarm } from '../../services/alarmSound'
import {
  IN_APP_ALERT_EVENT,
  type InAppAlertInput,
} from '../../services/inAppAlerts'

interface Alert {
  title: string
  body: string
  url: string
  /** Set for customer order alerts: dismissing stops the server's repeats. */
  token: string | null
}

const ORDER_PATH = /^\/order\/([^/?#]+)/

// A push and the page can report the same status change: the push forwards the
// event to every open window while the page may also notice it on its own. The
// same alert is shown only once per window; the server's 20 s repeats still
// re-alert.
const DUPLICATE_WINDOW = 5000

function orderTokenFor(url: string): string | null {
  const match = ORDER_PATH.exec(url)
  return match ? decodeURIComponent(match[1]) : null
}

function BellIcon() {
  return (
    <svg
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="2"
      strokeLinecap="round"
      strokeLinejoin="round"
      className="h-5 w-5"
      aria-hidden="true"
    >
      <path d="M18 8a6 6 0 1 0-12 0c0 6-2 7-2 7h16s-2-1-2-7" />
      <path d="M13.7 20a2 2 0 0 1-3.4 0" />
    </svg>
  )
}

/**
 * A push that arrives while the page is in the foreground is usually hidden
 * behind the tab or the home-screen app. The service worker forwards every push
 * to its open windows, and pages raise the same banner for events they only
 * discover when they are opened. The banner slides in, shakes, glows, flashes
 * the tab title, vibrates and rings a looping alarm until it is dismissed.
 *
 * The alarm needs one earlier tap in the page (browsers refuse audio before a
 * gesture), so the first interaction unlocks it.
 */
export function InAppAlert() {
  const { t } = useI18n()
  const [alert, setAlert] = useState<Alert | null>(null)
  const lastShown = useRef({ key: '', at: 0 })

  const show = useCallback((message: Partial<InAppAlertInput>) => {
    if (document.visibilityState !== 'visible') return

    const title = message.title || 'FastBip'
    const url = message.url || '/'
    const key = `${title}|${url}`
    const now = Date.now()

    if (lastShown.current.key === key && now - lastShown.current.at < DUPLICATE_WINDOW) {
      return
    }

    lastShown.current = { key, at: now }
    setAlert({
      title,
      body: message.body || t('You have a new order update.'),
      url,
      token: message.token ?? orderTokenFor(url),
    })
  }, [t])

  // Audio may only start after a gesture: the first tap anywhere arms the alarm.
  useEffect(() => {
    const unlock = () => unlockAlarm()

    window.addEventListener('pointerdown', unlock, { once: true, passive: true })
    window.addEventListener('keydown', unlock, { once: true })

    return () => {
      window.removeEventListener('pointerdown', unlock)
      window.removeEventListener('keydown', unlock)
    }
  }, [])

  useEffect(() => {
    if (!('serviceWorker' in navigator)) return

    const onMessage = (event: MessageEvent) => {
      const data = event.data as { type?: string; payload?: Partial<InAppAlertInput> } | null
      if (data?.type !== 'fastbip:push') return

      show(data.payload ?? {})
    }

    const onPageAlert = (event: Event) => {
      const detail = (event as CustomEvent<Partial<InAppAlertInput>>).detail
      if (detail) show(detail)
    }

    navigator.serviceWorker.addEventListener('message', onMessage)
    window.addEventListener(IN_APP_ALERT_EVENT, onPageAlert)

    return () => {
      navigator.serviceWorker.removeEventListener('message', onMessage)
      window.removeEventListener(IN_APP_ALERT_EVENT, onPageAlert)
    }
  }, [show])

  // Repeated vibration until the alert is dismissed. Android honours this;
  // iOS ignores navigator.vibrate and relies on the system notification.
  useEffect(() => {
    if (!alert || !('vibrate' in navigator)) return

    const pattern = [0, 400, 200, 400, 200, 400]
    const buzz = () => navigator.vibrate(pattern)

    buzz()
    const timer = window.setInterval(buzz, 2200)

    return () => {
      window.clearInterval(timer)
      navigator.vibrate(0)
    }
  }, [alert])

  // The siren keeps ringing until the banner is confirmed or a newer alert
  // arrives (which restarts it).
  useEffect(() => {
    if (!alert) return

    const stop = startAlarm()
    return stop
  }, [alert])

  // Flash the tab title: the banner is invisible while another tab is focused.
  useEffect(() => {
    if (!alert) return

    const base = document.title
    let flagged = false

    const timer = window.setInterval(() => {
      flagged = !flagged
      document.title = flagged ? `🔔 ${t('New notification')}` : base
    }, 1200)

    return () => {
      window.clearInterval(timer)
      document.title = base
    }
  }, [alert, t])

  const dismiss = useCallback(() => {
    stopAlarm()
    setAlert(null)

    if (!alert?.token) return

    void apiRequest(`/api/public/orders/${encodeURIComponent(alert.token)}/ack`, {
      method: 'POST',
      auth: false,
    }).catch(() => undefined)
  }, [alert])

  if (!alert) return null

  const target = alert.url
  const isHere = window.location.pathname === target

  function open() {
    dismiss()
    if (!isHere) window.location.assign(target)
  }

  return (
    <>
      {/* Pulsing red frame around the viewport: impossible to miss. */}
      <div className="fastbip-alert-screen pointer-events-none fixed inset-0 z-[99]" aria-hidden="true" />

      <div className="pointer-events-none fixed inset-x-0 top-0 z-[100] flex justify-center px-3 pt-[max(0.75rem,env(safe-area-inset-top))]">
        <div
          role="alert"
          aria-live="assertive"
          className="fastbip-alert pointer-events-auto w-full max-w-md overflow-hidden rounded-box border-2 border-error bg-base-100 text-base-content shadow-2xl"
        >
          <div className="fastbip-alert-stripes h-1.5 w-full" />

          <div className="p-4">
            <div className="flex items-start gap-3">
              <span className="relative mt-0.5 flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-error/15 text-error">
                <span className="fastbip-alert-ring absolute inset-0 rounded-full border-2 border-error" />
                <BellIcon />
              </span>

              <div className="min-w-0 flex-1">
                <p className="text-sm font-semibold">{alert.title}</p>
                <p className="mt-0.5 text-sm text-base-content/70">{alert.body}</p>
                <p className="mt-1 text-[11px] font-medium uppercase tracking-wide text-error">
                  {t('Sound repeats until you confirm')}
                </p>
              </div>
            </div>

            <div className="mt-3 flex gap-2">
              <button type="button" className="btn btn-error btn-sm flex-1" onClick={open}>
                {isHere ? t('Got it') : t('Open alert')}
              </button>
              <button type="button" className="btn btn-ghost btn-sm" onClick={dismiss}>
                {t('Dismiss')}
              </button>
            </div>
          </div>
        </div>
      </div>
    </>
  )
}
