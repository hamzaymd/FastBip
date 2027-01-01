import { useCallback, useEffect, useState } from 'react'
import { Link } from '@tanstack/react-router'
import { getErrorMessages } from '../services/apiClient'
import { orderService } from '../services/orderService'
import { storeService } from '../services/storeService'
import { useAsyncResource } from '../hooks/useAsyncResource'
import { useStoreEvents } from '../hooks/useStoreEvents'
import { useI18n } from '../i18n/i18nContext'
import type { OrderListItem, OrderStatus } from '../types/order'
import type { StoreResponse } from '../types/store'
import { Alert } from '../components/ui/Alert'
import { LanguageSwitcher } from '../components/layout/LanguageSwitcher'
import { NextStatusButton } from '../components/orders/NextStatusButton'
import { OrderStatusBadge } from '../components/orders/OrderStatusBadge'
import { OrderTimer } from '../components/orders/OrderTimer'

const EMPTY_STORES: StoreResponse[] = []
const EMPTY_ORDERS: OrderListItem[] = []

/** Border colour per status so the eye finds the next step on a tablet. */
const CARD_BORDER: Record<string, string> = {
  Pending: 'border-warning',
  Preparing: 'border-info',
  Ready: 'border-success',
}

function isActiveOrder(order: OrderListItem): boolean {
  return order.status === 'Pending' || order.status === 'Preparing' || order.status === 'Ready'
}

function requestStatus(id: string, target: OrderStatus): Promise<OrderListItem> {
  switch (target) {
    case 'Preparing':
      return orderService.markPreparing(id)
    case 'Ready':
      return orderService.markReady(id)
    case 'Completed':
      return orderService.markCompleted(id)
    default:
      return Promise.reject(new Error(`Unsupported status: ${target}`))
  }
}

/**
 * Full-screen tablet view for the kitchen. It shows only active orders
 * (Pending, Preparing, Ready) with big numbers, live wait timers and one big
 * next-step button per order. It reloads every 5 seconds, like the order board.
 */
