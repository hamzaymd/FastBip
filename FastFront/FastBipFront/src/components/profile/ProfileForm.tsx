import { useState } from 'react'
import type { FormEvent } from 'react'
import { getErrorMessages } from '../../services/apiClient'
import { useI18n } from '../../i18n/I18nProvider'
import type { UpdateProfileRequest } from '../../types/user'
import { Alert } from '../ui/Alert'
import { TextField } from '../ui/TextField'

interface ProfileFormProps {
  initialFirstName: string
  initialLastName: string
  initialEmail: string
  onSubmit: (payload: UpdateProfileRequest) => Promise<void>
}

export function ProfileForm({
  initialFirstName,
  initialLastName,
  initialEmail,
  onSubmit,
}: ProfileFormProps) {
  const { t } = useI18n()
  const [firstName, setFirstName] = useState(initialFirstName)
  const [lastName, setLastName] = useState(initialLastName)
  const [email, setEmail] = useState(initialEmail)
  const [busy, setBusy] = useState(false)
  const [errors, setErrors] = useState<string[] | null>(null)
  const [success, setSuccess] = useState<string | null>(null)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()

    const trimmedFirstName = firstName.trim()
    const trimmedLastName = lastName.trim()
    const trimmedEmail = email.trim()

    const validation: string[] = []
    if (!trimmedFirstName) validation.push(t('First name is required.'))
    if (!trimmedLastName) validation.push(t('Last name is required.'))
    if (trimmedEmail && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(trimmedEmail)) {
      validation.push(t('Enter a valid email address.'))
    }

    if (validation.length > 0) {
      setErrors(validation)
      setSuccess(null)
      return
    }

    setBusy(true)
    setErrors(null)
    setSuccess(null)
    try {
      await onSubmit({
        firstName: trimmedFirstName,
        lastName: trimmedLastName,
        email: trimmedEmail || null,
      })
      setSuccess(t('Profile updated.'))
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
      <div className="grid gap-3 sm:grid-cols-2">
        <TextField
          id="profile-first-name"
          label={t('First name')}
          value={firstName}
          onChange={setFirstName}
          autoComplete="given-name"
          required
          disabled={busy}
        />
        <TextField
          id="profile-last-name"
          label={t('Last name')}
          value={lastName}
          onChange={setLastName}
          autoComplete="family-name"
          required
          disabled={busy}
        />
      </div>
      <TextField
        id="profile-email"
        label={t('Email')}
        type="email"
        value={email}
        onChange={setEmail}
        autoComplete="email"
        hint={t(
          'Changing the email updates your account, but your current session keeps the old value until you sign in again.',
        )}
        disabled={busy}
      />
      <div className="flex justify-end">
        <button type="submit" className="btn btn-primary btn-sm" disabled={busy}>
          {busy ? <span className="loading loading-spinner loading-xs" /> : t('Save profile')}
        </button>
      </div>
    </form>
  )
}
