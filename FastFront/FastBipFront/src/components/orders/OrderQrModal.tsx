import { useState } from 'react'
import { Link } from '@tanstack/react-router'
import type { OrderListItem } from '../../types/order'
import { useI18n } from '../../i18n/i18nContext'
import { useRole } from '../../hooks/useRole'
import { Modal } from '../ui/Modal'
import { OrderQrCode } from './OrderQrCode'
import { OrderStatusBadge } from './OrderStatusBadge'

interface OrderQrModalProps {
  order: OrderListItem | null
  onClose: () => void
}

/** Re-opens the customer QR for an order that is still on the board. */
export function OrderQrModal({ order, onClose }: OrderQrModalProps) {
  const { t } = useI18n()
  const { isAdmin } = useRole()
  const [copied, setCopied] = useState(false)
  const token = order?.customerUrl.split('/order/').pop() ?? ''

  async function handleCopy() {
    if (!order?.customerUrl) return
    try {
      await navigator.clipboard.writeText(order.customerUrl)
      setCopied(true)
      window.setTimeout(() => setCopied(false), 2000)
    } catch {
      // Clipboard access can be denied; the URL stays selectable in the field.
    }
  }

  return (
    <Modal
      open={order !== null}
      title={
        order
          ? t('Order #{number} QR code', { number: order.orderNumber })
          : t('Order QR code')
      }
      onClose={onClose}
    >
      {order && (
        <>
          <div className="flex flex-wrap items-center justify-between gap-2">
            <span className="text-sm text-base-content/70">{order.storeName}</span>
            <OrderStatusBadge status={order.status} />
          </div>

          {order.customerUrl ? (
            <>
              <OrderQrCode value={order.customerUrl} size={240} />

              {/* Only admins get the written customer link and the button to open it. */}
              {isAdmin && (
                <>
                  <div className="flex gap-2">
                    <input
                      className="input input-sm w-full"
                      readOnly
                      value={order.customerUrl}
                      aria-label={t('Customer tracking link')}
                    />
                    <button type="button" className="btn btn-sm" onClick={handleCopy}>
                      {copied ? t('Copied') : t('Copy')}
                    </button>
                  </div>

                  {token && (
                    <Link to="/order/$token" params={{ token }} className="link link-primary text-sm">
                      {t('Open the customer view')}
                    </Link>
                  )}
                </>
              )}

              <p className="text-xs text-base-content/60">
                {t('The QR stays available while the order is on the board.')}
              </p>
            </>
          ) : (
            <p className="text-sm text-base-content/70">
              {t(
                'This order was created before QR links were stored, so its QR cannot be shown again. Orders created from now on can be re-opened here at any time.',
              )}
            </p>
          )}
        </>
      )}
    </Modal>
  )
}
