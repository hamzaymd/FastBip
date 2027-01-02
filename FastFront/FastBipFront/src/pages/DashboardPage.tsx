import { useCallback, useEffect } from 'react'
import { Link } from '@tanstack/react-router'
import { dashboardService } from '../services/dashboardService'
import { tenantService } from '../services/tenantService'
import { useAsyncResource } from '../hooks/useAsyncResource'
import { useAuth } from '../hooks/useAuth'
import { useI18n } from '../i18n/i18nContext'
import { useRole } from '../hooks/useRole'
import { Alert } from '../components/ui/Alert'
import { EmptyState } from '../components/ui/EmptyState'
import { PageHeader } from '../components/ui/PageHeader'
import { StatCard } from '../components/ui/StatCard'
import { CardSkeleton, StatGridSkeleton } from '../components/ui/Skeletons'
import { OrderStatusBadge } from '../components/orders/OrderStatusBadge'
import { DEMO_MODE } from '../config/demo'
import type { OrderStatus } from '../types/order'

/** Matches the badge colours used on the order board. */
const STATUS_BAR: Record<OrderStatus, string> = {
  Pending: 'bg-warning',
  Preparing: 'bg-info',
  Ready: 'bg-success',
  Completed: 'bg-base-content/30',
  Cancelled: 'bg-error',
}

const STATUS_LABEL: Record<OrderStatus, string> = {
  Pending: 'Pending',
  Preparing: 'Preparing',
  Ready: 'Ready',
  Completed: 'Completed',
  Cancelled: 'Cancelled',
}

function minutesLabel(value: number | null): string {
  if (value === null) return '—'

  const rounded = Math.round(value)
  if (rounded < 60) return `${rounded} min`

  const hours = Math.floor(rounded / 60)
  const minutes = rounded % 60
  return minutes === 0 ? `${hours} h` : `${hours} h ${minutes} min`
}

/** The API returns UTC; show the axis in the viewer's own time zone. */
function hourLabel(iso: string): string {
  return new Date(iso).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })
}

function waitingLabel(iso: string, t: (key: string) => string): string {
  const minutes = Math.max(0, Math.round((Date.now() - new Date(iso).getTime()) / 60_000))
  if (minutes < 1) return t('just now')
  if (minutes < 60) return `${minutes} min`

  const hours = Math.floor(minutes / 60)
  return `${hours} h ${minutes % 60} min`
}

