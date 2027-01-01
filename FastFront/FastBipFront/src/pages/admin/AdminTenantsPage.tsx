import { useState } from 'react'
import { getErrorMessages } from '../../services/apiClient'
import { tenantService } from '../../services/tenantService'
import { userService } from '../../services/userService'
import { fileToSquarePngDataUrl } from '../../services/logoImage'
import { useAsyncResource } from '../../hooks/useAsyncResource'
import { useI18n } from '../../i18n/i18nContext'
import type { TenantResponse } from '../../types/tenant'
import type { UserResponse } from '../../types/user'
import { Alert } from '../../components/ui/Alert'
import { ConfirmDialog } from '../../components/ui/ConfirmDialog'
import { EmptyState } from '../../components/ui/EmptyState'
import { Modal } from '../../components/ui/Modal'
import { NameForm } from '../../components/forms/NameForm'
import { PageHeader } from '../../components/ui/PageHeader'
import { CardGridSkeleton } from '../../components/ui/Skeletons'
import { SocialLinksForm } from '../../components/tenant/SocialLinksForm'
import { TenantStoresModal } from '../../components/tenant/TenantStoresModal'

const EMPTY_TENANTS: TenantResponse[] = []
const EMPTY_USERS: UserResponse[] = []
const PLANS = ['Trial', 'Starter', 'Pro'] as const

