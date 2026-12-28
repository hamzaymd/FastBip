import { useEffect, useMemo, useState } from 'react'
import type { FormEvent } from 'react'
import { getErrorMessages } from '../../services/apiClient'
import { tenantService } from '../../services/tenantService'
import { userService } from '../../services/userService'
import { useAsyncResource } from '../../hooks/useAsyncResource'
import { useI18n } from '../../i18n/i18nContext'
import { APP_ROLES } from '../../types/auth'
import type { TenantResponse } from '../../types/tenant'
import type { UserResponse } from '../../types/user'
import { Alert } from '../../components/ui/Alert'
import { ConfirmDialog } from '../../components/ui/ConfirmDialog'
import { EmptyState } from '../../components/ui/EmptyState'
import { Modal } from '../../components/ui/Modal'
import { PageHeader } from '../../components/ui/PageHeader'
import { TextField } from '../../components/ui/TextField'
import { TableSkeleton } from '../../components/ui/Skeletons'

const EMPTY_USERS: UserResponse[] = []
const EMPTY_TENANTS: TenantResponse[] = []

function emptyForm(): UserForm {
  return {
    firstName: '',
    lastName: '',
    email: '',
    username: '',
    password: '',
    role: 'Client',
    tenantId: '',
  }
}

type PendingAction = { type: 'deactivate' | 'reactivate' | 'delete'; user: UserResponse }

type UserForm = {
  firstName: string
  lastName: string
  email: string
  username: string
  password: string
  role: string
  tenantId: string
}

