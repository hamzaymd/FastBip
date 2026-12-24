import { useCallback, useEffect, useState } from 'react'
import { getErrorMessage } from '../../services/apiClient'
import { useI18n } from '../../i18n/I18nProvider'
import { pushService } from '../../services/pushService'
import type { PushState, PushStatus } from '../../services/pushService'
import { Alert } from '../ui/Alert'
import { IosInstallSheet } from './IosInstallSheet'

const IOS_HINT =
  'On iPhone and iPad, push notifications only work from the installed app (iOS 16.4 or newer): open FastBip in Safari, tap Share → Add to Home Screen, then launch it from the Home Screen and enable notifications here.'

function BellIcon() {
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
      <path d="M18 8a6 6 0 1 0-12 0c0 6-2 7-2 7h16s-2-1-2-7" />
      <path d="M13.7 20a2 2 0 0 1-3.4 0" />
    </svg>
  )
}

/** Small pill that turns green/warm depending on whether a capability is there. */
function StatusChip({
  ok,
  label,
  neutral = false,
}: {
  ok: boolean
  label: string
  neutral?: boolean
}) {
  const tone = neutral
    ? 'border-base-300 text-base-content/60'
    : ok
      ? 'border-success/40 bg-success/10 text-success'
      : 'border-warning/40 bg-warning/10 text-warning'

  const dot = neutral ? 'bg-base-content/40' : ok ? 'bg-success' : 'bg-warning'

  return (
    <span
      className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-1 text-[11px] font-medium ${tone}`}
    >
      <span className={`h-1.5 w-1.5 rounded-full ${dot}`} />
      {label}
    </span>
  )
}

/** Mock of the OS notification, so the design is visible before enabling it. */
function NotificationPreview() {
  const { t } = useI18n()

  return (
    <div className="rounded-box border border-base-300 bg-base-200/60 p-3">
      <div className="mb-2 flex flex-wrap items-baseline justify-between gap-1">
        <span className="text-[11px] font-semibold uppercase tracking-wide text-base-content/50">
          {t('What it looks like')}
        </span>
        <span className="text-[11px] text-base-content/40">
          {t('Android, iOS and desktop')}
        </span>
      </div>

      <div className="flex items-start gap-3 rounded-field bg-base-100 p-3 shadow-sm">
        <img src="/icons/icon-192.png" alt="" className="h-10 w-10 rounded-lg" />
        <div className="min-w-0 flex-1">
          <div className="flex items-baseline justify-between gap-2">
            <p className="truncate text-sm font-semibold">{t('Order #12 is ready')}</p>
            <span className="shrink-0 text-[10px] text-base-content/40">{t('just now')}</span>
          </div>
          <p className="mt-0.5 line-clamp-2 text-xs text-base-content/70">
            {t('Demo Bistro — order #12 is ready for pickup.')}
          </p>
          <div className="mt-2 flex flex-wrap gap-1.5">
            <span className="badge badge-primary badge-sm">{t('Track order')}</span>
            <span className="badge badge-ghost badge-sm">{t('Got it')}</span>
          </div>
        </div>
      </div>
    </div>
  )
}

export function PushNotificationsCard() {
  const { t } = useI18n()
  const [state, setState] = useState<PushState | null>(null)
  const [status, setStatus] = useState<PushStatus | null>(null)
  const [busy, setBusy] = useState<'enable' | 'disable' | 'test' | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const [sheetOpen, setSheetOpen] = useState(false)

  const refresh = useCallback(async () => {
    const [nextState, nextStatus] = await Promise.all([
      pushService.getState(),
      pushService.status().catch(() => null),
    ])

    setState(nextState)
    setStatus(nextStatus)
  }, [])

  useEffect(() => {
    let active = true
    Promise.all([
      pushService.getState(),
      pushService.status().catch(() => null),
    ]).then(([nextState, nextStatus]) => {
      if (!active) return
      setState(nextState)
      setStatus(nextStatus)
    })
    return () => {
      active = false
    }
  }, [])

  async function run(action: 'enable' | 'disable' | 'test') {
    setBusy(action)
    setError(null)
    setNotice(null)

    try {
      if (action === 'enable') {
        await pushService.enable()
        setNotice(t('Notifications enabled on this device.'))
      } else if (action === 'disable') {
        await pushService.disable()
        setNotice(t('Notifications disabled on this device.'))
      } else {
        const sent = await pushService.sendTest()
        setNotice(
          sent > 0
            ? sent === 1
              ? t('Test notification sent to {count} device.', { count: sent })
              : t('Test notification sent to {count} devices.', { count: sent })
            : t('No device accepted the notification. Re-enable notifications on the phone.'),
        )
      }
      await refresh()
    } catch (actionError) {
      setError(getErrorMessage(actionError))
      await refresh()
    } finally {
      setBusy(null)
    }
  }

  // iOS below 16.4 has no Web Push API at all, so adding the site to the Home
  // Screen would not help: say so instead of pointing at the install steps.
  const iosTooOld = Boolean(
    state?.ios && state?.iosVersion != null && state.iosVersion < 16.4,
  )
  const iosNeedsInstall = Boolean(state?.ios && !state?.standalone && !iosTooOld)
  const canEnable =
    state?.supported && state?.serverEnabled && !iosNeedsInstall && !iosTooOld && !state?.subscribed

  return (
    <div className="card bg-base-100 shadow-sm">
      <div className="card-body gap-5">
        <div className="flex items-start gap-3">
          <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-full bg-primary/10 text-primary">
            <BellIcon />
          </span>

          <div className="min-w-0 flex-1">
            <div className="flex flex-wrap items-center gap-2">
              <h2 className="card-title text-base">{t('Push notifications')}</h2>
              <span
                className={`badge badge-sm ${state?.subscribed ? 'badge-success' : 'badge-ghost'}`}
              >
                {state?.subscribed ? t('On this device') : t('Off')}
              </span>
            </div>

            <p className="mt-1 text-sm text-base-content/70">
              {t(
                'Get an alert when an order is created or marked ready. Works on Android and desktop right away, and on iPhone once FastBip is added to the Home Screen (iOS 16.4+).',
              )}
            </p>
          </div>
        </div>

        <NotificationPreview />

        {state && (
          <div className="flex flex-wrap gap-1.5">
            <StatusChip
              ok={state.supported}
              label={state.supported ? t('Push supported') : t('No push API')}
            />
            <StatusChip
              ok={state.permission === 'granted'}
              label={t('Permission: {value}', { value: state.permission })}
            />
            <StatusChip
              ok={state.serverEnabled}
              label={state.serverEnabled ? t('Server ready') : t('No VAPID keys')}
            />
            {status && (
              <StatusChip
                ok={status.devices > 0}
                label={
                  status.devices === 1
                    ? t('{count} device', { count: status.devices })
                    : t('{count} devices', { count: status.devices })
                }
              />
            )}
            <StatusChip
              neutral
              ok={false}
              label={state.standalone ? t('Installed app') : t('Browser tab')}
            />
          </div>
        )}

        {state?.subscribed && status && (
          <p className="text-xs text-base-content/60">
            {status.lastSuccessAt
              ? t('Last delivered {time}', {
                  time: new Date(status.lastSuccessAt).toLocaleString(),
                })
              : t('No delivery yet — send a test to check this device.')}
          </p>
        )}

        {status?.lastError && (
          <Alert
            variant="warning"
            messages={[t('Last delivery error: {error}', { error: status.lastError })]}
          />
        )}

        <Alert variant="error" messages={error ? [error] : null} />
        <Alert variant="success" messages={notice ? [notice] : null} />

        {state && !state.supported && (
          <Alert variant="info">
            {t(
              'This browser does not support push notifications. Install FastBip or use Chrome, Edge, Firefox or Safari on a phone.',
            )}
          </Alert>
        )}

        {iosTooOld && (
          <Alert variant="info">
            {t(
              'This iPhone or iPad runs iOS {version}. Web push needs iOS 16.4 or newer (Settings → General → Software Update). Until then the order page still refreshes by itself every few seconds while it is open.',
              { version: state?.iosVersion?.toFixed(1) ?? '' },
            )}
          </Alert>
        )}

        {iosNeedsInstall && (
          <Alert variant="info">
            <span>{t(IOS_HINT)}</span>
          </Alert>
        )}

        {state?.supported && !state.serverEnabled && (
          <Alert variant="warning">
            {t('The API has no VAPID keys configured, so notifications cannot be enabled yet.')}
          </Alert>
        )}

        {state?.supported && state.permission === 'denied' && (
          <Alert variant="warning">
            {t(
              "Notifications are blocked for this site. Allow them in the browser's site settings, then reload this page.",
            )}
          </Alert>
        )}

        <div className="flex flex-wrap gap-2">
          {!state?.subscribed ? (
            <button
              type="button"
              className="btn btn-primary btn-sm"
              onClick={() => (iosNeedsInstall ? setSheetOpen(true) : run('enable'))}
              disabled={(!canEnable && !iosNeedsInstall) || busy !== null}
            >
              {busy === 'enable' ? (
                <span className="loading loading-spinner loading-xs" />
              ) : (
                t('Enable notifications')
              )}
            </button>
          ) : (
            <>
              <button
                type="button"
                className="btn btn-sm"
                onClick={() => run('test')}
                disabled={busy !== null}
              >
                {busy === 'test' ? (
                  <span className="loading loading-spinner loading-xs" />
                ) : (
                  t('Send test notification')
                )}
              </button>
              <button
                type="button"
                className="btn btn-ghost btn-sm"
                onClick={() => run('disable')}
                disabled={busy !== null}
              >
                {busy === 'disable' ? (
                  <span className="loading loading-spinner loading-xs" />
                ) : (
                  t('Disable on this device')
                )}
              </button>
            </>
          )}
        </div>

        <p className="text-xs text-base-content/50">
          {t(
            'Push needs HTTPS (or localhost). Phones must reach the app over HTTPS, so use a tunnel or a deployed URL when testing on a real device. Signing out unsubscribes this device.',
          )}
        </p>
      </div>

      <IosInstallSheet open={sheetOpen} onClose={() => setSheetOpen(false)} />
    </div>
  )
}
