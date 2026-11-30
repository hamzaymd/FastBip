import { Link } from '@tanstack/react-router'
import { tenantService } from '../services/tenantService'
import { useAsyncResource } from '../hooks/useAsyncResource'
import { Alert } from '../components/ui/Alert'
import { NameForm } from '../components/forms/NameForm'
import { PageHeader } from '../components/ui/PageHeader'

export function TenantPage() {
  const tenantResource = useAsyncResource(tenantService.mine)
  const tenant = tenantResource.data

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="My business"
        description="The tenant your account and stores belong to."
      />

      <Alert messages={tenantResource.error ? [tenantResource.error] : null} />

      {tenantResource.loading && <span className="loading loading-spinner loading-md" />}

      {!tenantResource.loading && tenant === null && (
        <div className="card bg-base-100 shadow-sm">
          <div className="card-body gap-4">
            <div>
              <h2 className="card-title text-base">Create your business</h2>
              <p className="mt-1 text-sm text-base-content/70">
                Your account has no business yet. Creating one lets you add stores.
              </p>
            </div>
            <NameForm
              idPrefix="self-tenant"
              label="Business name"
              submitLabel="Create business"
              onSubmit={async (name) => {
                await tenantService.createSelf({ name })
                tenantResource.reload()
              }}
            />
          </div>
        </div>
      )}

      {tenant && (
        <>
          <div className="card bg-base-100 shadow-sm">
            <div className="card-body gap-3">
              <h2 className="card-title text-base">{tenant.name}</h2>
              <div className="flex flex-wrap gap-2">
                {tenant.plan && <span className="badge badge-outline badge-primary">{tenant.plan} plan</span>}
                {tenant.status && <span className="badge badge-ghost">{tenant.status}</span>}
                <span className="badge badge-ghost">
                  {tenant.storeCount} / {tenant.storeLimit ?? '∞'} stores
                </span>
                <span className="badge badge-ghost">{tenant.userCount} member(s)</span>
              </div>
              {tenant.trialEndsAt && (
                <p className="text-sm text-base-content/70">
                  Trial ends {new Date(tenant.trialEndsAt).toLocaleDateString()}.
                </p>
              )}
              <p className="text-sm text-base-content/70">
                Business ID: <code className="text-xs">{tenant.id}</code>
              </p>
              <p className="text-sm text-base-content/60">
                Renaming, deleting and assigning members is restricted to administrators.
              </p>
            </div>
          </div>

          <div className="flex flex-wrap gap-2">
            <Link to="/stores" className="btn btn-sm">
              Manage stores
            </Link>
            {tenant.storeCount === 0 && (
              <span className="text-sm text-base-content/60">
                Create your first store to get started.
              </span>
            )}
          </div>
        </>
      )}
    </div>
  )
}
