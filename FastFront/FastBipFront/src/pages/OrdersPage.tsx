import { useCallback, useEffect, useState } from 'react'
import { Link } from '@tanstack/react-router'
import { getErrorMessages } from '../services/apiClient'
import { orderService } from '../services/orderService'
import { storeService } from '../services/storeService'
import { userService } from '../services/userService'
import { localizeServerText } from '../i18n/messages'
import { useAsyncResource } from '../hooks/useAsyncResource'
import { useRole } from '../hooks/useRole'
import { useI18n } from '../i18n/i18nContext'
import type { OrderListItem, OrderResponse, OrderStatus } from '../types/order'
import type { StoreResponse } from '../types/store'
import { Alert } from '../components/ui/Alert'
import { CreateOrderForm } from '../components/orders/CreateOrderForm'
import { EmptyState } from '../components/ui/EmptyState'
import { OrderQrModal } from '../components/orders/OrderQrModal'
import { OrderResultCard } from '../components/orders/OrderResultCard'
import { OrderStatusBadge } from '../components/orders/OrderStatusBadge'
import { StoreQrCard } from '../components/orders/StoreQrCard'
import { actionsForStatus } from '../components/orders/orderStatusActions'
import { PageHeader } from '../components/ui/PageHeader'
import { TableSkeleton } from '../components/ui/Skeletons'
import { Modal } from '../components/ui/Modal'
import { ChangePasswordForm } from '../components/profile/ChangePasswordForm'

const EMPTY_STORES: StoreResponse[] = []
const EMPTY_ORDERS: OrderListItem[] = []

interface OrderActionsProps {
  order: OrderListItem
  busy: { orderId: string; target: OrderStatus } | null
  size: 'xs' | 'sm' | 'md'
  className?: string
  qrClassName?: string
  onAction: (orderId: string, target: OrderStatus) => void
  onShowQr: (orderId: string) => void
}

function OrderActions({
  order,
  busy,
  size,
  className,
  qrClassName,
  onAction,
  onShowQr,
}: OrderActionsProps) {
  const { t } = useI18n()

  return (
    <div className={className ?? 'flex flex-wrap gap-2'}>
      <button
        type="button"
        className={`btn btn-${size} btn-secondary gap-2 font-semibold shadow-sm ${qrClassName ?? ''}`}
        onClick={() => onShowQr(order.id)}
      >
        {t('QR')}
      </button>
      {actionsForStatus(order.status).map((action) => (
        <button
          key={action.target}
          type="button"
          className={`btn btn-${size} ${action.className} font-semibold shadow-sm`}
          onClick={() => onAction(order.id, action.target)}
          disabled={busy !== null}
        >
          {busy?.orderId === order.id && busy.target === action.target ? (
            <span className={`loading loading-spinner loading-${size}`} />
          ) : (
            t(action.label)
          )}
        </button>
      ))}
    </div>
  )
}

function requestStatus(id: string, target: OrderStatus): Promise<OrderListItem> {
  switch (target) {
    case 'Preparing':
      return orderService.markPreparing(id)
    case 'Ready':
      return orderService.markReady(id)
    case 'Completed':
      return orderService.markCompleted(id)
    case 'Cancelled':
      return orderService.cancel(id)
    default:
      return Promise.reject(new Error(`Unsupported status: ${target}`))
  }
}

