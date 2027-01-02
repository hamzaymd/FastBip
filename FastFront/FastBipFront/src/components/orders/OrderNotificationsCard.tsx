import { useEffect, useRef, useState } from 'react'
import { getErrorMessage } from '../../services/apiClient'
import { useI18n } from '../../i18n/i18nContext'
import { ORDER_PUSH_CHANGED_EVENT, pushService } from '../../services/pushService'
import type { OrderPushRef } from '../../services/pushService'
import { Alert } from '../ui/Alert'
import { IosInstallSheet } from '../notifications/IosInstallSheet'

interface Props {
  /** Order token link, or store id + number + key from the permanent QR page. */
  target: OrderPushRef
  /** Only offer notifications while the order can still change. */
  active: boolean
}

const IOS_HINT =
  'On iPhone and iPad, add FastBip to the Home Screen (Share → Add to Home Screen), open it from there, then enable notifications here.'

/**
 * The customer scanned a QR code: they have no account, so the order token or
 * the order key from the permanent QR page authorizes this browser to receive
 * updates for this one order.
 */
export function OrderNotificationsCard({ target, active }: Props) {
  const { t } = useI18n()

  const targetKey =
    'token' in target ? target.token : `${target.storeId}:${target.orderNumber}`

  // Browser capabilities do not change during the page's life: read them once
  // when the component first renders instead of syncing them from an effect.
  const [environment] = useState(() => {
    // iPhone in a Safari tab: Apple only allows push from the Home Screen app.
    const inSafariTab = pushService.needsHomeScreenInstall()
    const version = pushService.iosSystemVersion()

    return {
      ios: pushService.isIos(),
      supported: pushService.isSupported(),
      blocked: 'Notification' in window && Notification.permission === 'denied',
      needsInstall: inSafariTab && (version == null || version >= 16.4),
      iosTooOld: inSafariTab && version != null && version < 16.4,
    }
  })
  const { ios, supported, blocked, needsInstall, iosTooOld } = environment
  const [sheetOpen, setSheetOpen] = useState(false)
  const [on, setOn] = useState(() => pushService.hasOrderPush(target))
  const [lastTargetKey, setLastTargetKey] = useState(targetKey)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const targetRef = useRef(target)

  useEffect(() => {
    targetRef.current = target
  })

  // The tracking page can switch to another order without a full reload.
  if (lastTargetKey !== targetKey) {
    setLastTargetKey(targetKey)
    setOn(pushService.hasOrderPush(target))
  }

  // The bottom alert bar can enable or disable alerts for the same order.
  // Follow it at once instead of keeping the old "Notify me" state.
  useEffect(() => {
    const sync = () => setOn(pushService.hasOrderPush(targetRef.current))

    window.addEventListener(ORDER_PUSH_CHANGED_EVENT, sync)
    window.addEventListener('storage', sync)

    return () => {
      window.removeEventListener(ORDER_PUSH_CHANGED_EVENT, sync)
      window.removeEventListener('storage', sync)
    }
  }, [targetKey])

  if (!active) return null

  async function toggle() {
    setBusy(true)
    setError(null)
    setNotice(null)

    try {
      if (on) {
        await pushService.disableForOrder(target)
        setOn(false)
        setNotice(t('Notifications are off for this order.'))
      } else {
        await pushService.enableForOrder(target)
        setOn(true)
        setNotice(t('Notifications are on for this order.'))
      }
    } catch (actionError) {
      setError(getErrorMessage(actionError))
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="rounded-box border border-base-300 p-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="text-sm font-semibold">{t('Get notified when it is ready')}</h2>
        {on && <span className="badge badge-success badge-sm">{t('On')}</span>}
      </div>

      <p className="mt-1 text-xs text-base-content/70">
        {t('We can send a notification to this device when your order is ready. No account needed.')}
      </p>

      {ios && (
        <p className="mt-2 text-xs text-base-content/60">
          {t(
            'On iPhone, sound needs Silent mode off and Sounds enabled in Settings → Notifications → FastBip.',
          )}
        </p>
      )}

      {needsInstall && (
        <div className="mt-2">
          <Alert variant="info">
            <span>{t(IOS_HINT)}</span>
          </Alert>
        </div>
      )}

      {iosTooOld && (
        <div className="mt-2">
          <Alert variant="info">
            {t(
              'This iPhone runs an iOS version without web push (iOS 16.4 or newer needed). This page still refreshes by itself every few seconds while it is open.',
            )}
          </Alert>
        </div>
      )}

      {blocked && (
        <div className="mt-2">
          <Alert variant="warning">
            {t(
              'Notifications are blocked for this site. Allow them in the browser settings for this page, then reload.',
            )}
          </Alert>
        </div>
      )}

      {error && (
        <div className="mt-2">
          <Alert variant="error" messages={[error]} />
        </div>
      )}

      {notice && (
        <div className="mt-2">
          <Alert variant="success" messages={[notice]} />
        </div>
      )}

      <button
        type="button"
        className={on ? 'btn btn-ghost btn-sm mt-3' : 'btn btn-primary btn-sm mt-3'}
        onClick={() => (needsInstall ? setSheetOpen(true) : toggle())}
        disabled={busy || !supported || blocked || iosTooOld}
      >
        {busy ? (
          <span className="loading loading-spinner loading-xs" />
        ) : on ? (
          t('Turn off for this order')
        ) : needsInstall ? (
          t('Add to Home Screen')
        ) : (
          t('Notify me')
        )}
      </button>

      <IosInstallSheet
        open={sheetOpen}
        onClose={() => setSheetOpen(false)}
        onInstalled={() => {
          setSheetOpen(false)
          setNotice(t('Home Screen app added. Open it from the icon, then tap “Enable notifications” there.'))
        }}
      />
    </div>
  )
}