export function AdminUsersPage() {
  const { t } = useI18n()
  const usersResource = useAsyncResource(userService.list)
  const tenantsResource = useAsyncResource(tenantService.list)
  const users = usersResource.data ?? EMPTY_USERS
  const tenants = tenantsResource.data ?? EMPTY_TENANTS

  const [formOpen, setFormOpen] = useState(false)
  const [editing, setEditing] = useState<UserResponse | null>(null)
  const [form, setForm] = useState<UserForm>(emptyForm)
  const [formBusy, setFormBusy] = useState(false)
  const [formErrors, setFormErrors] = useState<string[] | null>(null)
  const [inactive, setInactive] = useState<Set<string>>(new Set())
  const [query, setQuery] = useState('')

  const filteredUsers = useMemo(() => {
    const term = query.trim().toLowerCase()
    if (!term) return users

    return users.filter((user) =>
      [
        user.firstName,
        user.lastName,
        `${user.firstName} ${user.lastName}`,
        user.email ?? '',
        user.id,
        user.tenantId ?? '',
      ].some((value) => value.toLowerCase().includes(term)),
    )
  }, [users, query])

  const [roles, setRoles] = useState<Record<string, string>>({})
  const [rolesError, setRolesError] = useState<string | null>(null)
  const [actionError, setActionError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const [busyUserId, setBusyUserId] = useState<string | null>(null)
  const [pendingAction, setPendingAction] = useState<PendingAction | null>(null)
  const [confirmBusy, setConfirmBusy] = useState(false)

  // Roles are read per user because UserResponseDTO does not include them.
  useEffect(() => {
    if (users.length === 0) return
    let active = true

    Promise.all(
      users.map(async (item) => [item.id, (await userService.getRole(item.id)).role] as const),
    )
      .then((entries) => {
        if (!active) return
        setRolesError(null)
        setRoles(Object.fromEntries(entries))
      })
      .catch((error: unknown) => {
        if (active) setRolesError(getErrorMessages(error).join(' '))
      })

    return () => {
      active = false
    }
  }, [users])

  async function handleRoleChange(userId: string, role: string) {
    if (!role) return
    setBusyUserId(userId)
    setActionError(null)
    setNotice(null)
    try {
      await userService.changeRole(userId, { role })
      setRoles((current) => ({ ...current, [userId]: role }))
      setNotice(t('Role updated.'))
    } catch (error) {
      setActionError(getErrorMessages(error).join(' '))
    } finally {
      setBusyUserId(null)
    }
  }

  function openCreate() {
    setEditing(null)
    setForm(emptyForm())
    setFormErrors(null)
    setFormOpen(true)
  }

  function openEdit(user: UserResponse) {
    setEditing(user)
    setFormOpen(true)
    setForm({
      firstName: user.firstName,
      lastName: user.lastName,
      email: user.email ?? '',
      username: '',
      password: '',
      role: roles[user.id] ?? 'Client',
      tenantId: user.tenantId ?? '',
    })
    setFormErrors(null)
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const errors: string[] = []
    const firstName = form.firstName.trim()
    const lastName = form.lastName.trim()
    const email = form.email.trim()
    const username = form.username.trim()

    if (!firstName) errors.push(t('First name is required.'))
    if (!lastName) errors.push(t('Last name is required.'))
    if (!email) errors.push(t('Email is required.'))
    if (!editing) {
      if (!username) errors.push(t('Username is required.'))
      if (form.password.length < 12) errors.push(t('Password must be at least 12 characters.'))
    }
    if (errors.length > 0) {
      setFormErrors(errors.map((message) => t(message)))
      return
    }

    setFormBusy(true)
    setFormErrors(null)
    setActionError(null)
    setNotice(null)
    try {
      if (editing) {
        await userService.updateProfileById(editing.id, { firstName, lastName, email })

        if (form.role && form.role !== roles[editing.id]) {
          await userService.changeRole(editing.id, { role: form.role })
        }

        const nextTenantId = form.tenantId || null
        if (nextTenantId !== (editing.tenantId ?? null)) {
          if (nextTenantId) {
            await tenantService.assignUser(nextTenantId, editing.id)
          } else if (editing.tenantId) {
            await tenantService.removeUser(editing.tenantId, editing.id)
          }
        }

        if (roles[editing.id] && roles[editing.id] !== form.role) {
          setRoles((current) => ({ ...current, [editing.id]: form.role }))
        }
        setNotice(t('User updated.'))
      } else {
        await userService.create({
          firstName,
          lastName,
          email,
          username,
          password: form.password,
          role: form.role,
          tenantId: form.tenantId || null,
        })
        setNotice(t('User created.'))
      }
      setFormOpen(false)
      usersResource.reload()
      tenantsResource.reload()
    } catch (error) {
      setFormErrors(getErrorMessages(error))
    } finally {
      setFormBusy(false)
    }
  }

  async function runPendingAction() {
    if (!pendingAction) return
    setConfirmBusy(true)
    setActionError(null)
    setNotice(null)
    try {
      if (pendingAction.type === 'delete') {
        await userService.remove(pendingAction.user.id)
        setNotice(t('User deleted.'))
      } else {
        if (pendingAction.type === 'reactivate') {
          await userService.reactivate(pendingAction.user.id)
          setInactive((current) => {
            const next = new Set(current)
            next.delete(pendingAction.user.id)
            return next
          })
          setNotice(t('User reactivated.'))
        } else {
          await userService.deactivate(pendingAction.user.id)
          setInactive((current) => new Set(current).add(pendingAction.user.id))
          setNotice(t('User deactivated.'))
        }
      }
      setPendingAction(null)
      usersResource.reload()
      tenantsResource.reload()
    } catch (error) {
      setActionError(getErrorMessages(error).join(' '))
    } finally {
      setConfirmBusy(false)
    }
  }

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title={t('Users')}
        description={t('All registered accounts, their role and their business.')}
        actions={
          <button
            type="button"
            className="btn btn-primary btn-sm"
            onClick={openCreate}
          >
            {t('New user')}
          </button>
        }
      />

      <div className="flex flex-col gap-1">
        <label className="input w-full max-w-sm">
          <span className="text-base-content/50" aria-hidden="true">
            ⌕
          </span>
          <input
            type="search"
            className="grow"
            placeholder={t('Search by name, email, ID or business')}
            aria-label={t('Search users')}
            value={query}
            onChange={(event) => setQuery(event.target.value)}
          />
          {query && (
            <button
              type="button"
              className="btn btn-ghost btn-xs"
              onClick={() => setQuery('')}
            >
              {t('Clear')}
            </button>
          )}
        </label>
        {query.trim() && (
          <span className="text-xs text-base-content/60">
            {t('{matched} of {total} users match “{query}”.', {
              matched: filteredUsers.length,
              total: users.length,
              query: query.trim(),
            })}
          </span>
        )}
      </div>

      <Alert messages={usersResource.error ? [usersResource.error] : null} />
      <Alert variant="warning" messages={rolesError ? [rolesError] : null} />
      <Alert variant="error" messages={actionError ? [actionError] : null} />
      <Alert variant="success" messages={notice ? [notice] : null} />

      {usersResource.loading && users.length === 0 && (
        <TableSkeleton rows={6} columns={4} />
      )}

      {!usersResource.loading && users.length === 0 && (
        <EmptyState
          title={t('No users')}
          description={t('No accounts have been registered yet.')}
        />
      )}

      {users.length > 0 && filteredUsers.length === 0 && (
        <EmptyState
          title={t('No matching users')}
          description={t('No account matches “{query}”.', { query: query.trim() })}
        />
      )}

      {filteredUsers.length > 0 && (
        <div className="overflow-x-auto rounded-box border border-base-300 bg-base-100">
          <table className="table">
            <thead>
              <tr>
                <th>{t('Name')}</th>
                <th>{t('Email')}</th>
                <th>{t('Role')}</th>
                <th>{t('Business')}</th>
                <th className="text-right">{t('Actions')}</th>
              </tr>
            </thead>
            <tbody>
              {filteredUsers.map((user) => (
                <tr key={user.id}>
                  <td>
                    <div className="font-medium">
                      {user.firstName} {user.lastName}
                    </div>
                    <code className="text-xs text-base-content/50">{user.id}</code>
                  </td>
                  <td className="text-sm">{user.email ?? '—'}</td>
                  <td>
                    <div className="flex items-center gap-2">
                      <select
                        className="select select-sm"
                        aria-label={t('Role for {name}', {
                          name: `${user.firstName} ${user.lastName}`,
                        })}
                        value={roles[user.id] ?? ''}
                        disabled={busyUserId === user.id}
                        onChange={(event) => handleRoleChange(user.id, event.target.value)}
                      >
                        {!roles[user.id] && (
                          <option value="" disabled>
                            {t('Unknown')}
                          </option>
                        )}
                        {APP_ROLES.map((role) => (
                          <option key={role} value={role}>
                            {role}
                          </option>
                        ))}
                      </select>
                      {busyUserId === user.id && (
                        <span className="loading loading-spinner loading-xs" />
                      )}
                    </div>
                  </td>
                  <td className="text-xs text-base-content/60">
                    {tenants.find((tenant) => tenant.id === user.tenantId)?.name ?? user.tenantId ?? '—'}
                    {inactive.has(user.id) && (
                      <span className="badge badge-warning badge-sm ml-2">{t('Inactive')}</span>
                    )}
                  </td>
                  <td>
                    <div className="flex justify-end gap-2">
                      <button
                        type="button"
                        className="btn btn-ghost btn-xs"
                        onClick={() => openEdit(user)}
                      >
                        {t('Edit')}
                      </button>
                      {inactive.has(user.id) ? (
                        <button
                          type="button"
                          className="btn btn-ghost btn-xs"
                          onClick={() => {
                            setPendingAction({ type: 'reactivate', user })
                            setActionError(null)
                          }}
                        >
                          {t('Reactivate')}
                        </button>
                      ) : (
                        <button
                          type="button"
                          className="btn btn-ghost btn-xs"
                          onClick={() => {
                            setPendingAction({ type: 'deactivate', user })
                            setActionError(null)
                          }}
                        >
                          {t('Deactivate')}
                        </button>
                      )}
                      <button
                        type="button"
                        className="btn btn-error btn-outline btn-xs"
                        onClick={() => {
                          setPendingAction({ type: 'delete', user })
                          setActionError(null)
                        }}
                      >
                        {t('Delete')}
                      </button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <Modal
        open={formOpen}
        title={t(editing ? 'Edit user' : 'New user')}
        onClose={() => {
          if (!formBusy) setFormOpen(false)
        }}
        footer={
          <>
            <button
              type="button"
              className="btn btn-ghost btn-sm"
              onClick={() => setFormOpen(false)}
              disabled={formBusy}
            >
              {t('Cancel')}
            </button>
            <button
              type="submit"
              form="admin-user-form"
              className="btn btn-primary btn-sm"
              disabled={formBusy}
            >
              {formBusy ? <span className="loading loading-spinner loading-xs" /> : t('Save')}
            </button>
          </>
        }
      >
        <form id="admin-user-form" className="flex flex-col gap-3" onSubmit={handleSubmit} noValidate>
          <Alert messages={formErrors} />
          <TextField
            id="user-first-name"
            label={t('First name')}
            value={form.firstName}
            onChange={(value) => setForm((current) => ({ ...current, firstName: value }))}
            required
            disabled={formBusy}
          />
          <TextField
            id="user-last-name"
            label={t('Last name')}
            value={form.lastName}
            onChange={(value) => setForm((current) => ({ ...current, lastName: value }))}
            required
            disabled={formBusy}
          />
          <TextField
            id="user-email"
            type="email"
            label={t('Email')}
            value={form.email}
            onChange={(value) => setForm((current) => ({ ...current, email: value }))}
            required
            disabled={formBusy}
          />
          {!editing && (
            <TextField
              id="user-username"
              label={t('Username')}
              value={form.username}
              onChange={(value) => setForm((current) => ({ ...current, username: value }))}
              required
              disabled={formBusy}
            />
          )}
          {!editing && (
            <TextField
              id="user-password"
              type="password"
              label={t('Password')}
              value={form.password}
              onChange={(value) => setForm((current) => ({ ...current, password: value }))}
              hint={t('At least 12 characters with a digit, a capital letter and a symbol.')}
              required
              disabled={formBusy}
            />
          )}
          <div className="flex flex-col gap-1">
            <label className="text-sm font-medium" htmlFor="user-role">
              {t('Role')}
            </label>
            <select
              id="user-role"
              className="select w-full"
              value={form.role}
              disabled={formBusy}
              onChange={(event) => setForm((current) => ({ ...current, role: event.target.value }))}
            >
              {APP_ROLES.map((role) => (
                <option key={role} value={role}>
                  {role}
                </option>
              ))}
            </select>
          </div>
          <div className="flex flex-col gap-1">
            <label className="text-sm font-medium" htmlFor="user-tenant">
              {t('Business')}
            </label>
            <select
              id="user-tenant"
              className="select w-full"
              value={form.tenantId}
              disabled={formBusy}
              onChange={(event) =>
                setForm((current) => ({ ...current, tenantId: event.target.value }))
              }
            >
              <option value="">{t('No business')}</option>
              {tenants.map((tenant) => (
                <option key={tenant.id} value={tenant.id}>
                  {tenant.name}
                </option>
              ))}
            </select>
          </div>
        </form>
      </Modal>

      <ConfirmDialog
        open={pendingAction !== null}
        title={t(
          pendingAction?.type === 'delete'
            ? 'Delete user'
            : pendingAction?.type === 'reactivate'
              ? 'Reactivate user'
              : 'Deactivate user',
        )}
        description={
          pendingAction
            ? pendingAction.type === 'delete'
              ? t('Permanently delete {name}? This cannot be undone.', {
                  name: `${pendingAction.user.firstName} ${pendingAction.user.lastName}`,
                })
              : pendingAction.type === 'reactivate'
                ? t('Reactivate {name}? They can sign in again.', {
                    name: `${pendingAction.user.firstName} ${pendingAction.user.lastName}`,
                  })
                : t(
                    'Deactivate {name}? Their open sessions are closed, and they cannot sign in until you reactivate them.',
                    {
                      name: `${pendingAction.user.firstName} ${pendingAction.user.lastName}`,
                    },
                  )
            : ''
        }
        confirmLabel={t(
          pendingAction?.type === 'delete'
            ? 'Delete'
            : pendingAction?.type === 'reactivate'
              ? 'Reactivate'
              : 'Deactivate',
        )}
        busy={confirmBusy}
        error={actionError}
        onCancel={() => setPendingAction(null)}
        onConfirm={runPendingAction}
      />
    </div>
  )
}
