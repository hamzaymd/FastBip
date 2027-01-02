import { useCallback, useEffect, useState } from 'react'
import { Link } from '@tanstack/react-router'
import { getErrorMessages } from '../services/apiClient'
import { orderService } from '../services/orderService'
import { storeService } from '../services/storeService'
import { userService } from '../services/userService'
import { localizeServerText } from '../i18n/messages'
import { useAsyncResource } from '../hooks/useAsyncResource'
import { useStoreEvents } from '../hooks/useStoreEvents'
import { useRole } from '../hooks/useRole'
import { useI18n } from '../i18n/i18nContext'
import type { OrderListItem, OrderResponse, OrderStatus } from '../types/order'
import type { StoreResponse } from '../types/store'
import { Alert } from '../components/ui/Alert'
import { CreateOrderForm } from '../components/orders/CreateOrderForm'
import { EmptyState } from '../components/ui/EmptyState'
import { OrderQrModal } from '../components/orders/OrderQrModal'
import { OrderResultCard } from '../components/orders/OrderResultCard'
import { NextStatusButton } from '../components/orders/NextStatusButton'
import { OrderStatusBadge } from '../components/orders/OrderStatusBadge'
import { OrderTimer } from '../components/orders/OrderTimer'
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
  reminderBusyId: string | null
  size: 'xs' | 'sm' | 'md'
  className?: string
  qrClassName?: string
  onAction: (orderId: string, target: OrderStatus) => void
  onReminder: (orderId: string) => void
  onShowQr: (orderId: string) => void
}

