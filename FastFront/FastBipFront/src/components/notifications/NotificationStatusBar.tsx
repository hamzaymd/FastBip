import { useCallback, useEffect, useRef, useState } from 'react'
import { getErrorMessage } from '../../services/apiClient'
import { pushService } from '../../services/pushService'
import type { PushState, PushStatus } from '../../services/pushService'
import { playChime, startAlarm } from '../../services/alarmSound'
import { IosInstallSheet } from './IosInstallSheet'
import { useI18n } from '../../i18n/i18nContext'

interface Props {
  /** Customer tracking page: the order token authorizes this one device. */
  orderToken?: string
}

/** Re-check the pipeline now and then, so the bar follows the real state. */
const POLL_MS = 15000

/** How long the "Test alarm" button rings the siren. */
const PREVIEW_ALARM_MS = 4000

/** One chime per browser session, not on every page load. */
const CHIME_SESSION_KEY = 'fastbip.notificationsArmedChime'

interface Step {
  label: string
  ok: boolean
  hint: string
}

/**
 * Permanent bar at the bottom of the screen. It shows, in order, the four things
 * that must be true before an order can make the phone ring (browser, permission,
 * this device, server) and the button for the next missing step. Once every step
 * is green it plays a short chime so the user hears that the alarm works, and
 * offers a "Test alarm" button that rings the real siren.
 *
 * A phone that keeps a FastBip page open gets the looping siren; a closed app can
 * only get the system notification, one per alert the server sends.
 */