export function OrdersPage() {
  const { isEmployee } = useRole()
  const { t } = useI18n()
  const storesResource = useAsyncResource(storeService.list)
  const stores = storesResource.data ?? EMPTY_STORES

  const [chosenStoreId, setChosenStoreId] = useState('')
  const [numbersRefresh, setNumbersRefresh] = useState(0)
  const [latestOrder, setLatestOrder] = useState<OrderResponse | null>(null)
  const [qrOrderId, setQrOrderId] = useState<string | null>(null)
  const [actionError, setActionError] = useState<string | null>(null)
  const [busy, setBusy] = useState<{ orderId: string; target: OrderStatus } | null>(null)
  const [passwordOpen, setPasswordOpen] = useState(false)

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

  // Keep the board current while the page stays open, and refresh immediately
  // when the tab comes back instead of waiting for the next tick.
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
  const qrOrder = orders.find((order) => order.id === qrOrderId) ?? null

  async function handleAction(orderId: string, target: OrderStatus) {
    setBusy({ orderId, target })
    setActionError(null)
    try {
      const updated = await requestStatus(orderId, target)
      setLatestOrder((current) =>
        current && current.id === orderId ? { ...current, status: updated.status } : current,
      )
      reloadOrders()
      setNumbersRefresh((current) => current + 1)
    } catch (error) {
      setActionError(getErrorMessages(error).join(' '))
    } finally {
      setBusy(null)
    }
  }

  return (
    <div className="flex flex-col gap-4 sm:gap-6">
      <PageHeader
        title={t(isEmployee ? 'Order pad' : 'Orders')}
        description={
          isEmployee
            ? t('Tap a free number between 1 and 30 to take an order, then move it through the queue.')
            : t('Create an order, show its QR to the customer and move it through the queue.')
        }
        actions={
          isEmployee ? (
            <button
              type="button"
              className="btn btn-outline min-h-12 sm:min-h-0"
              onClick={() => setPasswordOpen(true)}
            >
              {t('Change password')}
            </button>
          ) : undefined
        }
      />

      <Alert messages={storesResource.error ? [storesResource.error] : null} />
      <Alert variant="error" messages={actionError ? [actionError] : null} />

      {!storesResource.loading && stores.length === 0 && (
        <Alert variant="info">
          <span>
            {isEmployee ? (
              t('You are not assigned to a store yet. Ask the owner to add you to one.')
            ) : (
              <>
                {t('Orders need a store.')}{' '}
                <Link to="/stores" className="link">
                  {t('Create a store')}
                </Link>{' '}
                {t('first.')}
              </>
            )}
          </span>
        </Alert>
      )}

      <div className="card bg-base-100 shadow-sm">
        <div className="card-body gap-4">
          <h2 className="card-title text-base">
            {t(isEmployee ? 'Take an order' : 'New order')}
          </h2>
          <CreateOrderForm
            stores={stores}
            storeId={storeId}
            onStoreChange={setChosenStoreId}
            onCreated={(order) => {
              setLatestOrder(order)
              reloadOrders()
            }}
            refreshKey={numbersRefresh}
          />
        </div>
      </div>

      {latestOrder && (
        <div className="flex flex-col gap-3">
          <h2 className="text-sm font-semibold uppercase tracking-wide text-base-content/60">
            {t('Just created')}
          </h2>
          <OrderResultCard
            order={latestOrder}
            busyAction={busy?.orderId === latestOrder.id ? busy.target : null}
            onAction={(target) => handleAction(latestOrder.id, target)}
          />
        </div>
      )}

      <div className="flex flex-col gap-3">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h2 className="text-sm font-semibold uppercase tracking-wide text-base-content/60">
            {selectedStore
              ? t('Orders at {store}', { store: selectedStore.name })
              : t('Orders')}
          </h2>
          <button
            type="button"
            className="btn btn-ghost btn-xs"
            onClick={reloadOrders}
            disabled={!storeId || ordersResource.loading}
          >
            {t('Refresh')}
          </button>
        </div>

        <Alert messages={ordersResource.error ? [ordersResource.error] : null} />

        {ordersResource.loading && orders.length === 0 ? (
          <TableSkeleton rows={5} />
        ) : orders.length === 0 ? (
          <EmptyState
            title={t('No orders for this store')}
            description={t(
              'Orders created here stay in this list for 24 hours, then the API deletes them.',
            )}
          />
        ) : (
          <>
            {/* Narrow screens: one card per order so the status buttons stay in view. */}
            <div className="flex flex-col gap-3 md:hidden">
              {orders.map((order) => (
                <div
                  key={order.id}
                  className="rounded-box border border-base-300 bg-base-100 p-4 shadow-sm"
                >
                  <div className="flex items-start justify-between gap-3">
                    <div className="min-w-0">
                      <span className="font-mono text-2xl font-bold tabular-nums">
                        #{order.orderNumber}
                      </span>
                      <div className="mt-1 flex flex-wrap gap-x-3 text-xs text-base-content/60">
                        <span className="truncate">{order.takenByName ?? '—'}</span>
                        <span>{new Date(order.createdAt).toLocaleTimeString()}</span>
                      </div>
                    </div>
                    <OrderStatusBadge status={order.status} />
                  </div>
                  <OrderActions
                    order={order}
                    busy={busy}
                    size="md"
                    className="mt-4 grid grid-cols-2 gap-2"
                    qrClassName="col-span-2"
                    onAction={handleAction}
                    onShowQr={setQrOrderId}
                  />
                </div>
              ))}
            </div>

            <div className="hidden overflow-x-auto rounded-box border border-base-300 md:block">
              <table className="table table-sm">
              <thead>
                <tr>
                  <th>{t('#')}</th>
                  <th>{t('Status')}</th>
                  <th>{t('Taken by')}</th>
                  <th>{t('Created')}</th>
                  <th className="text-right">{t('Actions')}</th>
                </tr>
              </thead>
              <tbody>
                {orders.map((order) => {
                  return (
                    <tr key={order.id}>
                      <td className="font-mono font-medium">{order.orderNumber}</td>
                      <td>
                        <OrderStatusBadge status={order.status} />
                      </td>
                      <td className="max-w-[10rem] truncate text-xs">
                        {order.takenByName ?? '—'}
                      </td>
                      <td className="whitespace-nowrap text-xs text-base-content/60">
                        {new Date(order.createdAt).toLocaleTimeString()}
                      </td>
                      <td>
                        <OrderActions
                          order={order}
                          busy={busy}
                          size="xs"
                          className="flex flex-wrap justify-end gap-2"
                          onAction={handleAction}
                          onShowQr={setQrOrderId}
                        />
                      </td>
                    </tr>
                  )
                })}
              </tbody>
              </table>
            </div>
          </>
        )}
      </div>

      {selectedStore && !isEmployee && (
        <StoreQrCard storeId={selectedStore.id} storeName={selectedStore.name} />
      )}

      <OrderQrModal order={qrOrder} onClose={() => setQrOrderId(null)} />

      {isEmployee && (
        <Modal
          open={passwordOpen}
          title={t('Change password')}
          onClose={() => setPasswordOpen(false)}
        >
          <ChangePasswordForm
            onSubmit={async (payload) =>
              localizeServerText((await userService.changePassword(payload)).message)
            }
          />
        </Modal>
      )}
    </div>
  )
}