export function DashboardPage() {
  const { user } = useAuth()
  const { t } = useI18n()
  const { isEmployee, isClient, isAdmin, label } = useRole()

  // Staff cannot read the workspace, so only owners and admins ask for it.
  const loadTenant = useCallback(
    () => (isClient || isAdmin ? tenantService.mine() : Promise.resolve(null)),
    [isClient, isAdmin],
  )

  const tenantResource = useAsyncResource(loadTenant)
  const dashboardResource = useAsyncResource(dashboardService.summary)
  const { reload } = dashboardResource

  // Keep the board live while it stays open, like the order page.
  useEffect(() => {
    const timer = window.setInterval(reload, 20_000)
    return () => window.clearInterval(timer)
  }, [reload])

  const tenant = tenantResource.data
  const summary = dashboardResource.data
  const errors = [dashboardResource.error, tenantResource.error].filter(
    (message): message is string => Boolean(message),
  )

  const statusTotal = summary
    ? summary.byStatus.reduce((total, slice) => total + slice.count, 0)
    : 0
  const maxHour = summary
    ? Math.max(1, ...summary.byHour.map((bucket) => bucket.count))
    : 1
  const cancellationRate =
    summary && summary.ordersInWindow > 0
      ? Math.round((summary.cancelledInWindow / summary.ordersInWindow) * 100)
      : 0

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title={user?.username ? t('Welcome, {name}', { name: user.username }) : t('Welcome')}
        description={
          isEmployee
            ? t('Your shift at a glance: what is waiting, what is ready, how fast the queue moves.')
            : t('Live service overview across every store in your workspace.')
        }
      />

      <Alert messages={errors} />

      {!summary && dashboardResource.loading && (
        <>
          <StatGridSkeleton />
          <div className="grid gap-4 lg:grid-cols-3">
            <CardSkeleton className="h-72 lg:col-span-2" lines={4} />
            <CardSkeleton className="h-72" lines={4} />
          </div>
        </>
      )}

      {summary && (
        <>
          {/* ── Headline KPIs ─────────────────────────────────────── */}
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-6">
            <StatCard
              label={t('Orders · {hours}h', { hours: summary.windowHours })}
              value={String(summary.ordersInWindow)}
              hint={t(summary.scope)}
            />
            <StatCard
              label={t('Open now')}
              value={String(summary.openNow)}
              hint={
                summary.oldestOpenMinutes !== null
                  ? t('Oldest #{number} · {time}', {
                      number: summary.oldestOpenOrderNumber ?? '',
                      time: minutesLabel(summary.oldestOpenMinutes),
                    })
                  : t('Queue is clear')
              }
            />
            <StatCard
              label={t('Ready for pickup')}
              value={String(summary.readyNow)}
              hint={
                summary.readyNow === 0
                  ? t('Nothing waiting on the counter')
                  : t('Waiting for the customer')
              }
            />
            <StatCard
              label={t('Completed')}
              value={String(summary.completedInWindow)}
              hint={t('Last {hours} hours', { hours: summary.windowHours })}
            />
            <StatCard
              label={t('Avg prep time')}
              value={minutesLabel(summary.averagePrepMinutes)}
              hint={
                summary.averageWaitMinutes !== null
                  ? t('{time} average wait now', { time: minutesLabel(summary.averageWaitMinutes) })
                  : t('Order created → ready')
              }
            />
            <StatCard
              label={t('Cancelled')}
              value={String(summary.cancelledInWindow)}
              hint={
                summary.cancelledInWindow === 0
                  ? t('No cancellations')
                  : t('{percent}% of orders', { percent: cancellationRate })
              }
            />
          </div>

          {/* ── Volume + status mix ───────────────────────────────── */}
          <div className="grid gap-4 lg:grid-cols-3">
            <div className="card bg-base-100 shadow-sm lg:col-span-2">
              <div className="card-body gap-4">
                <div className="flex flex-wrap items-baseline justify-between gap-2">
                  <h2 className="card-title text-base">{t('Orders per hour')}</h2>
                  <span className="text-xs text-base-content/60">{t('Last 12 hours')}</span>
                </div>

                <div className="flex h-44 items-end gap-1" role="img" aria-label={t('Orders per hour')}>
                  {summary.byHour.map((bucket, index) => (
                    <div key={bucket.hourStart} className="flex h-full flex-1 flex-col items-center gap-1">
                      <div className="flex w-full flex-1 items-end">
                        <div
                          className="w-full rounded-t bg-primary/80"
                          style={{ height: `${bucket.count === 0 ? 0 : Math.max(6, (bucket.count / maxHour) * 100)}%` }}
                          title={`${hourLabel(bucket.hourStart)} · ${bucket.count} order(s)`}
                        />
                      </div>
                      <span className="text-[10px] text-base-content/60">
                        {index % 2 === 0 ? hourLabel(bucket.hourStart) : ''}
                      </span>
                    </div>
                  ))}
                </div>

                <p className="text-xs text-base-content/60">
                  {t(
                    'Current hour highlighted by the last bar. Orders disappear after {hours}h, so this is the full history.',
                    { hours: summary.windowHours },
                  )}
                </p>
              </div>
            </div>

            <div className="card bg-base-100 shadow-sm">
              <div className="card-body gap-4">
                <h2 className="card-title text-base">{t('Status mix')}</h2>

                <div className="flex h-3 overflow-hidden rounded-full bg-base-200">
                  {summary.byStatus
                    .filter((slice) => slice.count > 0)
                    .map((slice) => (
                      <div
                        key={slice.status}
                        className={STATUS_BAR[slice.status]}
                        style={{ width: `${(slice.count / Math.max(1, statusTotal)) * 100}%` }}
                        title={`${t(STATUS_LABEL[slice.status])} · ${slice.count}`}
                      />
                    ))}
                </div>

                <ul className="grid grid-cols-1 gap-2 text-sm">
                  {summary.byStatus.map((slice) => (
                    <li key={slice.status} className="flex items-center justify-between gap-2">
                      <span className="flex items-center gap-2">
                        <span className={`h-2 w-2 rounded-full ${STATUS_BAR[slice.status]}`} />
                        {t(STATUS_LABEL[slice.status])}
                      </span>
                      <span className="font-mono text-xs">{slice.count}</span>
                    </li>
                  ))}
                </ul>

                <p className="text-xs text-base-content/60">
                  {t('{count} order(s) in the last {hours} hours.', {
                    count: statusTotal,
                    hours: summary.windowHours,
                  })}
                </p>
              </div>
            </div>
          </div>

          {/* ── Live queue + workspace ────────────────────────────── */}
          <div className="grid gap-4 lg:grid-cols-3">
            <div className="card bg-base-100 shadow-sm lg:col-span-2">
              <div className="card-body gap-3">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <h2 className="card-title text-base">{t('Live queue')}</h2>
                  <Link to="/orders" className="btn btn-sm btn-primary">
                    {t('Open order pad')}
                  </Link>
                </div>

                {summary.activeOrders.length === 0 ? (
                  <EmptyState
                    title={t('Nothing in the queue')}
                    description={t('New orders show up here within a few seconds.')}
                  />
                ) : (
                  <div className="overflow-x-auto rounded-box border border-base-300">
                    <table className="table table-sm">
                      <thead>
                        <tr>
                          <th>{t('#')}</th>
                          <th>{t('Store')}</th>
                          <th>{t('Status')}</th>
                          <th>{t('Taken by')}</th>
                          <th>{t('Waiting')}</th>
                        </tr>
                      </thead>
                      <tbody>
                        {summary.activeOrders.map((order) => (
                          <tr key={order.id}>
                            <td className="font-mono font-medium">
                              {order.orderNumber}
                            </td>
                            <td className="text-xs">{order.storeName}</td>
                            <td>
                              <OrderStatusBadge status={order.status} />
                            </td>
                            <td className="max-w-[9rem] truncate text-xs">
                              {order.takenByName ?? '—'}
                            </td>
                            <td className="whitespace-nowrap text-xs text-base-content/60">
                              {waitingLabel(order.createdAt, t)}
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                )}
              </div>
            </div>

            {isEmployee ? (
              <div className="card bg-base-100 shadow-sm">
                <div className="card-body gap-2">
                  <h2 className="card-title text-base">{t('Your account')}</h2>
                  <p className="text-sm text-base-content/70">
                    {t('Role: {role} · {email}', {
                      role: t(label),
                      email: user?.email || t('No email on this session'),
                    })}
                  </p>
                  <p className="text-sm text-base-content/70">
                    {t('{count} store(s) assigned · {count2} staff on the team', {
                      count: summary.stores.length,
                      count2: summary.assignedStaff,
                    })}
                  </p>
                  <div>
                    <Link to="/profile" className="btn btn-ghost btn-sm">
                      {t('Profile settings')}
                    </Link>
                  </div>
                </div>
              </div>
            ) : (
              <div className="card bg-base-100 shadow-sm">
                <div className="card-body gap-3">
                  <h2 className="card-title text-base">{t('Workspace')}</h2>

                  <div className="flex flex-col gap-2 text-sm">
                    <div className="flex items-center justify-between gap-2">
                      <span className="text-base-content/70">{t('Plan')}</span>
                      <span className="badge badge-outline">{tenant?.plan ?? '…'}</span>
                    </div>
                    <div className="flex items-center justify-between gap-2">
                      <span className="text-base-content/70">{t('Status')}</span>
                      <span className="text-xs font-medium">
                        {tenant?.status ?? (tenantResource.loading ? '…' : t('Not set up'))}
                      </span>
                    </div>
                    <div className="flex items-center justify-between gap-2">
                      <span className="text-base-content/70">{t('Stores')}</span>
                      <span className="text-xs font-medium">
                        {tenant?.storeCount ?? summary.stores.length}
                        {tenant?.storeLimit ? ` / ${tenant.storeLimit}` : ''}
                      </span>
                    </div>
                    <div className="flex items-center justify-between gap-2">
                      <span className="text-base-content/70">{t('Staff assigned')}</span>
                      <span className="text-xs font-medium">{summary.assignedStaff}</span>
                    </div>
                    {tenant?.trialEndsAt && (
                      <div className="flex items-center justify-between gap-2">
                        <span className="text-base-content/70">{t('Trial ends')}</span>
                        <span className="text-xs font-medium">
                          {new Date(tenant.trialEndsAt).toLocaleDateString()}
                        </span>
                      </div>
                    )}
                  </div>

                  <div className="flex flex-wrap gap-2">
                    <Link to="/stores" className="btn btn-sm">
                      {t('Business')}
                    </Link>
                    {!tenant && !tenantResource.loading && !DEMO_MODE && (
                      <Link to="/stores" className="btn btn-sm btn-primary">
                        {t('Create my business')}
                      </Link>
                    )}
                  </div>
                </div>
              </div>
            )}
          </div>

          {/* ── Per-store performance ─────────────────────────────── */}
          <div className="card bg-base-100 shadow-sm">
            <div className="card-body gap-3">
              <h2 className="card-title text-base">{t('Store performance')}</h2>

              <div className="overflow-x-auto rounded-box border border-base-300">
                <table className="table table-sm">
                  <thead>
                    <tr>
                      <th>{t('Store')}</th>
                      <th className="text-right">{t('Orders')}</th>
                      <th className="text-right">{t('Open')}</th>
                      <th className="text-right">{t('Ready')}</th>
                      <th className="text-right">{t('Completed')}</th>
                      <th className="text-right">{t('Cancelled')}</th>
                      <th className="text-right">{t('Avg prep')}</th>
                      <th className="text-right">{t('Staff')}</th>
                    </tr>
                  </thead>
                  <tbody>
                    {summary.stores.map((store) => (
                      <tr key={store.storeId}>
                        <td className="max-w-[14rem] truncate font-medium">{store.name}</td>
                        <td className="text-right font-mono">{store.ordersInWindow}</td>
                        <td className="text-right font-mono">{store.open}</td>
                        <td className="text-right font-mono">{store.ready}</td>
                        <td className="text-right font-mono">{store.completed}</td>
                        <td className="text-right font-mono">{store.cancelled}</td>
                        <td className="text-right text-xs">{minutesLabel(store.averagePrepMinutes)}</td>
                        <td className="text-right font-mono">{store.assignedStaff}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          </div>
        </>
      )}

      {/* ── Shortcuts ────────────────────────────────────────────── */}
      <div className="card bg-base-100 shadow-sm">
        <div className="card-body gap-3">
          <h2 className="card-title text-base">{t('Shortcuts')}</h2>
          <div className="flex flex-wrap gap-2">
            <Link to="/orders" className="btn btn-sm">
              {t('Order pad')}
            </Link>
            {!isEmployee && (
              <Link to="/stores" className="btn btn-sm">
                {t('Business')}
              </Link>
            )}
            <Link to="/profile" className="btn btn-sm">
              {t('Profile settings')}
            </Link>
            {user?.isAdmin && (
              <Link to="/admin/users" className="btn btn-sm">
                {t('Admin: users')}
              </Link>
            )}
          </div>
        </div>
      </div>
    </div>
  )
}
