import { useState } from 'react'
import type { FormEvent } from 'react'
import { getErrorMessages } from '../../services/apiClient'
import { useI18n } from '../../i18n/I18nProvider'
import type { ChangePasswordRequest } from '../../types/user'
import { Alert } from '../ui/Alert'
import { TextField } from '../ui/TextField'

interface ChangePasswordFormProps {
  /** Resolves with the API's success message. */
  onSubmit: (payload: ChangePasswordRequest) => Promise<string>
}

export function ChangePasswordForm({ onSubmit }: ChangePasswordFormProps) {
  const { t } = useI18n()
  const [currentPassword, setCurrentPassword] = useState('')
  const [newPassword, setNewPassword] = useState('')
  const [confirmPassword, setConfirmPassword] = useState('')
  const [busy, setBusy] = useState(false)
  const [errors, setErrors] = useState<string[] | null>(null)
  const [success, setSuccess] = useState<string | null>(null)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setSuccess(null)

    // Keep in sync with the Identity password policy configured in Program.cs.
    const validation: string[] = []
    if (!currentPassword) validation.push(t('Current password is required.'))
    if (newPassword.length < 12) {
      validation.push(t('The new password must be at least 12 characters long.'))
    }
    if (!/\d/.test(newPassword)) {
      validation.push(t('The new password must contain a digit.'))
    }
    if (!/[^A-Za-z0-9]/.test(newPassword)) {
      validation.push(t('The new password must contain a non-alphanumeric character.'))
    }
    if (newPassword !== confirmPassword) {
      validation.push(t('The new passwords do not match.'))
    }

    if (validation.length > 0) {
      setErrors(validation)
      return
    }

    setBusy(true)
    setErrors(null)
    try {
      const message = await onSubmit({
        currentPassword,
        newPassword,
        confirmNewPassword: confirmPassword,
      })
      setSuccess(message)
      setCurrentPassword('')
      setNewPassword('')
      setConfirmPassword('')
    } catch (error) {
      setErrors(getErrorMessages(error))
    } finally {
      setBusy(false)
    }
  }

  return (
    <form className="flex flex-col gap-3" onSubmit={handleSubmit} noValidate>
      <Alert messages={errors} />
      {success && <Alert variant="success" messages={[success]} />}
      <TextField
        id="password-current"
        label={t('Current password')}
        type="password"
        value={currentPassword}
        onChange={setCurrentPassword}
        autoComplete="current-password"
        required
        disabled={busy}
      />
      <div className="grid gap-3 sm:grid-cols-2">
        <TextField
          id="password-new"
          label={t('New password')}
          type="password"
          value={newPassword}
          onChange={setNewPassword}
          autoComplete="new-password"
          hint={t('At least 12 characters, with a digit and a symbol.')}
          required
          disabled={busy}
        />
        <TextField
          id="password-confirm"
          label={t('Confirm new password')}
          type="password"
          value={confirmPassword}
          onChange={setConfirmPassword}
          autoComplete="new-password"
          required
          disabled={busy}
        />
      </div>
      <div className="flex justify-end">
        <button type="submit" className="btn btn-primary btn-sm" disabled={busy}>
          {busy ? (
            <span className="loading loading-spinner loading-xs" />
          ) : (
            t('Change password')
          )}
        </button>
      </div>
    </form>
  )
}
