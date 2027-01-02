import { useCallback, useEffect, useRef } from 'react'
import { useParams } from '@tanstack/react-router'
import { orderService } from '../services/orderService'
import { apiRequest } from '../services/apiClient'
import { showInAppAlert } from '../services/inAppAlerts'
import { applyBranding } from '../services/branding'
import { useAsyncResource } from '../hooks/useAsyncResource'
import { useBranding } from '../hooks/useBranding'
import { useForcedLightTheme } from '../hooks/useForcedLightTheme'
import { useI18n } from '../i18n/i18nContext'
import { Alert } from '../components/ui/Alert'
import { LanguageSwitcher } from '../components/layout/LanguageSwitcher'
import { FollowLinks } from '../components/customer/FollowLinks'
import { OrderStatusBadge } from '../components/orders/OrderStatusBadge'
import { OrderNotificationsCard } from '../components/orders/OrderNotificationsCard'
import { NotificationStatusBar } from '../components/notifications/NotificationStatusBar'
import { TextSkeleton } from '../components/ui/Skeletons'
import type { OrderStatus } from '../types/order'

const STAGES: OrderStatus[] = ['Pending', 'Preparing', 'Ready', 'Completed']

const STAGE_LABEL: Record<string, string> = {
  Pending: 'Order placed',
  Preparing: 'Being prepared',
  Ready: 'Ready for pickup',
  Completed: 'Collected',
}

function formatDate(value: string): string {
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString()
}