export function NotificationStatusBar({ orderToken }: Props) {
  const { t } = useI18n()
  const [state, setState] = useState<PushState | null>(null)
  const [status, setStatus] = useState<PushStatus | null>(null)
  const [on, setOn] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [sheetOpen, setSheetOpen] = useState(false)
  const chimePlayed = useRef(false)
  const stopPreview = useRef<(() => void) | null>(null)
  const barRef = useRef<HTMLElement | null>(null)

  const refresh = useCallback(async () => {
    const next = await pushService.getState().catch(() => null)
    if (!next) return

    setState(next)
    setOn(orderToken ? pushService.hasOrderPush(orderToken) : next.subscribed)

    // The status endpoint needs the signed-in account; customers have none.
    if (orderToken) return

    const nextStatus = await pushService.status().catch(() => null)
    if (nextStatus) setStatus(nextStatus)
  }, [orderToken])

  const devices = status?.devices ?? null
  const failingDevices = orderToken ? 0 : (status?.failingDevices ?? 0)
  const failingHint = (status?.deviceList ?? [])
    .filter((device) => device.failing)
    .map(
      (device) =>
        `${device.label || t('Device')}: ${device.lastError ?? t('Not receiving alerts')}`,
    )
    .join('\n')

  useEffect(() => {
    // Load once on mount, after the first paint.
    const timer = window.setTimeout(() => void refresh(), 0)
    return () => window.clearTimeout(timer)
  }, [refresh])

  useEffect(() => {
    const timer = window.setInterval(() => void refresh(), POLL_MS)

    const onVisible = () => {
      if (document.visibilityState === 'visible') void refresh()
    }

    document.addEventListener('visibilitychange', onVisible)

    return () => {
      window.clearInterval(timer)
      document.removeEventListener('visibilitychange', onVisible)
    }
  }, [refresh])

  // Never leave the test siren ringing behind a closed page.
  useEffect(() => () => stopPreview.current?.(), [])

  // Publish the bar's real height: the four steps wrap on narrow screens, so the
  // height is not fixed and pages must not guess it.
  useEffect(() => {
    const element = barRef.current
    if (!element) return

    const root = document.documentElement
    const measure = () => {
      root.style.setProperty(
        '--fastbip-statusbar-height',
        `${Math.ceil(element.getBoundingClientRect().height)}px`,
      )
    }

    measure()
    const observer = new ResizeObserver(measure)
    observer.observe(element)

    return () => {
      observer.disconnect()
      root.style.removeProperty('--fastbip-statusbar-height')
    }
  }, [state])

  const iosTooOld = Boolean(state?.ios && state.iosVersion != null && state.iosVersion < 16.4)
  const needsInstall = Boolean(state?.ios && !state.standalone && !iosTooOld)
  const serverOk = Boolean(state?.serverEnabled) && (orderToken ? true : (devices ?? 0) > 0)
  const everythingReady = Boolean(
    state?.supported &&
      !needsInstall &&
      !iosTooOld &&
      state.permission === 'granted' &&
      on &&
      serverOk,
  )

  // Confirm with a sound the moment the last step turns green.
  useEffect(() => {
    if (!everythingReady || chimePlayed.current) return

    chimePlayed.current = true

    let pending = true

    try {
      pending = window.sessionStorage.getItem(CHIME_SESSION_KEY) !== '1'
      if (pending) window.sessionStorage.setItem(CHIME_SESSION_KEY, '1')
    } catch {
      // Private mode: chime once per page instead of once per session.
    }

    if (pending) playChime()
  }, [everythingReady])

  if (!state) return null

  const steps: Step[] = [
    {
      label: needsInstall ? t('Home Screen') : t('Browser'),
      ok: state.supported && !needsInstall && !iosTooOld,
      hint: needsInstall
        ? t(
            'iPhone and iPad only allow push from the Home Screen app: open FastBip from the icon on the Home Screen.',
          )
        : iosTooOld
          ? t('iOS {version} has no web push. iOS 16.4 or newer is required.', {
              version: state.iosVersion?.toFixed(1) ?? '',
            })
          : t('This browser can receive push notifications.'),
    },
    {
      label: t('Permission'),
      ok: state.permission === 'granted',
      hint:
        state.permission === 'denied'
          ? t(
              'Notifications are blocked for this site: allow them in the browser settings, then reload.',
            )
          : t('The browser must be allowed to show notifications.'),
    },
    {
      label: t('This device'),
      ok: on,
      hint: orderToken
        ? t('This device is subscribed to this order.')
        : t('This device has a push subscription for your account.'),
    },
    {
      label: t('Server'),
      ok: serverOk,
      hint: serverOk
        ? orderToken
          ? t('The server can send a notification to this device.')
          : devices === 1
            ? t('{count} device registered for your account.', { count: devices })
            : t('{count} devices registered for your account.', { count: devices ?? 0 })
        : t('The server has no push keys yet, or no device is registered.'),
    },
  ]

  async function enable() {
    setBusy(true)
    setError(null)

    try {
      if (orderToken) await pushService.enableForOrder(orderToken)
      else await pushService.enable()
      await refresh()
    } catch (actionError) {
      setError(getErrorMessage(actionError))
    } finally {
      setBusy(false)
    }
  }

  function testAlarm() {
    stopPreview.current?.()

    const stop = startAlarm()
    stopPreview.current = stop
    window.setTimeout(stop, PREVIEW_ALARM_MS)
  }

  let action: { label: string; onClick: () => void; disabled: boolean } | null = null

  if (!state.supported) {
    action = { label: t('No push support'), onClick: () => undefined, disabled: true }
  } else if (iosTooOld) {
    action = {
      label: t('iOS {version} too old', { version: state.iosVersion?.toFixed(1) ?? '' }),
      onClick: () => undefined,
      disabled: true,
    }
  } else if (needsInstall) {
    action = {
      label: t('Add to Home Screen'),
      onClick: () => setSheetOpen(true),
      disabled: false,
    }
  } else if (state.permission === 'denied') {
    action = { label: t('Blocked in settings'), onClick: () => undefined, disabled: true }
  } else if (!state.serverEnabled) {
    action = { label: t('Server not ready'), onClick: () => undefined, disabled: true }
  } else if (!on) {
    action = { label: t('Enable notifications'), onClick: () => void enable(), disabled: false }
  }

  return (
    <section
      ref={barRef}
      role="status"
      aria-live="polite"
      aria-label={t('Notification status')}
      className="fixed inset-x-0 bottom-0 z-40 border-t-2 border-primary/40 bg-neutral text-neutral-content shadow-[0_-8px_24px_rgba(0,0,0,0.18)]"
    >
      <div className="mx-auto flex max-w-6xl flex-wrap items-center gap-x-4 gap-y-1.5 px-3 py-2 pb-[max(0.5rem,env(safe-area-inset-bottom))] text-xs sm:px-6">
        <span className="flex items-center gap-1.5 font-semibold uppercase tracking-wide">
          <span
            className={`h-2 w-2 rounded-full ${
              everythingReady ? 'animate-pulse bg-success' : 'bg-warning'
            }`}
          />
          {t('Alerts')}
        </span>

        <ol className="flex flex-wrap items-center gap-x-3 gap-y-1">
          {steps.map((step, index) => (
            <li key={step.label} title={step.hint} className="flex items-center gap-1">
              <span
                className={`grid h-4 w-4 place-items-center rounded-full border text-[10px] font-bold ${
                  step.ok
                    ? 'border-success text-success'
                    : 'border-neutral-content/30 text-neutral-content/40'
                }`}
              >
                {step.ok ? '✓' : index + 1}
              </span>
              <span className={step.ok ? 'text-success' : 'text-neutral-content/60'}>
                {step.label}
              </span>
            </li>
          ))}
        </ol>

        {failingDevices > 0 && (
          <span
            className="flex items-center gap-1.5 font-medium text-warning"
            title={
              failingHint ||
              t('Open Profile → Push notifications to see which device and why.')
            }
          >
            <span className="h-2 w-2 rounded-full bg-warning" />
            {failingDevices === 1
              ? t('{count} device not receiving alerts', { count: failingDevices })
              : t('{count} devices not receiving alerts', { count: failingDevices })}
          </span>
        )}

        <div className="ml-auto flex items-center gap-2">
          {error && (
            <span className="max-w-52 truncate text-error" title={error}>
              {error}
            </span>
          )}

          {everythingReady ? (
            <>
              <span className="hidden font-medium text-success sm:inline">{t('Alarm ready')}</span>
              <button type="button" className="btn btn-warning btn-xs" onClick={testAlarm}>
                {t('Test alarm')}
              </button>
            </>
          ) : (
            action && (
              <button
                type="button"
                className="btn btn-primary btn-xs"
                onClick={action.onClick}
                disabled={busy || action.disabled}
              >
                {busy ? <span className="loading loading-spinner loading-xs" /> : action.label}
              </button>
            )
          )}
        </div>
      </div>

      <IosInstallSheet open={sheetOpen} onClose={() => setSheetOpen(false)} />
    </section>
  )
}
