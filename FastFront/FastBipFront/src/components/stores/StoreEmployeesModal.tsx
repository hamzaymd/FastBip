import { useCallback, useState } from 'react'
import type { FormEvent } from 'react'
import { getErrorMessages } from '../../services/apiClient'
import { storeService } from '../../services/storeService'
import { useAsyncResource } from '../../hooks/useAsyncResource'
import { useI18n } from '../../i18n/i18nContext'
import type { StoreEmployee, StoreResponse } from '../../types/store'
import { Alert } from '../ui/Alert'
import { Modal } from '../ui/Modal'
import { TextField } from '../ui/TextField'
import { TextSkeleton } from '../ui/Skeletons'

const EMPTY_EMPLOYEES: StoreEmployee[] = []

interface StoreEmployeesModalProps {
  store: StoreResponse | null
  onClose: () => void
}

/**
 * Staff management for one store.
 *
 * The owner onboards an employee here, not from the public signup page: signup creates
 * a business owner (Client role) with its own trial workspace, so an employee who
 * registered there could never hold the Employee role. This modal asks the API to
 * create the account inside the owner's workspace, which returns the password once so
 * the owner can hand it over.
 */
export function StoreEmployeesModal({ store, onClose }: StoreEmployeesModalProps) {
  const { t } = useI18n()
  const storeId = store?.id ?? ''

  const loadEmployees = useCallback(
    () => (storeId ? storeService.listEmployees(storeId) : Promise.resolve(EMPTY_EMPLOYEES)),
    [storeId],
  )

  const employeesResource = useAsyncResource(loadEmployees, storeId)
  const employees = employeesResource.data ?? EMPTY_EMPLOYEES

  // "create" onboards a new account; "link" attaches an account that already exists.
  const [mode, setMode] = useState<'create' | 'link'>('create')
  const [firstName, setFirstName] = useState('')
  const [lastName, setLastName] = useState('')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [addBusy, setAddBusy] = useState(false)
  const [addErrors, setAddErrors] = useState<string[] | null>(null)
  const [created, setCreated] = useState<StoreEmployee | null>(null)
  const [copied, setCopied] = useState(false)
  const [removingId, setRemovingId] = useState<string | null>(null)
  const [removeError, setRemoveError] = useState<string | null>(null)

  async function handleCreate(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()

    const trimmedFirstName = firstName.trim()
    const trimmedLastName = lastName.trim()
    const trimmedEmail = email.trim()

    const validation: string[] = []
    if (!trimmedFirstName) validation.push(t('First name is required.'))
    if (!trimmedLastName) validation.push(t('Last name is required.'))
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(trimmedEmail)) {
      validation.push(t('Enter a valid email address.'))
    }
    if (validation.length > 0) {
      setAddErrors(validation)
      return
    }
    if (!storeId) return

    setAddBusy(true)
    setAddErrors(null)
    setCopied(false)
    try {
      const employee = await storeService.addEmployee(storeId, {
        email: trimmedEmail,
        createAccount: true,
        firstName: trimmedFirstName,
        lastName: trimmedLastName,
        // Empty means "generate one for me"; the API returns it in the response.
        ...(password.trim() ? { password } : {}),
      })
      setCreated(employee)
      setFirstName('')
      setLastName('')
      setEmail('')
      setPassword('')
      employeesResource.reload()
    } catch (error) {
      setAddErrors(getErrorMessages(error))
    } finally {
      setAddBusy(false)
    }
  }

  async function handleLink(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const trimmed = email.trim()

    if (!trimmed) {
      setAddErrors([t('Enter the employee email address.')])
      return
    }
    if (!storeId) return

    setAddBusy(true)
    setAddErrors(null)
    setCreated(null)
    try {
      await storeService.addEmployee(storeId, { email: trimmed })
      setEmail('')
      employeesResource.reload()
    } catch (error) {
      setAddErrors(getErrorMessages(error))
    } finally {
      setAddBusy(false)
    }
  }

  async function handleRemove(employee: StoreEmployee) {
    if (!storeId) return
    setRemovingId(employee.userId)
    setRemoveError(null)
    try {
      await storeService.removeEmployee(storeId, employee.userId)
      employeesResource.reload()
    } catch (error) {
      setRemoveError(getErrorMessages(error).join(' '))
    } finally {
      setRemovingId(null)
    }
  }

  async function copyCredentials() {
    if (!created) return
    const text = `FastBip sign-in\nEmail: ${created.email ?? ''}\nPassword: ${
      created.temporaryPassword ?? ''
    }`
    try {
      await navigator.clipboard.writeText(text)
      setCopied(true)
    } catch {
      // Clipboard access can be blocked; the credentials stay visible on screen.
      setCopied(false)
    }
  }

  return (
    <Modal
      open={store !== null}
      title={
        store ? t('Employees — {store}', { store: store.name }) : t('Employees')
      }
      onClose={onClose}
    >
      <div className="flex flex-col gap-4">
        <Alert messages={employeesResource.error ? [employeesResource.error] : null} />
        <Alert messages={addErrors} variant="error" />
        <Alert messages={removeError ? [removeError] : null} />

        {employeesResource.loading && employees.length === 0 && <TextSkeleton lines={3} />}

        {!employeesResource.loading && employees.length === 0 && (
          <p className="text-sm text-base-content/70">
            {t('No employees yet. Create an account below and give the password to your employee.')}
          </p>
        )}

        {employees.length > 0 && (
          <ul className="flex flex-col gap-1">
            {employees.map((employee) => (
              <li
                key={employee.userId}
                className="flex items-center justify-between gap-2 rounded-lg bg-base-200 px-3 py-2"
              >
                <div className="min-w-0">
                  <p className="truncate text-sm font-medium">
                    {employee.firstName} {employee.lastName}
                  </p>
                  <p className="truncate text-xs text-base-content/60">
                    {employee.email ?? '—'} · {employee.role}
                    {employee.orderRangeStart > 0 && (
                      <>
                        {' · '}
                        {t('Numbers {start}–{end}', {
                          start: employee.orderRangeStart,
                          end: employee.orderRangeEnd,
                        })}
                      </>
                    )}
                  </p>
                </div>
                <button
                  type="button"
                  className="btn btn-ghost btn-xs"
                  disabled={removingId === employee.userId}
                  onClick={() => handleRemove(employee)}
                >
                  {removingId === employee.userId ? (
                    <span className="loading loading-spinner loading-xs" />
                  ) : (
                    t('Remove')
                  )}
                </button>
              </li>
            ))}
          </ul>
        )}

        {/* The one-time credentials: visible right after the account is created. */}
        {created && (
          <div className="rounded-box border border-success/40 bg-success/10 p-3">
            <p className="text-sm font-medium">
              {t('Account created for {name}', {
                name: `${created.firstName} ${created.lastName}`,
              })}
            </p>
            <dl className="mt-2 grid gap-1 text-sm">
              <div className="flex justify-between gap-3">
                <dt className="text-base-content/70">{t('Email')}</dt>
                <dd className="font-mono">{created.email}</dd>
              </div>
              <div className="flex justify-between gap-3">
                <dt className="text-base-content/70">{t('Password')}</dt>
                <dd className="font-mono">{created.temporaryPassword}</dd>
              </div>
            </dl>
            <p className="mt-2 text-xs text-base-content/60">
              {t(
                'Give these to your employee now — the password is never shown again. They sign in on the normal sign-in page and can change it from Profile.',
              )}
            </p>
            <div className="mt-2 flex justify-end">
              <button type="button" className="btn btn-ghost btn-xs" onClick={copyCredentials}>
                {copied ? t('Copied') : t('Copy credentials')}
              </button>
            </div>
          </div>
        )}

        <div className="flex flex-col gap-3 border-t border-base-300 pt-4">
          <div role="tablist" className="tabs tabs-boxed w-fit">
            <button
              type="button"
              role="tab"
              className={`tab tab-sm ${mode === 'create' ? 'tab-active' : ''}`}
              aria-selected={mode === 'create'}
              onClick={() => setMode('create')}
            >
              {t('New account')}
            </button>
            <button
              type="button"
              role="tab"
              className={`tab tab-sm ${mode === 'link' ? 'tab-active' : ''}`}
              aria-selected={mode === 'link'}
              onClick={() => setMode('link')}
            >
              {t('Existing account')}
            </button>
          </div>

          {mode === 'create' ? (
            <form className="flex flex-col gap-2" onSubmit={handleCreate} noValidate>
              <div className="grid gap-2 sm:grid-cols-2">
                <TextField
                  id="employee-first-name"
                  label={t('First name')}
                  value={firstName}
                  onChange={setFirstName}
                  autoComplete="off"
                  disabled={addBusy}
                  required
                />
                <TextField
                  id="employee-last-name"
                  label={t('Last name')}
                  value={lastName}
                  onChange={setLastName}
                  autoComplete="off"
                  disabled={addBusy}
                  required
                />
              </div>
              <TextField
                id="employee-email"
                label={t('Email')}
                type="email"
                value={email}
                onChange={setEmail}
                placeholder="employee@example.com"
                autoComplete="off"
                hint={t('This is also the sign-in name you give your employee.')}
                disabled={addBusy}
                required
              />
              <TextField
                id="employee-password"
                label={t('Temporary password (optional)')}
                type="password"
                value={password}
                onChange={setPassword}
                autoComplete="new-password"
                hint={t(
                  'Leave empty and FastBip generates a strong one. At least 12 characters with a digit and a symbol.',
                )}
                disabled={addBusy}
              />
              <p className="text-xs text-base-content/60">
                {t(
                  "Staff accounts are created inside your business with the Employee role, so they only see their store's order pad — never your business settings.",
                )}
              </p>
              <div className="flex justify-end">
                <button type="submit" className="btn btn-primary btn-sm" disabled={addBusy}>
                  {addBusy ? (
                    <span className="loading loading-spinner loading-xs" />
                  ) : (
                    t('Create account')
                  )}
                </button>
              </div>
            </form>
          ) : (
            <form className="flex flex-col gap-2" onSubmit={handleLink}>
              <TextField
                id="employee-link-email"
                label={t('Link an account that already exists')}
                type="email"
                value={email}
                onChange={setEmail}
                placeholder="employee@example.com"
                hint={t(
                  'Only for accounts created by an administrator. Accounts you create here use the New account tab.',
                )}
                disabled={addBusy}
                required
              />
              <div className="flex justify-end">
                <button type="submit" className="btn btn-primary btn-sm" disabled={addBusy}>
                  {addBusy ? (
                    <span className="loading loading-spinner loading-xs" />
                  ) : (
                    t('Add employee')
                  )}
                </button>
              </div>
            </form>
          )}
        </div>
      </div>
    </Modal>
  )
}