export function PublicOrderPage() {
  const { token } = useParams({ from: '/order/$token' })
  useForcedLightTheme()
  const { t } = useI18n()
  const loadOrder = useCallback(() => orderService.getPublic(token), [token])
  // The page reloads while the order is active, so remember that this order was
  // already announced. A push for the same change is deduplicated inside the
  // alert component.
  const readyAlerted = useRef(false)
  const branding = useBranding()
  const { data: order, error, loading, reload } = useAsyncResource(loadOrder)

  const tenantId = order?.tenantId ?? null
  const tenantName = order?.tenantName ?? ''
  const tenantLogoUrl = order?.tenantLogoUrl ?? null

  // The Home Screen icon of this order page must use the company logo. With no
  // logo or no tenant, reset any branding left from a previous page.
  useEffect(() => {
    if (!tenantId) {
      applyBranding(null)
      return
    }

    applyBranding(
      { tenantId, tenantName, logoUrl: tenantLogoUrl },
      window.location.pathname,
    )

    return () => applyBranding(null)
  }, [tenantId, tenantName, tenantLogoUrl])

  const isActive = Boolean(
    order && order.status !== 'Completed' && order.status !== 'Cancelled',
  )

  // Poll while the order is still moving; stop once it is final. Three seconds
  // keeps the customer's screen within a status change, not up to 10 s behind.
  useEffect(() => {
    if (!isActive) return

    const timer = window.setInterval(reload, 3000)
    const onVisible = () => {
      if (document.visibilityState === 'visible') reload()
    }

    document.addEventListener('visibilitychange', onVisible)

    return () => {
      window.clearInterval(timer)
      document.removeEventListener('visibilitychange', onVisible)
    }
  }, [isActive, reload])

  // Seeing this page stops the repeated "order is ready" alerts the server sends

  // Only acknowledge when the customer can actually see that the order is ready.
  useEffect(() => {
    if (order?.status !== 'Ready') return

    const acknowledge = () => {
      if (document.visibilityState !== 'visible') return

      void apiRequest(`/api/public/orders/${encodeURIComponent(token)}/ack`, {
        method: 'POST',
        auth: false,
      }).catch(() => undefined)
    }

    acknowledge()
    document.addEventListener('visibilitychange', acknowledge)

    return () => document.removeEventListener('visibilitychange', acknowledge)
  }, [order?.status, token])


  // A customer who opens the link after the status change never saw the push,
  // so the page raises the same banner itself (deduplicated with the push).
  useEffect(() => {
    if (!order || order.status !== 'Ready' || readyAlerted.current) return

    readyAlerted.current = true
    showInAppAlert({
      title: t('Order #{number} is ready', { number: order.orderNumber }),
      body: order.storeName
        ? t('{store} — your order is ready for pickup.', { store: order.storeName })
        : t('Your order is ready for pickup.'),
      url: `/order/${token}`,
      token,
    })
  }, [order, token, t])

  // Home-screen name: "Order #12" instead of the staff app's name.
  useEffect(() => {
    if (!order) return

    const previousTitle = document.title
    const meta = document.querySelector<HTMLMetaElement>(
      'meta[name="apple-mobile-web-app-title"]',
    )
    const previousName = meta?.getAttribute('content') ?? null

    const label = order.orderNumber
    document.title = `Order ${label} — FastBip`
    meta?.setAttribute('content', `Order ${label}`)

    return () => {
      document.title = previousTitle
      if (meta && previousName !== null) meta.setAttribute('content', previousName)
    }
  }, [order])

  const stageIndex = order ? STAGES.indexOf(order.status) : -1

  return (
    <div className="fastbip-statusbar-space grid min-h-screen place-items-center bg-base-200 p-4">
      <div className="card w-full max-w-md bg-base-100 shadow-sm">
        <div className="card-body gap-4">
          <div className="flex items-start justify-between gap-3">
            <div className="min-w-0">
              <div className="flex items-center gap-2">
                {branding?.logoUrl && (
                  <img
                    src={branding.logoUrl}
                    alt=""
                    className="h-9 w-9 shrink-0 rounded-lg border border-base-300 bg-base-100 object-cover"
                  />
                )}
                <p className="text-xs font-semibold uppercase tracking-wide text-base-content/60">
                  {order?.tenantName || branding?.tenantName || t('FastBip order tracking')}
                </p>
              </div>
              <h1 className="mt-1 text-2xl font-semibold tracking-tight">
                {order
                  ? t('Order #{number}', { number: order.orderNumber })
                  : t('Your order')}
              </h1>
              {order?.storeName && (
                <p className="mt-1 text-sm text-base-content/70">{order.storeName}</p>
              )}
            </div>
            {/* The customer chooses the language here; alerts follow the choice. */}
            <LanguageSwitcher variant="minimal" className="shrink-0" />
          </div>

          {loading && !order && <TextSkeleton lines={4} />}

          {!loading && error && <Alert messages={[error]} />}

          {order && (
            <>
              <div className="flex items-center justify-between gap-2">
                <span className="text-sm text-base-content/70">{t('Current status')}</span>
                <OrderStatusBadge status={order.status} />
              </div>

              {order.status === 'Cancelled' ? (
                <Alert variant="error">
                  {t('This order was cancelled. Please talk to the counter staff.')}
                </Alert>
              ) : (
                <ul className="steps steps-vertical text-sm">
                  {STAGES.map((stage, index) => (
                    <li
                      key={stage}
                      className={`step ${index <= stageIndex ? 'step-primary' : ''}`}
                    >
                      {t(STAGE_LABEL[stage])}
                    </li>
                  ))}
                </ul>
              )}

              <dl className="grid gap-2 text-xs text-base-content/60 sm:grid-cols-2">
                <div>
                  <dt className="uppercase tracking-wide">{t('Created')}</dt>
                  <dd>{formatDate(order.createdAt)}</dd>
                </div>
                <div>
                  <dt className="uppercase tracking-wide">{t('Link expires')}</dt>
                  <dd>{formatDate(order.expiresAt)}</dd>
                </div>
              </dl>

              <OrderNotificationsCard target={{ token }} active={isActive} />
            </>
          )}

          <p className="text-xs text-base-content/50">
            {isActive
              ? t('This page refreshes automatically while your order is in progress.')
              : t('This tracking link works while the order is on the board.')}
          </p>

          <FollowLinks
            websiteUrl={order?.websiteUrl}
            instagramUrl={order?.instagramUrl}
          />
        </div>
      </div>

      <NotificationStatusBar orderToken={token} />
    </div>
  )
}
