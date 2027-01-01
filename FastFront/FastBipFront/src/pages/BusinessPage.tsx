import { useState } from 'react'
import { Link } from '@tanstack/react-router'
import { getErrorMessages } from '../services/apiClient'
import { storeService } from '../services/storeService'
import { tenantService } from '../services/tenantService'
import { applyBranding } from '../services/branding'
import { fileToSquarePngDataUrl } from '../services/logoImage'
import { useAsyncResource } from '../hooks/useAsyncResource'
import { useAuth } from '../hooks/useAuth'
import { useI18n } from '../i18n/i18nContext'
import type { StoreResponse } from '../types/store'
import { Alert } from '../components/ui/Alert'
import { ConfirmDialog } from '../components/ui/ConfirmDialog'
import { EmptyState } from '../components/ui/EmptyState'
import { Modal } from '../components/ui/Modal'
import { NameForm } from '../components/forms/NameForm'
import { PageHeader } from '../components/ui/PageHeader'
import { Icon } from '../components/layout/icons'
import { StoreEmployeesModal } from '../components/stores/StoreEmployeesModal'
import { SocialLinksForm } from '../components/tenant/SocialLinksForm'
import { CardGridSkeleton, Skeleton } from '../components/ui/Skeletons'
import { DEMO_MODE } from '../config/demo'

const EMPTY_STORES: StoreResponse[] = []

/**
 * The workspace and the stores inside it were two screens showing one thing:
 * business → stores. They are one page now, so an owner sees the plan, the
 * limits and the shop floor without navigating between them.
 */
