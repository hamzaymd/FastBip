import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useNavigate } from '@tanstack/react-router'
import { getErrorMessages } from '../services/apiClient'
import { useAuth } from '../hooks/useAuth'
import { useI18n } from '../i18n/I18nProvider'
import { localizeServerText } from '../i18n/messages'
import { Alert } from '../components/ui/Alert'
import { TextField } from '../components/ui/TextField'
import { AuthLayout } from '../components/layout/AuthLayout'

export function RegisterPage() {
  const { register, isAuthenticated } = useAuth()
  const { t } = useI18n()
  const navigate = useNavigate()
  const [firstName, setFirstName] = useState('')
  const [lastName, setLastName] = useState('')
  const [businessName, setBusinessName] = useState('')
  const [email, setEmail] = useState('')
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const [confirmPassword, setConfirmPassword] = useState('')
  const [errors, setErrors] = useState<string[] | null>(null)
  const [busy, setBusy] = useState(false)
  const [success, setSuccess] = useState<string | null>(null)

  useEffect(() => {
    if (isAuthenticated) void navigate({ to: '/', replace: true })
  }, [isAuthenticated, navigate])

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setSuccess(null)

    const trimmedFirstName = firstName.trim()
    const trimmedLastName = lastName.trim()
    const trimmedEmail = email.trim()
    const trimmedUsername = username.trim()

    // Keep in sync with the Identity password policy configured in Program.cs.
    const validation: string[] = []
    if (!trimmedFirstName) validation.push(t('First name is required.'))
    if (!trimmedLastName) validation.push(t('Last name is required.'))
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(trimmedEmail)) {
      validation.push(t('Enter a valid email address.'))
    }
    if (trimmedUsername.length < 3) {
      validation.push(t('The username must be at least 3 characters long.'))
    }
    if (password.length < 12) {
      validation.push(t('The password must be at least 12 characters long.'))
    }
    if (!/\d/.test(password)) validation.push(t('The password must contain a digit.'))
    if (!/[^A-Za-z0-9]/.test(password)) {
      validation.push(t('The password must contain a non-alphanumeric character.'))
    }
    if (password !== confirmPassword) validation.push(t('The passwords do not match.'))

    if (validation.length > 0) {
      setErrors(validation)
      return
    }

    setBusy(true)
    setErrors(null)
    try {
      const trimmedBusiness = businessName.trim()
      const message = await register({
        firstName: trimmedFirstName,
        lastName: trimmedLastName,
        email: trimmedEmail,
        username: trimmedUsername,
        password,
        // Optional: the backend names the workspace after the owner when empty.
        ...(trimmedBusiness ? { businessName: trimmedBusiness } : {}),
      })
      setSuccess(message ? localizeServerText(message) : t('Registration successful.'))
    } catch (error) {
      setErrors(getErrorMessages(error))
    } finally {
      setBusy(false)
    }
  }

  return (
    <AuthLayout
      wide
      title={t('Create your account')}
      subtitle={t(
        'New accounts start as the business owner. You can create your business after signing in.',
      )}
      footer={
        <>
          {t('Already registered?')}{' '}
          <Link to="/login" className="link link-primary">
            {t('Sign in')}
          </Link>
        </>
      }
    >
      {success ? (
        <div className="flex flex-col gap-4">
          <Alert variant="success" messages={[success, t('Sign in to continue.')]} />
          <Link to="/login" className="btn btn-primary">
            {t('Go to sign in')}
          </Link>
        </div>
      ) : (
        <form className="flex flex-col gap-3" onSubmit={handleSubmit} noValidate>
          <Alert messages={errors} />
          {/* Signup always creates the business owner, so staff are onboarded by their
              manager instead (Stores → Employees → New account). */}
          <p className="rounded-box bg-base-200 px-3 py-2 text-xs text-base-content/70">
            {t(
              'Joining a team as an employee? Your manager creates your account and gives you the password — you do not need to sign up here.',
            )}
          </p>
          <div className="grid gap-3 sm:grid-cols-2">
            <TextField
              id="register-first-name"
              label={t('First name')}
              value={firstName}
              onChange={setFirstName}
              autoComplete="given-name"
              required
              disabled={busy}
            />
            <TextField
              id="register-last-name"
              label={t('Last name')}
              value={lastName}
              onChange={setLastName}
              autoComplete="family-name"
              required
              disabled={busy}
            />
          </div>
          <TextField
            id="register-business-name"
            label={t('Business name (optional)')}
            value={businessName}
            onChange={setBusinessName}
            autoComplete="organization"
            hint={t('Your workspace name. You can change it later.')}
            disabled={busy}
          />
          <TextField
            id="register-email"
            label={t('Email')}
            type="email"
            value={email}
            onChange={setEmail}
            autoComplete="email"
            required
            disabled={busy}
          />
          <TextField
            id="register-username"
            label={t('Username')}
            value={username}
            onChange={setUsername}
            autoComplete="username"
            required
            disabled={busy}
          />
          <TextField
            id="register-password"
            label={t('Password')}
            type="password"
            value={password}
            onChange={setPassword}
            autoComplete="new-password"
            hint={t('At least 12 characters, with a digit and a symbol.')}
            required
            disabled={busy}
          />
          <TextField
            id="register-confirm-password"
            label={t('Confirm password')}
            type="password"
            value={confirmPassword}
            onChange={setConfirmPassword}
            autoComplete="new-password"
            required
            disabled={busy}
          />
          <button type="submit" className="btn btn-primary" disabled={busy}>
            {busy ? <span className="loading loading-spinner loading-sm" /> : t('Create account')}
          </button>
        </form>
      )}
    </AuthLayout>
  )
}
