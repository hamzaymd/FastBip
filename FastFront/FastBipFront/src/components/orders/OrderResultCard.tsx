import { useState } from 'react'
import { Link } from '@tanstack/react-router'
import type { OrderResponse, OrderStatus } from '../../types/order'
import { useI18n } from '../../i18n/i18nContext'
import { useRole } from '../../hooks/useRole'
import { OrderQrCode } from './OrderQrCode'
import { OrderStatusBadge } from './OrderStatusBadge'
import { actionsForStatus } from './orderStatusActions'

interface OrderResultCardProps {
  order: OrderResponse
  busyAction: OrderStatus | null
  onAction: (target: OrderStatus) => void
}

function formatDate(value: string): string {
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString()
}

export function OrderResultCard({ order, busyAction, onAction }: OrderResultCardProps) {
  const { t } = useI18n()
  const { isAdmin } = useRole()
  const [copied, setCopied] = useState(false)
  const token = order.customerUrl.split('/order/').pop() ?? ''
  const actions = actionsForStatus(order.status)

  async function handleCopy() {
    try {
      await navigator.clipboard.writeText(order.customerUrl)
      setCopied(true)
      window.setTimeout(() => setCopied(false), 2000)
    } catch {
      // Clipboard access can be denied; the URL stays selectable in the field.
    }
  }

  return (
    <div className="card bg-base-100 shadow-sm">
      <div className="card-body gap-4">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h3 className="card-title text-base">
            {t('Order #{number}', { number: order.orderNumber })}
          </h3>
          <OrderStatusBadge status={order.status} />
        </div>

        <div className="flex flex-col gap-4 sm:flex-row sm:items-start">
          <OrderQrCode value={order.customerUrl} size={224} />

          <div className="flex flex-1 flex-col gap-3">
            {/* Only admins get the written customer link and the button to open it. */}
            {isAdmin && (
              <div className="flex flex-col gap-1">
                <span className="text-xs uppercase tracking-wide text-base-content/60">
                  {t('Customer link')}
                </span>
                <div className="flex gap-2">
                  <input className="input input-sm w-full" readOnly value={order.customerUrl} />
                  <button type="button" className="btn btn-sm" onClick={handleCopy}>
                    {copied ? t('Copied') : t('Copy')}
                  </button>
                </div>
                {token && (
                  <Link to="/order/$token" params={{ token }} className="link link-primary text-sm">
                    {t('Open the customer view')}
                  </Link>
                )}
              </div>
            )}

            <dl className="grid gap-2 text-xs text-base-content/60 sm:grid-cols-2">
              <div>
                <dt className="uppercase tracking-wide">{t('Created')}</dt>
                <dd>{formatDate(order.createdAt)}</dd>
              </div>
              <div>
                <dt className="uppercase tracking-wide">{t('Link valid until')}</dt>
                <dd>{formatDate(order.expiresAt)}</dd>
              </div>
            </dl>
          </div>
        </div>

        {actions.length > 0 && (
          <div className="grid grid-cols-1 gap-2 sm:flex sm:flex-wrap sm:justify-end">
            {actions.map((action) => (
              <button
                key={action.target}
                type="button"
                className={`btn min-h-12 font-semibold shadow-sm sm:min-h-0 sm:btn-sm ${action.className}`}
                onClick={() => onAction(action.target)}
                disabled={busyAction !== null}
              >
                {busyAction === action.target ? (
                  <span className="loading loading-spinner loading-sm sm:loading-xs" />
                ) : (
                  t(action.label)
                )}
              </button>
            ))}
          </div>
        )}
      </div>
    </div>
  )
}
