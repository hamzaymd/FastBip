import { useCallback, useState } from 'react'
import { tenantService } from '../../services/tenantService'
import { useAsyncResource } from '../../hooks/useAsyncResource'
import { useI18n } from '../../i18n/i18nContext'
import type { StoreResponse } from '../../types/store'
import type { TenantResponse } from '../../types/tenant'
import { Alert } from '../ui/Alert'
import { Modal } from '../ui/Modal'
import { TextSkeleton } from '../ui/Skeletons'
import { StoreEmployeesModal } from '../stores/StoreEmployeesModal'

const EMPTY_STORES: StoreResponse[] = []

interface TenantStoresModalProps {
  tenant: TenantResponse | null
  onClose: () => void
}

/**
 * Lists the stores of one workspace so an administrator can open the
 * Employees modal of a store and assign a user to it.
 */
export function TenantStoresModal({ tenant, onClose }: TenantStoresModalProps) {
  const { t } = useI18n()
  const tenantId = tenant?.id ?? ''

  const loadStores = useCallback(
    () => (tenantId ? tenantService.listStores(tenantId) : Promise.resolve(EMPTY_STORES)),
    [tenantId],
  )
  const storesResource = useAsyncResource(loadStores, tenantId)
  const stores = storesResource.data ?? EMPTY_STORES

  const [employeesStore, setEmployeesStore] = useState<StoreResponse | null>(null)

  return (
    <>
      <Modal
        open={tenant !== null}
        title={tenant ? t('Stores for {tenant}', { tenant: tenant.name }) : t('Stores')}
        onClose={onClose}
      >
        <div className="flex flex-col gap-3">
          <Alert messages={storesResource.error ? [storesResource.error] : null} />

          <p className="text-xs text-base-content/60">
            {t('Use Employees to assign a user to a store. Staff only see the stores they are assigned to.')}
          </p>

          {storesResource.loading && stores.length === 0 && <TextSkeleton lines={2} />}

          {!storesResource.loading && stores.length === 0 && (
            <p className="text-sm text-base-content/70">{t('No stores in this workspace yet.')}</p>
          )}

          {stores.length > 0 && (
            <ul className="flex flex-col gap-1">
              {stores.map((store) => (
                <li
                  key={store.id}
                  className="flex items-center justify-between gap-2 rounded-lg bg-base-200 px-3 py-2"
                >
                  <div className="min-w-0">
                    <p className="truncate text-sm font-medium">{store.name}</p>
                    <p className="truncate font-mono text-[11px] text-base-content/50">{store.id}</p>
                  </div>
                  <button
                    type="button"
                    className="btn btn-sm"
                    onClick={() => setEmployeesStore(store)}
                  >
                    {t('Employees')}
                  </button>
                </li>
              ))}
            </ul>
          )}
        </div>
      </Modal>

      <StoreEmployeesModal
        key={employeesStore?.id ?? 'none'}
        store={employeesStore}
        onClose={() => setEmployeesStore(null)}
      />
    </>
  )
}
