import { useEffect, useMemo, useState } from 'react'
import { getErrorMessages } from '../../services/apiClient'
import { userService } from '../../services/userService'
import { useAsyncResource } from '../../hooks/useAsyncResource'
import { APP_ROLES } from '../../types/auth'
import type { UserResponse } from '../../types/user'
import { Alert } from '../../components/ui/Alert'
import { ConfirmDialog } from '../../components/ui/ConfirmDialog'
import { EmptyState } from '../../components/ui/EmptyState'
import { PageHeader } from '../../components/ui/PageHeader'
import { TableSkeleton } from '../../components/ui/Skeletons'

const EMPTY_USERS: UserResponse[] = []

type PendingAction = { type: 'deactivate' | 'delete'; user: UserResponse }

export function AdminUsersPage() {
  const usersResource = useAsyncResource(userService.list)
  const users = usersResource.data ?? EMPTY_USERS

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
    setRolesError(null)

    Promise.all(
      users.map(async (item) => [item.id, (await userService.getRole(item.id)).role] as const),
    )
      .then((entries) => {
        if (active) setRoles(Object.fromEntries(entries))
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
      setNotice('Role updated.')
    } catch (error) {
      setActionError(getErrorMessages(error).join(' '))
    } finally {
      setBusyUserId(null)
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
        setNotice('User deleted.')
      } else {
        await userService.deactivate(pendingAction.user.id)
        setNotice('User deactivated.')
      }
      setPendingAction(null)
      usersResource.reload()
    } catch (error) {
      setActionError(getErrorMessages(error).join(' '))
    } finally {
      setConfirmBusy(false)
    }
  }

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Users"
        description="All registered accounts, their role and their business."
      />

      <div className="flex flex-col gap-1">
        <label className="input w-full max-w-sm">
          <span className="text-base-content/50" aria-hidden="true">
            ⌕
          </span>
          <input
            type="search"
            className="grow"
            placeholder="Search by name, email, ID or business"
            aria-label="Search users"
            value={query}
            onChange={(event) => setQuery(event.target.value)}
          />
          {query && (
            <button
              type="button"
              className="btn btn-ghost btn-xs"
              onClick={() => setQuery('')}
            >
              Clear
            </button>
          )}
        </label>
        {query.trim() && (
          <span className="text-xs text-base-content/60">
            {filteredUsers.length} of {users.length} users match “{query.trim()}”.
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
        <EmptyState title="No users" description="No accounts have been registered yet." />
      )}

      {users.length > 0 && filteredUsers.length === 0 && (
        <EmptyState
          title="No matching users"
          description={`No account matches “${query.trim()}”.`}
        />
      )}

      {filteredUsers.length > 0 && (
        <div className="overflow-x-auto rounded-box border border-base-300 bg-base-100">
          <table className="table">
            <thead>
              <tr>
                <th>Name</th>
                <th>Email</th>
                <th>Role</th>
                <th>Business</th>
                <th className="text-right">Actions</th>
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
                        aria-label={`Role for ${user.firstName} ${user.lastName}`}
                        value={roles[user.id] ?? ''}
                        disabled={busyUserId === user.id}
                        onChange={(event) => handleRoleChange(user.id, event.target.value)}
                      >
                        {!roles[user.id] && (
                          <option value="" disabled>
                            Unknown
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
                  <td className="text-xs text-base-content/60">{user.tenantId ?? '—'}</td>
                  <td>
                    <div className="flex justify-end gap-2">
                      <button
                        type="button"
                        className="btn btn-ghost btn-xs"
                        onClick={() => {
                          setPendingAction({ type: 'deactivate', user })
                          setActionError(null)
                        }}
                      >
                        Deactivate
                      </button>
                      <button
                        type="button"
                        className="btn btn-error btn-outline btn-xs"
                        onClick={() => {
                          setPendingAction({ type: 'delete', user })
                          setActionError(null)
                        }}
                      >
                        Delete
                      </button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <ConfirmDialog
        open={pendingAction !== null}
        title={pendingAction?.type === 'delete' ? 'Delete user' : 'Deactivate user'}
        description={
          pendingAction
            ? pendingAction.type === 'delete'
              ? `Permanently delete ${pendingAction.user.firstName} ${pendingAction.user.lastName}? This cannot be undone.`
              : `Deactivate ${pendingAction.user.firstName} ${pendingAction.user.lastName}? The API has no reactivate endpoint, so this cannot be undone from the app.`
            : ''
        }
        confirmLabel={pendingAction?.type === 'delete' ? 'Delete' : 'Deactivate'}
        busy={confirmBusy}
        error={actionError}
        onCancel={() => setPendingAction(null)}
        onConfirm={runPendingAction}
      />
    </div>
  )
}
