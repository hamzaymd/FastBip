import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link } from '@tanstack/react-router'
import { getErrorMessages } from '../services/apiClient'
import { authService } from '../services/authService'
import { useI18n } from '../i18n/I18nProvider'
import { Alert } from '../components/ui/Alert'
import { TextField } from '../components/ui/TextField'
import { AuthLayout } from '../components/layout/AuthLayout'

/** Email and token arrive in the query string of the emailed link. */
function readLinkParams() {
  const params = new URLSearchParams(window.location.search)
  return {
    email: params.get('email') ?? '',
    token: params.get('token') ?? '',
  }
}

export function ResetPasswordPage() {
  const { t } = useI18n()
  const [link] = useState(readLinkParams)
  const [email, setEmail] = useState(link.email)
  const [newPassword, setNewPassword] = useState('')
  const [confirmPassword, setConfirmPassword] = useState('')
  const [errors, setErrors] = useState<string[] | null>(null)
  const [done, setDone] = useState(false)
  const [busy, setBusy] = useState(false)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()

    // Keep in sync with the Identity password policy configured in Program.cs.
    const validation: string[] = []
    if (!email.trim()) validation.push(t('Email is required.'))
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
      await authService.resetPassword({
        email: email.trim(),
        token: link.token,
        newPassword,
      })
      setDone(true)
    } catch (error) {
      setErrors(getErrorMessages(error))
    } finally {
      setBusy(false)
    }
  }

  return (
    <AuthLayout
      title={t('Choose a new password')}
      subtitle={t(
        'Enter your new password twice. The link works once and expires after 1 hour.',
      )}
      footer={
        <Link to="/login" className="link link-primary">
          {t('Back to sign in')}
        </Link>
      }
    >
      {done ? (
        <div className="flex flex-col gap-4">
          <Alert
            variant="success"
            messages={[t('Your password has been changed. Sign in with your new password.')]}
          />
          <Link to="/login" className="btn btn-primary">
            {t('Go to sign in')}
          </Link>
        </div>
      ) : !link.token ? (
        <div className="flex flex-col gap-4">
          <Alert messages={[t('This reset link is invalid. Request a new one.')]} />
          <Link to="/forgot-password" className="btn btn-primary">
            {t('Request a new link')}
          </Link>
        </div>
      ) : (
        <form className="flex flex-col gap-3" onSubmit={handleSubmit} noValidate>
          <Alert messages={errors} />
          <TextField
            id="reset-email"
            label={t('Email')}
            type="email"
            value={email}
            onChange={setEmail}
            autoComplete="email"
            required
            disabled={busy}
          />
          <TextField
            id="reset-password"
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
            id="reset-confirm"
            label={t('Confirm new password')}
            type="password"
            value={confirmPassword}
            onChange={setConfirmPassword}
            autoComplete="new-password"
            required
            disabled={busy}
          />
          <button type="submit" className="btn btn-primary" disabled={busy}>
            {busy ? (
              <span className="loading loading-spinner loading-sm" />
            ) : (
              t('Save new password')
            )}
          </button>
        </form>
      )}
    </AuthLayout>
  )
}
