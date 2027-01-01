import { useCallback, useEffect, useState } from 'react'
import { useParams } from '@tanstack/react-router'
import { orderService } from '../services/orderService'
import { tenantService } from '../services/tenantService'
import { applyBranding } from '../services/branding'
import { useAsyncResource } from '../hooks/useAsyncResource'
import { useForcedLightTheme } from '../hooks/useForcedLightTheme'
import { useI18n } from '../i18n/i18nContext'
import type { PublicStoreOrder } from '../types/order'
import type { StoreBranding } from '../types/tenant'
import { Alert } from '../components/ui/Alert'

const EMPTY_ORDERS: PublicStoreOrder[] = []

/**
 * Public screen for the shop (TV or tablet above the counter). It shows the
 * live orders of one store as cards with no buttons: ready orders on top,
 * orders still being prepared below. It reloads every 3 seconds.
 */
export function ClientScreenPage() {
  const { storeId } = useParams({ from: '/screen/$storeId' })
  useForcedLightTheme()
  const { t } = useI18n()
  const [branding, setBranding] = useState<StoreBranding | null>(null)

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

  const loadOrders = useCallback(
    () => orderService.getPublicStoreOrders(storeId),
    [storeId],
  )
  const ordersResource = useAsyncResource(loadOrders, storeId)
  const orders = ordersResource.data ?? EMPTY_ORDERS
  const { reload: reloadOrders } = ordersResource

  useEffect(() => {
    const timer = window.setInterval(reloadOrders, 3000)
    const onVisible = () => {
      if (document.visibilityState === 'visible') reloadOrders()
    }

    document.addEventListener('visibilitychange', onVisible)

    return () => {
      window.clearInterval(timer)
      document.removeEventListener('visibilitychange', onVisible)
    }
  }, [reloadOrders])

  const readyOrders = orders.filter((order) => order.status === 'Ready')
  const preparingOrders = orders.filter((order) => order.status !== 'Ready')

  return (
    <div className="flex min-h-screen flex-col gap-8 bg-base-100 p-6 sm:p-10">
      <header className="flex items-center gap-4">
        {branding?.logoUrl && (
          <img
            src={branding.logoUrl}
            alt=""
            className="h-16 w-16 shrink-0 rounded-xl border border-base-300 bg-base-100 object-cover sm:h-20 sm:w-20"
          />
        )}
        <div className="min-w-0">
          {branding?.tenantName && (
            <p className="text-lg font-semibold uppercase tracking-wide text-base-content/60">
              {branding.tenantName}
            </p>
          )}
          <h1 className="text-4xl font-bold tracking-tight sm:text-5xl">
            {branding?.storeName ?? t('Orders')}
          </h1>
        </div>
      </header>

      <Alert messages={ordersResource.error ? [ordersResource.error] : null} />

      {ordersResource.loading && orders.length === 0 ? (
        <div className="grid flex-1 place-items-center">
          <span className="loading loading-spinner loading-lg" />
        </div>
      ) : orders.length === 0 ? (
        <div className="grid flex-1 place-items-center">
          <p className="text-3xl font-semibold text-base-content/60 sm:text-4xl">
            {t('No orders in progress right now.')}
          </p>
        </div>
      ) : (
        <>
          {readyOrders.length > 0 && (
            <section>
              <h2 className="text-2xl font-bold text-success sm:text-3xl">
                {t('Ready for pickup')}
              </h2>
              <div className="mt-4 grid gap-5 sm:grid-cols-2 xl:grid-cols-3">
                {readyOrders.map((order) => (
                  <article
                    key={order.orderNumber}
                    className="rounded-box border-4 border-success bg-success/10 p-6 shadow-sm"
                  >
                    <span className="block text-center font-mono text-7xl font-black leading-none tabular-nums text-success sm:text-8xl">
                      #{order.orderNumber}
                    </span>
                  </article>
                ))}
              </div>
            </section>
          )}

          {preparingOrders.length > 0 && (
            <section>
              <h2 className="text-xl font-bold text-base-content/70 sm:text-2xl">
                {t('Orders being prepared')}
              </h2>
              <div className="mt-4 grid gap-4 sm:grid-cols-3 xl:grid-cols-4">
                {preparingOrders.map((order) => (
                  <article
                    key={order.orderNumber}
                    className="rounded-box border-2 border-info/50 bg-base-200 p-5 shadow-sm"
                  >
                    <span className="block text-center font-mono text-5xl font-bold leading-none tabular-nums sm:text-6xl">
                      #{order.orderNumber}
                    </span>
                  </article>
                ))}
              </div>
            </section>
          )}
        </>
      )}
    </div>
  )
}
