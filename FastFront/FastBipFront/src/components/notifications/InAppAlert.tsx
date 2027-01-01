import { useCallback, useEffect, useRef, useState } from 'react'
import { apiRequest } from '../../services/apiClient'
import { useI18n } from '../../i18n/i18nContext'
import { startAlarm, stopAlarm, unlockAlarm } from '../../services/alarmSound'
import { getBranding } from '../../services/branding'
import { useRole } from '../../hooks/useRole'
import {
  IN_APP_ALERT_EVENT,
  type InAppAlertInput,
} from '../../services/inAppAlerts'

interface Alert {
  /** Unique per alert so the banner remounts and its animations restart. */
  id: number
  title: string
  body: string
  url: string
  /** Set for customer order alerts: dismissing stops the server's repeats. */
  token: string | null
  /** Workspace logo for the ringing banner; null uses the FastBip bell. */
  icon: string | null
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
      className="h-6 w-6"
      aria-hidden="true"
    >
      <path d="M18 8a6 6 0 1 0-12 0c0 6-2 7-2 7h16s-2-1-2-7" />
      <path d="M13.7 20a2 2 0 0 1-3.4 0" />
    </svg>
  )
}

/**
 * A push that arrives while the page is open is usually hidden behind the tab
 * or the home-screen app. The service worker forwards every push to its open
 * windows, and pages raise the same banner for events they only discover when
 * they are opened. The banner drops in, wobbles, glows, flashes the tab title,
 * vibrates and rings a looping alarm until it is dismissed.
 *
 * The alarm needs one earlier tap in the page (browsers refuse audio before a
 * gesture), so the first interaction unlocks it.
 */
