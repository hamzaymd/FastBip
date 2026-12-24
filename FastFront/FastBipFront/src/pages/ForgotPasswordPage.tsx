import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link } from '@tanstack/react-router'
import { getErrorMessages } from '../services/apiClient'
import { authService } from '../services/authService'
import { useI18n } from '../i18n/I18nProvider'
import { Alert } from '../components/ui/Alert'
import { TextField } from '../components/ui/TextField'
import { AuthLayout } from '../components/layout/AuthLayout'

export function ForgotPasswordPage() {
  const { t, language } = useI18n()
  const [email, setEmail] = useState('')
  const [errors, setErrors] = useState<string[] | null>(null)
  const [sent, setSent] = useState(false)
  const [busy, setBusy] = useState(false)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const trimmed = email.trim()

    if (!trimmed || !trimmed.includes('@')) {
      setErrors([t('Enter a valid email address.')])
      return
    }

    setBusy(true)
    setErrors(null)
    try {
      await authService.forgotPassword({ email: trimmed, language })
      setSent(true)
    } catch (error) {
      setErrors(getErrorMessages(error))
    } finally {
      setBusy(false)
    }
  }

  return (
    <AuthLayout
      title={t('Forgot password')}
      subtitle={t('Enter your email address and we will send you a link to choose a new password.')}
      footer={
        <Link to="/login" className="link link-primary">
          {t('Back to sign in')}
        </Link>
      }
    >
      {sent ? (
        <div className="flex flex-col gap-4">
          <Alert
            variant="success"
            messages={[t('Check your inbox and follow the link. The link works for 1 hour.')]}
          />
          <Link to="/login" className="btn btn-primary">
            {t('Back to sign in')}
          </Link>
        </div>
      ) : (
        <form className="flex flex-col gap-3" onSubmit={handleSubmit} noValidate>
          <Alert messages={errors} />
          <TextField
            id="forgot-email"
            label={t('Email')}
            type="email"
            value={email}
            onChange={setEmail}
            autoComplete="email"
            required
            disabled={busy}
          />
          <button type="submit" className="btn btn-primary" disabled={busy}>
            {busy ? <span className="loading loading-spinner loading-sm" /> : t('Send reset link')}
          </button>
        </form>
      )}
    </AuthLayout>
  )
}
