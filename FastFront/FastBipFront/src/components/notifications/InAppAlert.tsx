import { useCallback, useEffect, useRef, useState } from 'react'
import { apiRequest } from '../../services/apiClient'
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

/**
 * A push that arrives while the page is in the foreground is usually hidden
 * behind the tab or the home-screen app. The service worker forwards every push
 * to its open windows, and pages raise the same banner for events they only
 * discover when they are opened. The banner animates in, vibrates until it is
 * dismissed and acknowledges customer order alerts.
 */
export function InAppAlert() {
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
      body: message.body || 'You have a new order update.',
      url,
      token: message.token ?? orderTokenFor(url),
    })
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

  const dismiss = useCallback(() => {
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
    <div className="pointer-events-none fixed inset-x-0 top-0 z-[100] flex justify-center px-3 pt-[max(0.75rem,env(safe-area-inset-top))]">
      <div
        role="alert"
        aria-live="assertive"
        className="fastbip-alert pointer-events-auto w-full max-w-md rounded-box border-2 border-primary bg-base-100 p-4 text-base-content shadow-2xl"
      >
        <div className="flex items-start gap-3">
          <span className="fastbip-alert-dot mt-1.5 inline-flex h-3 w-3 shrink-0 rounded-full bg-primary" />
          <div className="min-w-0 flex-1">
            <p className="text-sm font-semibold">{alert.title}</p>
            <p className="mt-0.5 text-sm text-base-content/70">{alert.body}</p>
          </div>
        </div>

        <div className="mt-3 flex gap-2">
          <button type="button" className="btn btn-primary btn-sm flex-1" onClick={open}>
            {isHere ? 'Got it' : 'Open'}
          </button>
          <button type="button" className="btn btn-ghost btn-sm" onClick={dismiss}>
            Dismiss
          </button>
        </div>
      </div>
    </div>
  )
}
