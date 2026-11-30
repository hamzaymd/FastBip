import { useState } from 'react'
import { Link } from '@tanstack/react-router'
import { getErrorMessages } from '../services/apiClient'
import { storeService } from '../services/storeService'
import { tenantService } from '../services/tenantService'
import { useAsyncResource } from '../hooks/useAsyncResource'
import { useAuth } from '../hooks/useAuth'
import type { StoreResponse } from '../types/store'
import { Alert } from '../components/ui/Alert'
import { ConfirmDialog } from '../components/ui/ConfirmDialog'
import { EmptyState } from '../components/ui/EmptyState'
import { Modal } from '../components/ui/Modal'
import { NameForm } from '../components/forms/NameForm'
import { PageHeader } from '../components/ui/PageHeader'
import { StoreEmployeesModal } from '../components/stores/StoreEmployeesModal'

const EMPTY_STORES: StoreResponse[] = []

export function StoresPage() {
  const storesResource = useAsyncResource(storeService.list)
  const tenantResource = useAsyncResource(tenantService.mine)
  const { user } = useAuth()

  const stores = storesResource.data ?? EMPTY_STORES
  const hasTenant = tenantResource.data !== null
  // Only the boss (Client) or a platform admin manages stores and staff.
  const canManage = Boolean(user?.isAdmin) || Boolean(user?.roles.includes('Client'))

  const [createOpen, setCreateOpen] = useState(false)
  const [employeesStore, setEmployeesStore] = useState<StoreResponse | null>(null)
  const [pendingDelete, setPendingDelete] = useState<StoreResponse | null>(null)
  const [deleteBusy, setDeleteBusy] = useState(false)
  const [deleteError, setDeleteError] = useState<string | null>(null)

  async function handleDelete() {
    if (!pendingDelete) return
    setDeleteBusy(true)
    setDeleteError(null)
    try {
      await storeService.remove(pendingDelete.id)
      setPendingDelete(null)
      storesResource.reload()
    } catch (error) {
      setDeleteError(getErrorMessages(error).join(' '))
    } finally {
      setDeleteBusy(false)
    }
  }

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Stores"
        description="Stores that belong to your business."
        actions={
          canManage ? (
            <button
              type="button"
              className="btn btn-primary btn-sm"
              onClick={() => setCreateOpen(true)}
            >
              New store
            </button>
          ) : undefined
        }
      />

      <Alert messages={storesResource.error ? [storesResource.error] : null} />

      {!tenantResource.loading && !hasTenant && (
        <Alert variant="info">
          <span>
            Stores belong to a business. <Link to="/tenant" className="link">Create your business</Link>{' '}
            before adding stores.
          </span>
        </Alert>
      )}

      {storesResource.loading && stores.length === 0 && (
        <span className="loading loading-spinner loading-md" />
      )}

      {!storesResource.loading && stores.length === 0 && (
        <EmptyState
          title="No stores yet"
          description="Create your first store to start using FastBip."
          action={
            canManage ? (
              <button
                type="button"
                className="btn btn-primary btn-sm"
                onClick={() => setCreateOpen(true)}
              >
                Create store
              </button>
            ) : undefined
          }
        />
      )}

      {stores.length > 0 && (
        <div className="overflow-x-auto rounded-box border border-base-300 bg-base-100">
          <table className="table">
            <thead>
              <tr>
                <th>Name</th>
                <th>Store ID</th>
                {canManage && <th className="text-right">Actions</th>}
              </tr>
            </thead>
            <tbody>
              {stores.map((store) => (
                <tr key={store.id}>
                  <td className="font-medium">{store.name}</td>
                  <td>
                    <code className="text-xs text-base-content/60">{store.id}</code>
                  </td>
                  {canManage && (
                    <td className="text-right">
                      <div className="flex justify-end gap-2">
                        <button
                          type="button"
                          className="btn btn-ghost btn-xs"
                          onClick={() => setEmployeesStore(store)}
                        >
                          Employees
                        </button>
                        <button
                          type="button"
                          className="btn btn-error btn-outline btn-xs"
                          onClick={() => {
                            setDeleteError(null)
                            setPendingDelete(store)
                          }}
                        >
                          Delete
                        </button>
                      </div>
                    </td>
                  )}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <Modal open={createOpen} title="New store" onClose={() => setCreateOpen(false)}>
        <NameForm
          idPrefix="create-store"
          label="Store name"
          submitLabel="Create store"
          onSubmit={async (name) => {
            await storeService.create({ name })
            setCreateOpen(false)
            storesResource.reload()
          }}
          onCancel={() => setCreateOpen(false)}
        />
      </Modal>

      <StoreEmployeesModal store={employeesStore} onClose={() => setEmployeesStore(null)} />

      <ConfirmDialog
        open={pendingDelete !== null}
        title="Delete store"
        description={
          pendingDelete
            ? `Delete "${pendingDelete.name}"? This cannot be undone.`
            : 'Delete this store?'
        }
        confirmLabel="Delete"
        busy={deleteBusy}
        error={deleteError}
        onCancel={() => setPendingDelete(null)}
        onConfirm={handleDelete}
      />
    </div>
  )
}