export function KitchenPage() {
  const { t } = useI18n()
  const storesResource = useAsyncResource(storeService.list)
  const stores = storesResource.data ?? EMPTY_STORES

  const [chosenStoreId, setChosenStoreId] = useState('')
  const [actionError, setActionError] = useState<string | null>(null)
  const [busy, setBusy] = useState<{ orderId: string; target: OrderStatus } | null>(null)
  const [reminderBusyId, setReminderBusyId] = useState<string | null>(null)
  const [reminderMessage, setReminderMessage] = useState<{
    variant: 'success' | 'warning'
    text: string
  } | null>(null)

  // Stores arrive asynchronously: fall back to the first accessible one until
  // the user picks another (or the picked store is no longer accessible).
  const storeId = stores.some((store) => store.id === chosenStoreId)
    ? chosenStoreId
    : (stores[0]?.id ?? '')

  const loadOrders = useCallback(
    () => (storeId ? orderService.list(storeId) : Promise.resolve(EMPTY_ORDERS)),
    [storeId],
  )

  const ordersResource = useAsyncResource(loadOrders, storeId)
  const orders = ordersResource.data ?? EMPTY_ORDERS
  const { reload: reloadOrders } = ordersResource

  useStoreEvents(storeId, reloadOrders)

  useEffect(() => {
    if (!storeId) return

    const timer = window.setInterval(reloadOrders, 5000)
    const onVisible = () => {
      if (document.visibilityState === 'visible') reloadOrders()
    }

    document.addEventListener('visibilitychange', onVisible)

    return () => {
      window.clearInterval(timer)
      document.removeEventListener('visibilitychange', onVisible)
    }
  }, [storeId, reloadOrders])

  const selectedStore = stores.find((store) => store.id === storeId)
  const activeOrders = orders
    .filter(isActiveOrder)
    .sort((left, right) => Date.parse(left.createdAt) - Date.parse(right.createdAt))

  async function handleReminder(orderId: string) {
    setReminderBusyId(orderId)
    setActionError(null)
    setReminderMessage(null)
    try {
      const result = await orderService.sendReminder(orderId)

      if (result.devices === 0) {
        setReminderMessage({
          variant: 'warning',
          text: t('No customer device is subscribed to this order yet.'),
        })
      } else {
        setReminderMessage({
          variant: 'success',
          text:
            result.devices === 1
              ? t('Reminder sent to {count} device.', { count: result.devices })
              : t('Reminder sent to {count} devices.', { count: result.devices }),
        })
      }
    } catch (error) {
      setActionError(getErrorMessages(error).join(' '))
    } finally {
      setReminderBusyId(null)
    }
  }

  async function handleAction(orderId: string, target: OrderStatus) {
    setBusy({ orderId, target })
    setActionError(null)
    try {
      await requestStatus(orderId, target)
      reloadOrders()
    } catch (error) {
      setActionError(getErrorMessages(error).join(' '))
    } finally {
      setBusy(null)
    }
  }

  return (
    <div className="flex min-h-screen flex-col gap-4 bg-base-200 p-4 sm:p-6">
      <header className="flex flex-wrap items-center justify-between gap-3">
        <div className="min-w-0">
          <h1 className="text-3xl font-bold tracking-tight sm:text-4xl">{t('Kitchen')}</h1>
          {selectedStore && (
            <p className="mt-1 truncate text-base text-base-content/70">{selectedStore.name}</p>
          )}
        </div>
        <div className="flex flex-wrap items-center gap-2">
          {stores.length > 1 && (
            <select
              className="select select-lg"
              aria-label={t('Store')}
              value={storeId}
              onChange={(event) => setChosenStoreId(event.target.value)}
            >
              {stores.map((store) => (
                <option key={store.id} value={store.id}>
                  {store.name}
                </option>
              ))}
            </select>
          )}
          <Link to="/orders" className="btn btn-outline btn-lg">
            {t('Orders')}
          </Link>
          <LanguageSwitcher variant="minimal" />
        </div>
      </header>

      <Alert messages={storesResource.error ? [storesResource.error] : null} />
      <Alert variant="error" messages={actionError ? [actionError] : null} />
      {reminderMessage && (
        <Alert variant={reminderMessage.variant} messages={[reminderMessage.text]} />
      )}
      <Alert messages={ordersResource.error ? [ordersResource.error] : null} />

      {!storesResource.loading && stores.length === 0 && (
        <Alert variant="info">
          {t('You are not assigned to a store yet. Ask the owner to add you to one.')}
        </Alert>
      )}

      {ordersResource.loading && orders.length === 0 ? (
        <div className="grid flex-1 place-items-center">
          <span className="loading loading-spinner loading-lg" />
        </div>
      ) : activeOrders.length === 0 ? (
        <div className="grid flex-1 place-items-center">
          <div className="text-center">
            <p className="text-2xl font-semibold sm:text-3xl">{t('Nothing in the queue')}</p>
            <p className="mt-2 text-base text-base-content/70">
              {t('New orders show up here within a few seconds.')}
            </p>
          </div>
        </div>
      ) : (
        <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
          {activeOrders.map((order) => (
            <article
              key={order.id}
              className={`rounded-box border-4 ${
                CARD_BORDER[order.status] ?? 'border-base-300'
              } bg-base-100 p-5 shadow-sm`}
            >
              <div className="flex items-start justify-between gap-3">
                <span className="font-mono text-6xl font-bold leading-none tabular-nums sm:text-7xl">
                  #{order.orderNumber}
                </span>
                <OrderStatusBadge status={order.status} />
              </div>

              <div className="mt-4 flex flex-wrap items-center justify-between gap-2">
                <OrderTimer
                  status={order.status}
                  createdAt={order.createdAt}
                  readyAt={order.readyAt}
                  size="lg"
                />
                <span className="text-sm text-base-content/60">{order.takenByName ?? '—'}</span>
              </div>

              <NextStatusButton
                status={order.status}
                busy={busy?.orderId === order.id ? busy.target : null}
                disabled={busy !== null}
                size="xl"
                className="mt-5"
                onAction={(target) => handleAction(order.id, target)}
              />

              {order.status === 'Ready' && (
                <button
                  type="button"
                  className="btn btn-outline btn-lg mt-3 w-full"
                  onClick={() => void handleReminder(order.id)}
                  disabled={busy !== null || reminderBusyId === order.id}
                >
                  {reminderBusyId === order.id ? (
                    <span className="loading loading-spinner loading-sm" />
                  ) : (
                    t('Send reminder')
                  )}
                </button>
              )}
            </article>
          ))}
        </div>
      )}
    </div>
  )
}
