import { useCallback, useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { useParams } from '@tanstack/react-router'
import { apiRequest, getErrorMessage } from '../services/apiClient'
import { showInAppAlert } from '../services/inAppAlerts'
import { orderService } from '../services/orderService'
import { applyBranding } from '../services/branding'
import { tenantService } from '../services/tenantService'
import { useAsyncResource } from '../hooks/useAsyncResource'
import { useForcedLightTheme } from '../hooks/useForcedLightTheme'
import { useI18n } from '../i18n/i18nContext'
import { Alert } from '../components/ui/Alert'
import { LanguageSwitcher } from '../components/layout/LanguageSwitcher'
import { FollowLinks } from '../components/customer/FollowLinks'
import { CustomerLoader } from '../components/customer/CustomerLoader'
import { OrderStatusBadge } from '../components/orders/OrderStatusBadge'
import { OrderNotificationsCard } from '../components/orders/OrderNotificationsCard'
import { TextSkeleton } from '../components/ui/Skeletons'
import type { OrderStatus, PublicOrderResponse, PublicStoreOrder } from '../types/order'
import type { StoreBranding } from '../types/tenant'

const MIN_ORDER_NUMBER = 101
const MAX_ORDER_NUMBER = 130
const LEGACY_MIN_ORDER_NUMBER = 1
const LEGACY_MAX_ORDER_NUMBER = 30
const EMPTY_ORDERS: PublicStoreOrder[] = []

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

/** " 105 " → "105"; null outside 101–130 and the legacy 1–30 range. */
function normalizeOrderNumber(raw: string): string | null {
  const text = raw.trim()
  if (!/^\d+$/.test(text)) return null
  const value = Number(text)
  const inNewRange = value >= MIN_ORDER_NUMBER && value <= MAX_ORDER_NUMBER
  const inLegacyRange = value >= LEGACY_MIN_ORDER_NUMBER && value <= LEGACY_MAX_ORDER_NUMBER
  if (!inNewRange && !inLegacyRange) return null
  return String(value)
}

function useIsVisible() {
  const [visible, setVisible] = useState(
    typeof document === 'undefined' || document.visibilityState === 'visible',
  )

  useEffect(() => {
    const onVisibility = () => setVisible(document.visibilityState === 'visible')
    document.addEventListener('visibilitychange', onVisibility)
    return () => document.removeEventListener('visibilitychange', onVisibility)
  }, [])

  return visible
}

function useOrderPoll(
  storeId: string | null,
  orderNumber: string | null,
  orderKey: string | null,
  order: PublicOrderResponse | null,
  onUpdate: (order: PublicOrderResponse | null, error: string | null) => void,
) {
  const visible = useIsVisible()
  const isActive = Boolean(
    order && order.status !== 'Completed' && order.status !== 'Cancelled',
  )

  useEffect(() => {
    if (!storeId || !orderNumber || !isActive || !visible) return

    let active = true

    const load = () => {
      orderService
        .getPublicStoreOrder(storeId, orderNumber, orderKey)
        .then((result) => {
          if (active) onUpdate(result, null)
        })
        .catch((error: unknown) => {
          if (active) onUpdate(null, getErrorMessage(error))
        })
    }

    load()
    const timer = window.setInterval(load, 3000)

    return () => {
      active = false
      window.clearInterval(timer)
    }
  }, [storeId, orderNumber, orderKey, isActive, visible, onUpdate])
}

function OrderSteps({ status }: { status: OrderStatus }) {
  const { t } = useI18n()
  const stageIndex = STAGES.indexOf(status)

  return (
    <ul className="steps steps-vertical text-sm">
      {STAGES.map((stage, index) => (
        <li key={stage} className={`step ${index <= stageIndex ? 'step-primary' : ''}`}>
          {t(STAGE_LABEL[stage])}
        </li>
      ))}
    </ul>
  )
}

function useOrderTitle(order: PublicOrderResponse | null) {
  const number = order?.orderNumber

  useEffect(() => {
    if (!number) return

    const previousTitle = document.title
    const meta = document.querySelector<HTMLMetaElement>(
      'meta[name="apple-mobile-web-app-title"]',
    )
    const previousName = meta?.getAttribute('content') ?? null

    const label = number
    document.title = `Order ${label} — FastBip`
    meta?.setAttribute('content', `Order ${label}`)

    return () => {
      document.title = previousTitle
      if (meta && previousName !== null) meta.setAttribute('content', previousName)
    }
  }, [number])
}

function useReadyAcknowledge(
  storeId: string,
  orderNumber: string | null,
  order: PublicOrderResponse | null,
) {
  const visible = useIsVisible()
  const ready = order?.status === 'Ready'
  const orderKey = order?.orderKey ?? null

  useEffect(() => {
    if (!orderNumber || !ready || !orderKey || !visible) return

    void apiRequest(
      `/api/public/stores/${encodeURIComponent(storeId)}/orders/${encodeURIComponent(orderNumber)}/ack?key=${encodeURIComponent(orderKey)}`,
      { method: 'POST', auth: false },
    ).catch(() => undefined)
  }, [storeId, orderNumber, ready, orderKey, visible])
}

function StoreBoard({
  liveOrders,
  loading,
  onPick,
}: {
  liveOrders: PublicStoreOrder[]
  loading: boolean
  onPick: (number: string) => void
}) {
  const { t } = useI18n()

  return (
    <div className="rounded-box border border-base-300 p-3">
      <h2 className="text-sm font-semibold">{t('Orders in progress')}</h2>
      {loading && liveOrders.length === 0 ? (
        <div className="mt-2">
          <TextSkeleton lines={2} />
        </div>
      ) : liveOrders.length === 0 ? (
        <p className="mt-2 text-xs text-base-content/60">
          {t('No orders are in progress right now.')}
        </p>
      ) : (
        <div className="mt-2 flex flex-wrap gap-2">
          {liveOrders.map((item) => (
            <button
              key={item.orderId}
              type="button"
              className="btn btn-outline btn-lg font-mono tabular-nums"
              onClick={() => onPick(item.orderNumber)}
            >
              {item.orderNumber}
            </button>
          ))}
        </div>
      )}
    </div>
  )
}

function StoreOrderPanel({
  storeId,
  orderNumber,
  order,
  onReset,
}: {
  storeId: string
  orderNumber: string
  order: PublicOrderResponse
  onReset: () => void
}) {
  const { t } = useI18n()
  const isActive = order.status !== 'Completed' && order.status !== 'Cancelled'

  return (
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
        <OrderSteps status={order.status} />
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

      <OrderNotificationsCard
        target={{ storeId, orderNumber, orderKey: order.orderKey ?? '' }}
        active={isActive}
      />

      <button type="button" className="btn btn-ghost btn-sm self-start" onClick={onReset}>
        {t('Your order number')}
      </button>
    </>
  )
}

function StoreOrderTracker({ storeId }: { storeId: string }) {
  const { t } = useI18n()
  useForcedLightTheme()
  const [input, setInput] = useState('')
  const [formError, setFormError] = useState<string | null>(null)
  const [activeNumber, setActiveNumber] = useState<string | null>(null)
  const [order, setOrder] = useState<PublicOrderResponse | null>(null)
  const [lookupError, setLookupError] = useState<string | null>(null)
  const [lookupLoading, setLookupLoading] = useState(false)
  const [boardKey, setBoardKey] = useState(0)
  const [branding, setBranding] = useState<StoreBranding | null>(null)
  const readyAlerted = useRef(false)

  // Permanent QR page: the workspace logo is known before any order is typed,
  // so the Home Screen icon already uses it.
  useEffect(() => {
    let active = true

    tenantService
      .publicStoreBranding(storeId)
      .then((result) => {
        if (!active) return
        setBranding(result)
        applyBranding(result, window.location.pathname)
      })
      .catch(() => undefined)

    return () => {
      active = false
      applyBranding(null)
    }
  }, [storeId])

  useOrderPoll(storeId, activeNumber, order?.orderKey ?? null, order, (next, error) => {
    setOrder(next)
    setLookupError(error)
  })
  useOrderTitle(order)
  useReadyAcknowledge(storeId, activeNumber, order)

  // A customer who opens the number after the status change never saw the push,
  // so the page raises the same banner itself.
  useEffect(() => {
    if (!order || order.status !== 'Ready' || readyAlerted.current) return

    readyAlerted.current = true
    showInAppAlert({
      title: t('Order #{number} is ready', { number: order.orderNumber }),
      body: order.storeName
        ? t('{store} — your order is ready for pickup.', { store: order.storeName })
        : t('Your order is ready for pickup.'),
      url: `/order/store/${storeId}`,
    })
  }, [order, storeId, t])

  const loadBoard = useCallback(
    () => orderService.getPublicStoreOrders(storeId),
    [storeId],
  )
  const board = useAsyncResource(loadBoard, `${storeId}:${boardKey}`)
  const { reload: reloadBoard } = board
  const liveOrders = board.data ?? EMPTY_ORDERS

  // The board refreshes automatically so a collected number disappears and a
  // new order shows up without the customer reloading.
  useEffect(() => {
    const timer = window.setInterval(reloadBoard, 5000)
    const onVisible = () => {
      if (document.visibilityState === 'visible') reloadBoard()
    }

    document.addEventListener('visibilitychange', onVisible)

    return () => {
      window.clearInterval(timer)
      document.removeEventListener('visibilitychange', onVisible)
    }
  }, [reloadBoard])

  function chooseOrderNumber(raw: string) {
    const normalized = normalizeOrderNumber(raw)
    if (!normalized) {
      setFormError(t('Enter an order number between 101 and 130.'))
      return
    }

    setFormError(null)
    setLookupError(null)
    setOrder(null)
    readyAlerted.current = false
    setInput(normalized)
    setActiveNumber(normalized)
    setLookupLoading(true)

    orderService
      .getPublicStoreOrder(storeId, normalized)
      .then((result) => {
        setOrder(result)
        setLookupLoading(false)
      })
      .catch((error: unknown) => {
        setLookupError(getErrorMessage(error))
        setLookupLoading(false)
      })
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    chooseOrderNumber(input)
  }

  function resetLookup() {
    setActiveNumber(null)
    setOrder(null)
    setLookupError(null)
    setLookupLoading(false)
  }

  const storeName = order?.storeName

  function retryBoard() {
    setBoardKey((value) => value + 1)
    reloadBoard()
  }

  return (
    <div className="grid min-h-screen place-items-center bg-base-200 p-4">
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
                  {branding?.tenantName || t('FastBip order tracking')}
                </p>
              </div>
              <h1 className="mt-1 text-2xl font-semibold tracking-tight">
                {order
                  ? t('Order #{number}', { number: order.orderNumber })
                  : t('Your order')}
              </h1>
              {storeName && <p className="mt-1 text-sm text-base-content/70">{storeName}</p>}
            </div>
            {/* The customer chooses the language here; alerts follow the choice. */}
            <LanguageSwitcher variant="minimal" className="shrink-0" />
          </div>

          {!order && (
            <>
              <p className="text-sm text-base-content/70">
                {t('Type the number on your receipt or order ticket, then tap “See my order”.')}
              </p>

              <form className="flex gap-2" onSubmit={handleSubmit} noValidate>
                <input
                  className="input w-full text-center text-2xl font-mono tabular-nums"
                  inputMode="numeric"
                  autoComplete="off"
                  aria-label={t('Enter your order number')}
                  placeholder={t('Enter your order number')}
                  value={input}
                  onChange={(event) => setInput(event.target.value)}
                />
                <button type="submit" className="btn btn-primary">
                  {t('See my order')}
                </button>
              </form>

              {formError && <Alert variant="error" messages={[formError]} />}

              <CustomerLoader error={board.error} onRetry={retryBoard} />

              {lookupLoading && <TextSkeleton lines={2} />}

              {activeNumber && !lookupLoading && lookupError && (
                <Alert
                  variant="warning"
                  messages={[
                    t('Order #{number} is not live right now. Ask the counter staff if you are unsure.', {
                      number: activeNumber,
                    }),
                  ]}
                />
              )}

              <StoreBoard
                liveOrders={liveOrders}
                loading={board.loading}
                onPick={chooseOrderNumber}
              />
            </>
          )}

          {order && activeNumber && (
            <StoreOrderPanel
              storeId={storeId}
              orderNumber={activeNumber}
              order={order}
              onReset={resetLookup}
            />
          )}

          <p className="text-xs text-base-content/50">
            {order
              ? t('This page refreshes automatically while your order is in progress.')
              : t('This tracking link works while the order is on the board.')}
          </p>

          <FollowLinks
            websiteUrl={branding?.websiteUrl}
            instagramUrl={branding?.instagramUrl}
          />
        </div>
      </div>
    </div>
  )
}

/**
 * The page behind the permanent QR code on a table or counter. The customer
 * scans the same code every time and then types (or taps) the order number.
 * Staff never turn the screen around.
 */
export function StoreOrderPage() {
  const { storeId } = useParams({ from: '/order/store/$storeId' })

  // The permanent page can switch to another store without a full reload.
  return <StoreOrderTracker key={storeId} storeId={storeId} />
}
