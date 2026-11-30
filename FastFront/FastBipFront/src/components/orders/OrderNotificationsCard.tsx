import { useEffect, useState } from 'react'
import { getErrorMessage } from '../../services/apiClient'
import { pushService } from '../../services/pushService'
import { Alert } from '../ui/Alert'

interface Props {
  token: string
  /** Only offer notifications while the order can still change. */
  active: boolean
}

const IOS_HINT =
  'On iPhone and iPad, add FastBip to the Home Screen (Share → Add to Home Screen), open it from there, then enable notifications here.'

/**
 * The customer scanned a QR code: they have no account, so the order token
 * authorizes this browser to receive updates for this one order.
 */
export function OrderNotificationsCard({ token, active }: Props) {
  const [supported, setSupported] = useState(true)
  const [blocked, setBlocked] = useState(false)
  const [needsInstall, setNeedsInstall] = useState(false)
  const [on, setOn] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)

  useEffect(() => {
    setSupported(pushService.isSupported())
    setBlocked(
      'Notification' in window && Notification.permission === 'denied',
    )
    setNeedsInstall(
      /iPad|iPhone|iPod/.test(navigator.userAgent) &&
        !window.matchMedia('(display-mode: standalone)').matches,
    )
    setOn(pushService.hasOrderPush(token))
  }, [token])

  if (!active) return null

  async function toggle() {
    setBusy(true)
    setError(null)
    setNotice(null)

    try {
      if (on) {
        await pushService.disableForOrder(token)
        setOn(false)
        setNotice('Notifications are off for this order.')
      } else {
        await pushService.enableForOrder(token)
        setOn(true)
        setNotice('Notifications are on for this order.')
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
        <h2 className="text-sm font-semibold">Get notified when it is ready</h2>
        {on && <span className="badge badge-success badge-sm">On</span>}
      </div>

      <p className="mt-1 text-xs text-base-content/70">
        We can send a notification to this device when your order is ready. No account
        needed.
      </p>

      {needsInstall && (
        <div className="mt-2">
          <Alert variant="info">
            <span>{IOS_HINT}</span>
          </Alert>
        </div>
      )}

      {!supported && (
        <div className="mt-2">
          <Alert variant="info">
            This browser cannot show notifications. Open this link in Chrome or Safari.
          </Alert>
        </div>
      )}

      {blocked && (
        <div className="mt-2">
          <Alert variant="warning">
            Notifications are blocked for this site. Allow them in the browser settings for
            this page, then reload.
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
        onClick={toggle}
        disabled={busy || !supported || blocked}
      >
        {busy ? (
          <span className="loading loading-spinner loading-xs" />
        ) : on ? (
          'Turn off for this order'
        ) : (
          'Notify me'
        )}
      </button>
    </div>
  )
}