export function BusinessPage() {
  const storesResource = useAsyncResource(storeService.list)
  const tenantResource = useAsyncResource(tenantService.mine)
  const { user } = useAuth()
  const { t } = useI18n()

  const stores = storesResource.data ?? EMPTY_STORES
  const tenant = tenantResource.data
  const hasTenant = tenant !== null
  // Only the boss (Client) or a platform admin manages stores and staff.
  const canManage = Boolean(user?.isAdmin) || Boolean(user?.roles.includes('Client'))

  const [createOpen, setCreateOpen] = useState(false)
  const [employeesStore, setEmployeesStore] = useState<StoreResponse | null>(null)
  const [pendingDelete, setPendingDelete] = useState<StoreResponse | null>(null)
  const [deleteBusy, setDeleteBusy] = useState(false)
  const [deleteError, setDeleteError] = useState<string | null>(null)
  const [logoBusy, setLogoBusy] = useState(false)
  const [logoError, setLogoError] = useState<string | null>(null)
  const [logoNotice, setLogoNotice] = useState<string | null>(null)

  const errors = [
    storesResource.error,
    tenantResource.error,
  ].filter((message): message is string => Boolean(message))

  async function handleLogoFile(file: File | null) {
    if (!file || !tenant) return

    setLogoBusy(true)
    setLogoError(null)
    setLogoNotice(null)

    try {
      const dataUrl = await fileToSquarePngDataUrl(file)
      const updated = await tenantService.uploadLogo(dataUrl)
      tenantResource.reload()
      applyBranding({
        tenantId: tenant.id,
        tenantName: tenant.name,
        logoUrl: updated.logoUrl,
      })
      setLogoNotice(t('Logo updated.'))
    } catch (error) {
      setLogoError(getErrorMessages(error).join(' '))
    } finally {
      setLogoBusy(false)
    }
  }

  async function handleRemoveLogo() {
    if (!tenant) return

    setLogoBusy(true)
    setLogoError(null)
    setLogoNotice(null)

    try {
      await tenantService.removeLogo()
      tenantResource.reload()
      applyBranding(null)
      setLogoNotice(t('Logo removed.'))
    } catch (error) {
      setLogoError(getErrorMessages(error).join(' '))
    } finally {
      setLogoBusy(false)
    }
  }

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
        title={t('Business')}
        description={t('Your workspace, its plan and every store your team works from.')}
        actions={
          canManage && hasTenant ? (
            <button
              type="button"
              className="btn btn-primary btn-sm"
              onClick={() => setCreateOpen(true)}
            >
              {t('New store')}
            </button>
          ) : undefined
        }
      />

      <Alert messages={errors.length > 0 ? errors : null} />

      {!DEMO_MODE && tenantResource.loading && (
        <section className="card bg-base-100 shadow-sm">
          <div className="card-body gap-4">
            <div className="flex flex-wrap items-start justify-between gap-4">
              <div className="flex w-full max-w-sm flex-col gap-2">
                <Skeleton className="h-3 w-24" />
                <Skeleton className="h-6 w-2/3" />
                <Skeleton className="h-3 w-40" />
              </div>
              <div className="flex gap-2">
                <Skeleton className="h-6 w-16" />
                <Skeleton className="h-6 w-16" />
              </div>
            </div>
            <div className="grid grid-cols-2 gap-3 sm:grid-cols-4">
              <Skeleton className="h-16" />
              <Skeleton className="h-16" />
              <Skeleton className="h-16" />
              <Skeleton className="h-16" />
            </div>
          </div>
        </section>
      )}

      {/* Demo builds hide billing/organisation plumbing, so only the stores show. */}
      {!DEMO_MODE && !tenantResource.loading && tenant === null && (
        <div className="card overflow-hidden bg-base-100">
          <div className="px-6 py-5">
            <h2 className="text-lg font-semibold tracking-tight">{t('Create your business')}</h2>
            <p className="mt-1 text-sm text-base-content/70">
              {t(
                'Your account has no business yet. Creating one opens a trial workspace with a store you can start taking orders from.',
              )}
            </p>
          </div>
          <div className="card-body gap-4 pt-2">
            <NameForm
              idPrefix="self-tenant"
              label={t('Business name')}
              submitLabel={t('Create business')}
              onSubmit={async (name) => {
                await tenantService.createSelf({ name })
                tenantResource.reload()
              }}
            />
          </div>
        </div>
      )}

      {!DEMO_MODE && tenant && (
        <section className="card overflow-hidden bg-base-100">
          <div className="flex flex-wrap items-start justify-between gap-4 px-6 py-5">
            <div className="min-w-0">
              <p className="text-[11px] font-semibold uppercase tracking-[0.14em] text-base-content/50">
                {t('Workspace')}
              </p>
              <h2 className="mt-1 truncate text-xl font-semibold tracking-tight">{tenant.name}</h2>
              <p className="mt-1 font-mono text-[11px] text-base-content/50">{tenant.id}</p>
            </div>
            <div className="flex flex-wrap gap-2">
              {tenant.plan && <span className="badge badge-primary badge-outline">{tenant.plan}</span>}
              {tenant.status && <span className="badge badge-ghost">{tenant.status}</span>}
            </div>
          </div>

          <div className="card-body gap-4 pt-2">
            <dl className="grid grid-cols-2 gap-3 sm:grid-cols-4">
              <div className="rounded-box bg-base-200/70 px-3 py-2">
                <dt className="text-[11px] uppercase tracking-wide text-base-content/50">
                  {t('Stores')}
                </dt>
                <dd className="mt-0.5 text-lg font-semibold">
                  {tenant.storeCount}
                  <span className="text-sm font-normal text-base-content/50">
                    {' '}
                    / {tenant.storeLimit ?? '∞'}
                  </span>
                </dd>
              </div>
              <div className="rounded-box bg-base-200/70 px-3 py-2">
                <dt className="text-[11px] uppercase tracking-wide text-base-content/50">
                  {t('Members')}
                </dt>
                <dd className="mt-0.5 text-lg font-semibold">{tenant.userCount}</dd>
              </div>
              <div className="rounded-box bg-base-200/70 px-3 py-2">
                <dt className="text-[11px] uppercase tracking-wide text-base-content/50">
                  {t('Plan')}
                </dt>
                <dd className="mt-0.5 text-lg font-semibold">{tenant.plan ?? '—'}</dd>
              </div>
              <div className="rounded-box bg-base-200/70 px-3 py-2">
                <dt className="text-[11px] uppercase tracking-wide text-base-content/50">
                  {tenant.trialEndsAt ? t('Trial ends') : t('Status')}
                </dt>
                <dd className="mt-0.5 text-lg font-semibold">
                  {tenant.trialEndsAt
                    ? new Date(tenant.trialEndsAt).toLocaleDateString()
                    : tenant.status ?? '—'}
                </dd>
              </div>
            </dl>

            <div className="rounded-box border border-base-300 p-3">
              <div className="flex flex-wrap items-center gap-4">
                {tenant.logoUrl ? (
                  <img
                    src={tenant.logoUrl}
                    alt={t('Company logo')}
                    className="h-16 w-16 shrink-0 rounded-2xl border border-base-300 bg-base-100 object-cover"
                  />
                ) : (
                  <span className="grid h-16 w-16 shrink-0 place-items-center rounded-2xl border border-base-300 bg-base-200 text-sm font-semibold text-base-content/50">
                    FB
                  </span>
                )}

                <div className="min-w-0 flex-1">
                  <p className="text-sm font-semibold">{t('Company logo')}</p>
                  <p className="mt-0.5 text-xs text-base-content/60">
                    {t(
                      'Shown on the Home Screen icon and on order notifications. Use a square PNG or JPG image.',
                    )}
                  </p>

                  <div className="mt-2 flex flex-wrap items-center gap-2">
                    <label className={`btn btn-sm ${logoBusy ? 'btn-disabled' : ''}`}>
                      {logoBusy ? (
                        <span className="loading loading-spinner loading-xs" />
                      ) : (
                        t('Upload logo')
                      )}
                      <input
                        type="file"
                        accept="image/png,image/jpeg"
                        className="hidden"
                        disabled={logoBusy}
                        onChange={(event) => {
                          const file = event.target.files?.[0] ?? null
                          event.target.value = ''
                          void handleLogoFile(file)
                        }}
                      />
                    </label>
                    {tenant.logoUrl && (
                      <button
                        type="button"
                        className="btn btn-ghost btn-sm text-error"
                        disabled={logoBusy}
                        onClick={() => void handleRemoveLogo()}
                      >
                        {t('Remove logo')}
                      </button>
                    )}
                  </div>

                  {logoError && <p className="mt-2 text-xs text-error">{logoError}</p>}
                  {logoNotice && <p className="mt-2 text-xs text-success">{logoNotice}</p>}
                </div>
              </div>
            </div>

            <SocialLinksForm
              initialWebsiteUrl={tenant.websiteUrl}
              initialInstagramUrl={tenant.instagramUrl}
              onSaved={tenantResource.reload}
            />

            <p className="text-xs text-base-content/60">
              {t('Renaming, deleting and assigning members is restricted to administrators.')}
            </p>
          </div>
        </section>
      )}

      {!tenantResource.loading && !hasTenant && !DEMO_MODE && (
        <Alert variant="info">
          <span>
            {t('Stores belong to a business. Create your business above before adding stores.')}
          </span>
        </Alert>
      )}

      <section className="flex flex-col gap-3">
        <div className="flex flex-wrap items-baseline justify-between gap-2">
          <h2 className="text-sm font-semibold uppercase tracking-wide text-base-content/60">
            {t('Stores')}
          </h2>
          <span className="text-xs text-base-content/50">
            {stores.length === 1
              ? t('{count} store', { count: stores.length })
              : t('{count} stores', { count: stores.length })}
          </span>
        </div>

        {storesResource.loading && stores.length === 0 && <CardGridSkeleton count={3} />}

        {!storesResource.loading && stores.length === 0 && (
          <EmptyState
            title={t('No stores yet')}
            description={t('Create your first store to start using FastBip.')}
            action={
              canManage && hasTenant ? (
                <button
                  type="button"
                  className="btn btn-primary btn-sm"
                  onClick={() => setCreateOpen(true)}
                >
                  {t('Create store')}
                </button>
              ) : undefined
            }
          />
        )}

        {stores.length > 0 && (
          <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
            {stores.map((store) => (
              <article key={store.id} className="card bg-base-100">
                <div className="card-body gap-3">
                  <div className="flex items-start justify-between gap-3">
                    <div className="min-w-0">
                      <h3 className="truncate text-base font-semibold">{store.name}</h3>
                      <p className="mt-1 truncate font-mono text-[11px] text-base-content/50">
                        {store.id}
                      </p>
                    </div>
                    <span className="grid h-9 w-9 shrink-0 place-items-center rounded-xl bg-primary/10 text-primary">
                      <Icon name="store" />
                    </span>
                  </div>

                  <div className="flex flex-wrap items-center gap-2">
                    <Link to="/orders" className="btn btn-ghost btn-sm">
                      {t('Open orders')}
                    </Link>
                    {canManage && (
                      <>
                        <button
                          type="button"
                          className="btn btn-ghost btn-sm"
                          onClick={() => setEmployeesStore(store)}
                        >
                          {t('Employees')}
                        </button>
                        <button
                          type="button"
                          className="btn btn-ghost btn-sm text-error"
                          onClick={() => {
                            setDeleteError(null)
                            setPendingDelete(store)
                          }}
                        >
                          {t('Delete')}
                        </button>
                      </>
                    )}
                  </div>
                </div>
              </article>
            ))}
          </div>
        )}
      </section>

      <Modal open={createOpen} title={t('New store')} onClose={() => setCreateOpen(false)}>
        <NameForm
          idPrefix="create-store"
          label={t('Store name')}
          submitLabel={t('Create store')}
          onSubmit={async (name) => {
            await storeService.create({ name })
            setCreateOpen(false)
            storesResource.reload()
            tenantResource.reload()
          }}
          onCancel={() => setCreateOpen(false)}
        />
      </Modal>

      <StoreEmployeesModal
        key={employeesStore?.id ?? 'none'}
        store={employeesStore}
        onClose={() => setEmployeesStore(null)}
      />

      <ConfirmDialog
        open={pendingDelete !== null}
        title={t('Delete store')}
        description={
          pendingDelete
            ? t('Delete "{name}"? This cannot be undone.', { name: pendingDelete.name })
            : t('Delete this store?')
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