export function InAppAlert() {
  const { t } = useI18n()
  // Staff (employees) send the order updates; they do not get alerts.
  const { isEmployee } = useRole()
  const [alert, setAlert] = useState<Alert | null>(null)
  const lastShown = useRef({ key: '', at: 0 })
  const nextId = useRef(0)

  const show = useCallback((message: Partial<InAppAlertInput>) => {
    if (isEmployee) return

    const title = message.title || 'FastBip'
    const url = message.url || '/'
    // A staff reminder is a new alert on every tap: it carries a fresh tag, so
    // do not fold it into the previous banner with the same title.
    const tag = message.tag ?? ''
    const key = tag.startsWith('order-manual-reminder-') ? tag : `${title}|${url}`
    const now = Date.now()

    if (lastShown.current.key === key && now - lastShown.current.at < DUPLICATE_WINDOW) {
      return
    }

    lastShown.current = { key, at: now }
    nextId.current += 1
    setAlert({
      id: nextId.current,
      title,
      body: message.body || t('You have a new order update.'),
      url,
      token: message.token ?? orderTokenFor(url),
      icon: message.icon ?? getBranding()?.logoUrl ?? null,
    })
  }, [t, isEmployee])

  // Audio may only start after a gesture. Keep listening on every tap: iOS
  // suspends the audio context when the app goes to the background or the
  // screen locks, so the next tap must unlock it again.
  useEffect(() => {
    const unlock = () => unlockAlarm()
    const events = ['pointerdown', 'touchend', 'click', 'keydown'] as const

    for (const name of events) {
      window.addEventListener(name, unlock, { passive: true })
    }

    return () => {
      for (const name of events) {
        window.removeEventListener(name, unlock)
      }
    }
  }, [])

  useEffect(() => {
    const onPageAlert = (event: Event) => {
      const detail = (event as CustomEvent<Partial<InAppAlertInput>>).detail
      if (detail) show(detail)
    }

    window.addEventListener(IN_APP_ALERT_EVENT, onPageAlert)

    const onMessage = (event: MessageEvent) => {
      const data = event.data as { type?: string; payload?: Partial<InAppAlertInput> } | null
      if (data?.type !== 'fastbip:push') return

      show(data.payload ?? {})
    }

    if ('serviceWorker' in navigator) {
      navigator.serviceWorker.addEventListener('message', onMessage)
    }

    return () => {
      window.removeEventListener(IN_APP_ALERT_EVENT, onPageAlert)
      if ('serviceWorker' in navigator) {
        navigator.serviceWorker.removeEventListener('message', onMessage)
      }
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
  // arrives (which restarts it). When iPhone returns to the foreground, unlock
  // the audio again and restart the phrase.
  useEffect(() => {
    if (!alert) return

    const stop = startAlarm()

    const onVisible = () => {
      if (document.visibilityState !== 'visible') return
      unlockAlarm()
      startAlarm()
    }

    document.addEventListener('visibilitychange', onVisible)

    return () => {
      document.removeEventListener('visibilitychange', onVisible)
      stop()
    }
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

  if (!alert || isEmployee) return null

  const target = alert.url
  const isHere = window.location.pathname === target

  function open() {
    dismiss()
    if (!isHere) window.location.assign(target)
  }

  return (
    <>
      {/* Pulsing red frame around the viewport: impossible to miss. */}
      <div
        key={`veil-${alert.id}`}
        className="fastbip-alert-screen pointer-events-none fixed inset-0 z-[99]"
        aria-hidden="true"
      />

      <div className="pointer-events-none fixed inset-x-0 top-0 z-[100] flex justify-center px-3 pt-[max(0.75rem,env(safe-area-inset-top))]">
        {/* key on the wrapper remounts the card for each alert, so the entrance
            and looping animations always start again on a repeat alert. */}
        <div
          key={alert.id}
          role="alert"
          aria-live="assertive"
          className="fastbip-alert-enter pointer-events-auto w-full max-w-md"
        >
          <div className="fastbip-alert-wobble overflow-hidden rounded-2xl border border-error/40 bg-base-100 shadow-[0_24px_60px_-16px_rgba(0,0,0,0.55)]">
            <div className="p-4 sm:p-5">
              <div className="flex items-start gap-3.5">
                <span className="relative h-12 w-12 shrink-0">
                  <span className="fastbip-alert-halo absolute inset-0 rounded-2xl border-2 border-error" />
                  {alert.icon ? (
                    <img
                      src={alert.icon}
                      alt=""
                      className="relative h-12 w-12 rounded-2xl border border-base-300 bg-base-100 object-cover shadow-lg"
                    />
                  ) : (
                    <span className="relative grid h-12 w-12 place-items-center rounded-2xl bg-error text-error-content shadow-lg">
                      <span className="fastbip-alert-bell relative inline-flex">
                        <BellIcon />
                      </span>
                    </span>
                  )}
                </span>

                <div className="min-w-0 flex-1">
                  <span className="inline-flex items-center gap-1.5 rounded-full bg-error/10 px-2.5 py-1 text-[10px] font-bold uppercase tracking-wider text-error">
                    <span className="h-1.5 w-1.5 animate-pulse rounded-full bg-error" />
                    {t('New notification')}
                  </span>
                  <p className="mt-2 text-base font-bold leading-snug">{alert.title}</p>
                  <p className="mt-1 text-sm leading-relaxed text-base-content/75">
                    {alert.body}
                  </p>
                </div>
              </div>

              <div className="mt-4 flex flex-col gap-2 sm:flex-row">
                <button
                  type="button"
                  className="btn btn-error min-h-12 flex-1 text-base font-semibold shadow-md sm:min-h-0 sm:text-sm"
                  onClick={open}
                >
                  {isHere ? t('Got it') : t('Open alert')}
                </button>
                <button
                  type="button"
                  className="btn btn-ghost min-h-12 sm:min-h-0 sm:px-5"
                  onClick={dismiss}
                >
                  {t('Dismiss')}
                </button>
              </div>

              <div className="mt-3 flex items-center gap-2 text-[11px] font-medium uppercase tracking-wide text-error/80">
                <span className="fastbip-alert-progress h-1 w-10 rounded-full bg-error/40" />
                {t('Sound repeats until you confirm')}
              </div>
            </div>
          </div>
        </div>
      </div>
    </>
  )
}