function OrderActions({
  order,
  busy,
  reminderBusyId,
  size,
  className,
  qrClassName,
  onAction,
  onReminder,
  onShowQr,
}: OrderActionsProps) {
  const { t } = useI18n()

  return (
    <div className={className ?? 'flex flex-wrap gap-2'}>
      {order.status === 'Ready' && (
        <button
          type="button"
          className={`btn btn-${size} btn-outline font-semibold`}
          onClick={() => onReminder(order.id)}
          disabled={busy !== null || reminderBusyId === order.id}
        >
          {reminderBusyId === order.id ? (
            <span className={`loading loading-spinner loading-${size}`} />
          ) : (
            t('Send reminder')
          )}
        </button>
      )}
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

/** Only Pending and Preparing orders can move to Ready. */
function canMarkReady(order: OrderListItem): boolean {
  return order.status === 'Pending' || order.status === 'Preparing'
}

/** The page lists only orders still in use; done and cancelled rows are hidden. */
function isActiveOrder(order: OrderListItem): boolean {
  return order.status === 'Pending' || order.status === 'Preparing' || order.status === 'Ready'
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
  const [selectedIds, setSelectedIds] = useState<Set<string>>(() => new Set())
  const [bulkBusy, setBulkBusy] = useState(false)
  const [bulkMessage, setBulkMessage] = useState<{
    variant: 'success' | 'warning'
    text: string
  } | null>(null)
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
  const activeOrders = orders.filter(isActiveOrder)
  const { reload: reloadOrders } = ordersResource

  // Real-time: another employee created an order or changed a status at this store.
  const handleStoreEvent = useCallback(() => {
    reloadOrders()
    setNumbersRefresh((current) => current + 1)
  }, [reloadOrders])

  useStoreEvents(storeId, handleStoreEvent)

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
  const qrOrder = activeOrders.find((order) => order.id === qrOrderId) ?? null
  const activeLatestOrder =
    latestOrder &&
    (latestOrder.status === 'Pending' ||
      latestOrder.status === 'Preparing' ||
      latestOrder.status === 'Ready')
      ? latestOrder
      : null

  // Ids of orders that are no longer Pending/Preparing (collected, cancelled,
  // or from another store) are ignored, so a selection can never go stale.
  const selectableOrders = orders.filter(canMarkReady)
  const selectedOrders = selectableOrders.filter((order) => selectedIds.has(order.id))

  function toggleSelected(orderId: string) {
    setSelectedIds((current) => {
      const next = new Set(current)
      if (next.has(orderId)) next.delete(orderId)
      else next.add(orderId)
      return next
    })
  }

  async function handleMarkReadyBulk() {
    const ids = selectedOrders.map((order) => order.id)
    if (ids.length === 0) return

    setBulkBusy(true)
    setBulkMessage(null)
    setActionError(null)
    try {
      const results = await orderService.markManyReady(ids)
      const failed = results.filter((result) => !result.ok)
      const ready = results.length - failed.length

      if (failed.length === 0) {
        setBulkMessage({
          variant: 'success',
          text: t('{count} order(s) marked ready.', { count: ready }),
        })
      } else {
        const details = failed
          .map((result) => localizeServerText(result.error ?? ''))
          .filter(Boolean)
          .join(' ')
        setBulkMessage({
          variant: 'warning',
          text: t('{ready} marked ready, {failed} failed. {details}', {
            ready,
            failed: failed.length,
            details,
          }),
        })
      }

      setSelectedIds(new Set())
      reloadOrders()
      setNumbersRefresh((current) => current + 1)
    } catch (error) {
      setActionError(getErrorMessages(error).join(' '))
    } finally {
      setBulkBusy(false)
    }
  }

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
    setSelectedIds((current) => {
      if (!current.has(orderId)) return current
      const next = new Set(current)
      next.delete(orderId)
      return next
    })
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
            ? t('Tap a free number between 101 and 130 to take an order, then move it through the queue.')
            : t('Create an order, show its QR to the customer and move it through the queue.')
        }
        actions={
          <>
            <Link to="/kitchen" className="btn btn-outline min-h-12 sm:min-h-0">
              {t('Kitchen screen')}
            </Link>
            {isEmployee && (
              <button
                type="button"
                className="btn btn-outline min-h-12 sm:min-h-0"
                onClick={() => setPasswordOpen(true)}
              >
                {t('Change password')}
              </button>
            )}
          </>
        }
      />

      <Alert messages={storesResource.error ? [storesResource.error] : null} />
      <Alert variant="error" messages={actionError ? [actionError] : null} />
      {bulkMessage && <Alert variant={bulkMessage.variant} messages={[bulkMessage.text]} />}
      {reminderMessage && (
        <Alert variant={reminderMessage.variant} messages={[reminderMessage.text]} />
      )}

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
            onStoreChange={(nextStoreId) => {
              setChosenStoreId(nextStoreId)
              setSelectedIds(new Set())
              setBulkMessage(null)
              setReminderMessage(null)
            }}
            onCreated={(order) => {
              setLatestOrder(order)
              reloadOrders()
            }}
            refreshKey={numbersRefresh}
          />
        </div>
      </div>

      {activeLatestOrder && (
        <div className="flex flex-col gap-3">
          <h2 className="text-sm font-semibold uppercase tracking-wide text-base-content/60">
            {t('Just created')}
          </h2>
          <OrderResultCard
            order={activeLatestOrder}
            busyAction={busy?.orderId === activeLatestOrder.id ? busy.target : null}
            onAction={(target) => handleAction(activeLatestOrder.id, target)}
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

        {selectableOrders.length > 0 && (
          <div className="flex flex-wrap items-center justify-between gap-2 rounded-box border border-base-300 bg-base-100 p-3 shadow-sm">
            <span className="text-sm text-base-content/70">
              {selectedOrders.length > 0
                ? t('{count} order(s) selected.', { count: selectedOrders.length })
                : t('Select Pending or Preparing orders to mark them ready together.')}
            </span>
            {selectedOrders.length > 0 && (
              <div className="flex flex-wrap items-center gap-2">
                <button
                  type="button"
                  className="btn btn-sm btn-ghost"
                  onClick={() => setSelectedIds(new Set())}
                  disabled={bulkBusy}
                >
                  {t('Clear')}
                </button>
                <button
                  type="button"
                  className="btn btn-sm btn-success min-h-10"
                  onClick={handleMarkReadyBulk}
                  disabled={bulkBusy}
                >
                  {bulkBusy ? (
                    <span className="loading loading-spinner loading-sm" />
                  ) : (
                    t('Mark {count} ready', { count: selectedOrders.length })
                  )}
                </button>
              </div>
            )}
          </div>
        )}

        {ordersResource.loading && activeOrders.length === 0 ? (
          <TableSkeleton rows={5} />
        ) : activeOrders.length === 0 ? (
          <EmptyState
            title={t('No active orders for this store')}
            description={t(
              'Only orders still in use are shown. Completed and cancelled orders leave the list right away.',
            )}
          />
        ) : (
          <>
            {/* Narrow screens: one card per order so the status buttons stay in view. */}
            <div className="flex flex-col gap-3 md:hidden">
              {activeOrders.map((order) => (
                <div
                  key={order.id}
                  className="rounded-box border border-base-300 bg-base-100 p-4 shadow-sm"
                >
                  <div className="flex items-start justify-between gap-3">
                    <div className="flex min-w-0 items-start gap-3">
                      {canMarkReady(order) && (
                        <input
                          type="checkbox"
                          className="checkbox checkbox-primary mt-1"
                          checked={selectedIds.has(order.id)}
                          onChange={() => toggleSelected(order.id)}
                          aria-label={t('Select order #{number}', {
                            number: order.orderNumber,
                          })}
                        />
                      )}
                      <div className="min-w-0">
                        <span className="font-mono text-2xl font-bold tabular-nums">
                          {order.orderNumber}
                        </span>
                        <div className="mt-1 flex flex-wrap items-center gap-x-3 text-xs text-base-content/60">
                          <span className="truncate">{order.takenByName ?? '—'}</span>
                          <span>{new Date(order.createdAt).toLocaleTimeString()}</span>
                          <OrderTimer
                            status={order.status}
                            createdAt={order.createdAt}
                            readyAt={order.readyAt}
                            size="md"
                          />
                        </div>
                      </div>
                    </div>
                    <OrderStatusBadge status={order.status} />
                  </div>
                  {/* One big next-step button; cancel, the direct "mark ready"
                      jump and QR stay small and quiet below it. */}
                  <NextStatusButton
                    status={order.status}
                    busy={busy?.orderId === order.id ? busy.target : null}
                    disabled={busy !== null}
                    size="lg"
                    className="mt-4"
                    onAction={(target) => handleAction(order.id, target)}
                  />
                  <div className="mt-3 flex flex-wrap items-center justify-end gap-2">
                    {actionsForStatus(order.status)
                      .filter((action) => !action.primary)
                      .map((action) => (
                        <button
                          key={action.target}
                          type="button"
                          className={`btn btn-sm btn-ghost ${
                            action.target === 'Cancelled' ? 'text-error' : ''
                          }`}
                          onClick={() => handleAction(order.id, action.target)}
                          disabled={busy !== null}
                        >
                          {busy?.orderId === order.id && busy.target === action.target ? (
                            <span className="loading loading-spinner loading-xs" />
                          ) : (
                            t(action.label)
                          )}
                        </button>
                      ))}
                    {order.status === 'Ready' && (
                      <button
                        type="button"
                        className="btn btn-sm btn-outline"
                        onClick={() => void handleReminder(order.id)}
                        disabled={busy !== null || reminderBusyId === order.id}
                      >
                        {reminderBusyId === order.id ? (
                          <span className="loading loading-spinner loading-xs" />
                        ) : (
                          t('Send reminder')
                        )}
                      </button>
                    )}
                    <button
                      type="button"
                      className="btn btn-sm btn-ghost"
                      onClick={() => setQrOrderId(order.id)}
                      disabled={busy !== null}
                    >
                      {t('QR')}
                    </button>
                  </div>
                </div>
              ))}
            </div>

            <div className="hidden overflow-x-auto rounded-box border border-base-300 md:block">
              <table className="table table-sm">
              <thead>
                <tr>
                  <th className="w-8" />
                  <th>{t('#')}</th>
                  <th>{t('Status')}</th>
                  <th>{t('Taken by')}</th>
                  <th>{t('Created')}</th>
                  <th className="text-right">{t('Actions')}</th>
                </tr>
              </thead>
              <tbody>
                {activeOrders.map((order) => {
                  return (
                    <tr key={order.id}>
                      <td>
                        {canMarkReady(order) && (
                          <input
                            type="checkbox"
                            className="checkbox checkbox-primary checkbox-sm"
                            checked={selectedIds.has(order.id)}
                            onChange={() => toggleSelected(order.id)}
                            aria-label={t('Select order #{number}', {
                              number: order.orderNumber,
                            })}
                          />
                        )}
                      </td>
                      <td className="font-mono font-medium">
                        {order.orderNumber}
                      </td>
                      <td>
                        <OrderStatusBadge status={order.status} />
                      </td>
                      <td className="max-w-[10rem] truncate text-xs">
                        {order.takenByName ?? '—'}
                      </td>
                      <td className="whitespace-nowrap text-xs text-base-content/60">
                        <div className="flex items-center gap-2">
                          <span>{new Date(order.createdAt).toLocaleTimeString()}</span>
                          <OrderTimer
                            status={order.status}
                            createdAt={order.createdAt}
                            readyAt={order.readyAt}
                            size="sm"
                          />
                        </div>
                      </td>
                      <td>
                        <OrderActions
                          order={order}
                          busy={busy}
                          reminderBusyId={reminderBusyId}
                          size="xs"
                          className="flex flex-wrap justify-end gap-2"
                          onAction={handleAction}
                          onReminder={handleReminder}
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

      {selectedStore && (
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