export function AdminTenantsPage() {
  const { t } = useI18n()
  const tenantsResource = useAsyncResource(tenantService.list)
  const usersResource = useAsyncResource(userService.list)

  const tenants = tenantsResource.data ?? EMPTY_TENANTS
  const users = usersResource.data ?? EMPTY_USERS

  const [createOpen, setCreateOpen] = useState(false)
  const [renaming, setRenaming] = useState<TenantResponse | null>(null)
  const [editingLinks, setEditingLinks] = useState<TenantResponse | null>(null)
  const [managingStores, setManagingStores] = useState<TenantResponse | null>(null)
  const [assigning, setAssigning] = useState<TenantResponse | null>(null)
  const [assignUserId, setAssignUserId] = useState('')
  const [assignBusy, setAssignBusy] = useState(false)
  const [assignError, setAssignError] = useState<string | null>(null)
  const [pendingDelete, setPendingDelete] = useState<TenantResponse | null>(null)
  const [deleteBusy, setDeleteBusy] = useState(false)
  const [deleteError, setDeleteError] = useState<string | null>(null)
  const [memberBusyId, setMemberBusyId] = useState<string | null>(null)
  const [planBusyId, setPlanBusyId] = useState<string | null>(null)
  const [logoBusyId, setLogoBusyId] = useState<string | null>(null)
  const [actionError, setActionError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)

  function openAssign(tenant: TenantResponse) {
    setAssigning(tenant)
    setAssignUserId('')
    setAssignError(null)
  }

  function refreshAll() {
    tenantsResource.reload()
    usersResource.reload()
  }

  async function handleAssign() {
    if (!assigning || !assignUserId) {
      setAssignError(t('Select a user first.'))
      return
    }
    setAssignBusy(true)
    setAssignError(null)
    try {
      await tenantService.assignUser(assigning.id, assignUserId)
      setAssigning(null)
      refreshAll()
    } catch (error) {
      setAssignError(getErrorMessages(error).join(' '))
    } finally {
      setAssignBusy(false)
    }
  }

  async function handlePlanChange(tenant: TenantResponse, plan: string) {
    if (!plan || plan === tenant.plan) return
    setPlanBusyId(tenant.id)
    setActionError(null)
    setNotice(null)
    try {
      await tenantService.update(tenant.id, { name: tenant.name, plan })
      setNotice(t('Plan updated.'))
      tenantsResource.reload()
    } catch (error) {
      setActionError(getErrorMessages(error).join(' '))
    } finally {
      setPlanBusyId(null)
    }
  }

  async function handleTenantLogo(tenant: TenantResponse, file: File | null) {
    if (!file) return

    setLogoBusyId(tenant.id)
    setActionError(null)
    setNotice(null)

    try {
      const dataUrl = await fileToSquarePngDataUrl(file)
      await tenantService.uploadLogo(dataUrl, tenant.id)
      setNotice(t('Logo updated.'))
      tenantsResource.reload()
    } catch (error) {
      setActionError(getErrorMessages(error).join(' '))
    } finally {
      setLogoBusyId(null)
    }
  }

  async function handleRemoveTenantLogo(tenant: TenantResponse) {
    setLogoBusyId(tenant.id)
    setActionError(null)
    setNotice(null)

    try {
      await tenantService.removeLogo(tenant.id)
      setNotice(t('Logo removed.'))
      tenantsResource.reload()
    } catch (error) {
      setActionError(getErrorMessages(error).join(' '))
    } finally {
      setLogoBusyId(null)
    }
  }

  async function handleRemoveMember(tenantId: string, userId: string) {
    setMemberBusyId(userId)
    setActionError(null)
    try {
      await tenantService.removeUser(tenantId, userId)
      refreshAll()
    } catch (error) {
      setActionError(getErrorMessages(error).join(' '))
    } finally {
      setMemberBusyId(null)
    }
  }

  async function handleDelete() {
    if (!pendingDelete) return
    setDeleteBusy(true)
    setDeleteError(null)
    try {
      await tenantService.remove(pendingDelete.id)
      setPendingDelete(null)
      refreshAll()
    } catch (error) {
      setDeleteError(getErrorMessages(error).join(' '))
    } finally {
      setDeleteBusy(false)
    }
  }

  const assignableUsers = assigning
    ? users.filter((user) => user.tenantId !== assigning.id)
    : []

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title={t('Tenants')}
        description={t('Businesses, their members and their stores.')}
        actions={
          <button
            type="button"
            className="btn btn-primary btn-sm"
            onClick={() => setCreateOpen(true)}
          >
            {t('New tenant')}
          </button>
        }
      />

      <Alert
        messages={[tenantsResource.error, usersResource.error].filter(
          (message): message is string => Boolean(message),
        )}
      />
      <Alert variant="error" messages={actionError ? [actionError] : null} />
      <Alert variant="success" messages={notice ? [notice] : null} />

      {tenantsResource.loading && tenants.length === 0 && (
        <CardGridSkeleton count={4} lines={4} className="lg:grid-cols-2" />
      )}

      {!tenantsResource.loading && tenants.length === 0 && (
        <EmptyState
          title={t('No tenants')}
          description={t('Create a business to group users and stores.')}
          action={
            <button
              type="button"
              className="btn btn-primary btn-sm"
              onClick={() => setCreateOpen(true)}
            >
              {t('Create tenant')}
            </button>
          }
        />
      )}

      <div className="grid gap-4 lg:grid-cols-2">
        {tenants.map((tenant) => {
          const members = users.filter((user) => user.tenantId === tenant.id)
          return (
            <div key={tenant.id} className="card bg-base-100 shadow-sm">
              <div className="card-body gap-4">
                <div className="flex flex-wrap items-start justify-between gap-3">
                  <div>
                    <h2 className="card-title text-base">{tenant.name}</h2>
                    <div className="mt-1 flex flex-wrap gap-2">
                      <span className="badge badge-ghost">
                        {t('{count} member(s)', { count: tenant.userCount })}
                      </span>
                      <span className="badge badge-ghost">
                        {tenant.storeCount === 1
                          ? t('{count} store', { count: tenant.storeCount })
                          : t('{count} stores', { count: tenant.storeCount })}
                      </span>
                      {tenant.plan && (
                        <span className="badge badge-primary badge-outline">
                          {t(tenant.plan)}
                        </span>
                      )}
                    </div>
                    <div className="mt-2 flex flex-wrap items-center gap-2">
                      <label
                        className="text-xs text-base-content/60"
                        htmlFor={`tenant-plan-${tenant.id}`}
                      >
                        {t('Plan')}
                      </label>
                      <select
                        id={`tenant-plan-${tenant.id}`}
                        className="select select-bordered select-xs"
                        aria-label={t('Plan for {name}', { name: tenant.name })}
                        value={tenant.plan ?? ''}
                        disabled={planBusyId === tenant.id}
                        onChange={(event) => handlePlanChange(tenant, event.target.value)}
                      >
                        {!tenant.plan && (
                          <option value="" disabled>
                            {t('Unknown')}
                          </option>
                        )}
                        {PLANS.map((plan) => (
                          <option key={plan} value={plan}>
                            {t(plan)}
                          </option>
                        ))}
                      </select>
                      {planBusyId === tenant.id && (
                        <span className="loading loading-spinner loading-xs" />
                      )}
                    </div>
                    {tenant.storeLimit !== undefined && (
                      <p className="mt-1 text-xs text-base-content/60">
                        {t('{used} of {limit} stores', {
                          used: tenant.storeCount,
                          limit: tenant.storeLimit,
                        })}
                        {tenant.employeeLimit !== undefined &&
                          ` · ${t('{used} of {limit} employees', {
                            used: tenant.userCount,
                            limit: tenant.employeeLimit,
                          })}`}
                      </p>
                    )}
                  </div>
                  <div className="flex flex-wrap items-center gap-2">
                    {tenant.logoUrl ? (
                      <img
                        src={tenant.logoUrl}
                        alt={t('Company logo')}
                        className="h-10 w-10 shrink-0 rounded-xl border border-base-300 bg-base-100 object-cover"
                      />
                    ) : (
                      <span className="grid h-10 w-10 shrink-0 place-items-center rounded-xl border border-base-300 bg-base-200 text-xs font-semibold text-base-content/50">
                        FB
                      </span>
                    )}
                    <label
                      className={`btn btn-xs ${logoBusyId === tenant.id ? 'btn-disabled' : ''}`}
                    >
                      {logoBusyId === tenant.id ? (
                        <span className="loading loading-spinner loading-xs" />
                      ) : (
                        t('Upload logo')
                      )}
                      <input
                        type="file"
                        accept="image/png,image/jpeg"
                        className="hidden"
                        disabled={logoBusyId === tenant.id}
                        onChange={(event) => {
                          const file = event.target.files?.[0] ?? null
                          event.target.value = ''
                          void handleTenantLogo(tenant, file)
                        }}
                      />
                    </label>
                    {tenant.logoUrl && (
                      <button
                        type="button"
                        className="btn btn-ghost btn-xs text-error"
                        disabled={logoBusyId === tenant.id}
                        onClick={() => void handleRemoveTenantLogo(tenant)}
                      >
                        {t('Remove logo')}
                      </button>
                    )}
                  </div>
                  <div className="flex flex-wrap gap-2">
                    <button
                      type="button"
                      className="btn btn-sm"
                      onClick={() => openAssign(tenant)}
                    >
                      {t('Assign user')}
                    </button>
                    <button
                      type="button"
                      className="btn btn-sm"
                      onClick={() => setManagingStores(tenant)}
                    >
                      {t('Stores')}
                    </button>
                    <button
                      type="button"
                      className="btn btn-sm"
                      onClick={() => setRenaming(tenant)}
                    >
                      {t('Rename')}
                    </button>
                    <button
                      type="button"
                      className="btn btn-sm"
                      onClick={() => setEditingLinks(tenant)}
                    >
                      {t('Links')}
                    </button>
                    <button
                      type="button"
                      className="btn btn-error btn-outline btn-sm"
                      onClick={() => {
                        setDeleteError(null)
                        setPendingDelete(tenant)
                      }}
                    >
                      {t('Delete')}
                    </button>
                  </div>
                </div>

                <div>
                  <p className="text-xs uppercase tracking-wide text-base-content/60">
                    {t('Members')}
                  </p>
                  {members.length === 0 ? (
                    <p className="mt-1 text-sm text-base-content/60">{t('No users assigned.')}</p>
                  ) : (
                    <ul className="mt-2 flex flex-col gap-1">
                      {members.map((member) => (
                        <li
                          key={member.id}
                          className="flex items-center justify-between gap-2 rounded-lg bg-base-200 px-3 py-1.5 text-sm"
                        >
                          <span className="truncate">
                            {member.firstName} {member.lastName}{' '}
                            <span className="text-base-content/60">{member.email}</span>
                          </span>
                          <button
                            type="button"
                            className="btn btn-ghost btn-xs"
                            disabled={memberBusyId === member.id}
                            onClick={() => handleRemoveMember(tenant.id, member.id)}
                          >
                            {memberBusyId === member.id ? (
                              <span className="loading loading-spinner loading-xs" />
                            ) : (
                              t('Remove')
                            )}
                          </button>
                        </li>
                      ))}
                    </ul>
                  )}
                </div>
              </div>
            </div>
          )
        })}
      </div>

      <Modal open={createOpen} title={t('New tenant')} onClose={() => setCreateOpen(false)}>
        <NameForm
          idPrefix="create-tenant"
          label={t('Tenant name')}
          submitLabel={t('Create tenant')}
          onSubmit={async (name) => {
            await tenantService.create({ name })
            setCreateOpen(false)
            tenantsResource.reload()
          }}
          onCancel={() => setCreateOpen(false)}
        />
      </Modal>

      <Modal open={renaming !== null} title={t('Rename tenant')} onClose={() => setRenaming(null)}>
        {renaming && (
          <NameForm
            idPrefix="rename-tenant"
            label={t('Tenant name')}
            initialName={renaming.name}
            submitLabel={t('Save')}
            onSubmit={async (name) => {
              await tenantService.update(renaming.id, { name })
              setRenaming(null)
              tenantsResource.reload()
            }}
            onCancel={() => setRenaming(null)}
          />
        )}
      </Modal>

      <Modal
        open={assigning !== null}
        title={
          assigning
            ? t('Assign user to {tenant}', { tenant: assigning.name })
            : t('Assign user')
        }
        onClose={() => setAssigning(null)}
        footer={
          <>
            <button
              type="button"
              className="btn btn-ghost btn-sm"
              onClick={() => setAssigning(null)}
              disabled={assignBusy}
            >
              {t('Cancel')}
            </button>
            <button
              type="button"
              className="btn btn-primary btn-sm"
              onClick={handleAssign}
              disabled={assignBusy || !assignUserId}
            >
              {assignBusy ? (
                <span className="loading loading-spinner loading-xs" />
              ) : (
                t('Assign')
              )}
            </button>
          </>
        }
      >
        <div className="flex flex-col gap-3">
          <Alert messages={assignError ? [assignError] : null} />
          <select
            className="select w-full"
            aria-label={t('User to assign')}
            value={assignUserId}
            onChange={(event) => setAssignUserId(event.target.value)}
          >
            <option value="">{t('Select a user…')}</option>
            {assignableUsers.map((user) => (
              <option key={user.id} value={user.id}>
                {user.firstName} {user.lastName} ({user.email ?? user.id})
              </option>
            ))}
          </select>
          {assignableUsers.length === 0 && (
            <p className="text-xs text-base-content/60">
              {t('Every user already belongs to this tenant.')}
            </p>
          )}
          <p className="text-xs text-base-content/60">
            {t(
              'The API assigns a user to one tenant; selecting a member of another tenant moves them.',
            )}
          </p>
        </div>
      </Modal>

      <TenantStoresModal
        key={managingStores?.id ?? 'none'}
        tenant={managingStores}
        onClose={() => setManagingStores(null)}
      />

      <Modal
        open={editingLinks !== null}
        title={
          editingLinks
            ? t('Links for {tenant}', { tenant: editingLinks.name })
            : t('Links')
        }
        onClose={() => setEditingLinks(null)}
      >
        {editingLinks && (
          <SocialLinksForm
            key={editingLinks.id}
            tenantId={editingLinks.id}
            initialWebsiteUrl={editingLinks.websiteUrl}
            initialInstagramUrl={editingLinks.instagramUrl}
            onSaved={() => {
              setNotice(t('Links updated.'))
              tenantsResource.reload()
              setEditingLinks(null)
            }}
            onCancel={() => setEditingLinks(null)}
          />
        )}
      </Modal>

      <ConfirmDialog
        open={pendingDelete !== null}
        title={t('Delete tenant')}
        description={
          pendingDelete
            ? t('Delete "{name}"? The API refuses while the tenant still has users or stores.', {
                name: pendingDelete.name,
              })
            : ''
        }
        confirmLabel={t('Delete')}
        busy={deleteBusy}
        error={deleteError}
        onCancel={() => setPendingDelete(null)}
        onConfirm={handleDelete}
      />
    </div>
  )
}
