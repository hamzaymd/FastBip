import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useNavigate } from '@tanstack/react-router'
import { getErrorMessages } from '../services/apiClient'
import { useAuth } from '../hooks/useAuth'
import { useI18n } from '../i18n/I18nProvider'
import { Alert } from '../components/ui/Alert'
import { TextField } from '../components/ui/TextField'
import { AuthLayout } from '../components/layout/AuthLayout'
import { DEMO_MODE } from '../config/demo'

// The demo image seeds this account, so a portfolio visitor can sign in without
// reading any documentation.
const DEMO_EMAIL = 'demo@fastbip.dev'
const DEMO_PASSWORD = 'DemoFastBip!2026'

export function LoginPage() {
  const { login, isAuthenticated } = useAuth()
  const { t } = useI18n()
  const navigate = useNavigate()
  const [identifier, setIdentifier] = useState('')
  const [password, setPassword] = useState('')
  const [errors, setErrors] = useState<string[] | null>(null)
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    if (isAuthenticated) void navigate({ to: '/', replace: true })
  }, [isAuthenticated, navigate])

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const trimmedIdentifier = identifier.trim()

    if (!trimmedIdentifier || !password) {
      setErrors([t('Enter your email or username and your password.')])
      return
    }

    setBusy(true)
    setErrors(null)
    try {
      // LoginDTO accepts email or username, never both.
      await login(
        trimmedIdentifier.includes('@')
          ? { email: trimmedIdentifier, password }
          : { username: trimmedIdentifier, password },
      )
      await navigate({ to: '/', replace: true })
    } catch (error) {
      setErrors(getErrorMessages(error))
    } finally {
      setBusy(false)
    }
  }

  return (
    <AuthLayout
      title={t('Sign in')}
      subtitle={t('Open your workspace with your email or username.')}
      footer={
        <>
          {t('No account yet?')}{' '}
          <Link to="/register" className="link link-primary">
            {t('Create one')}
          </Link>
        </>
      }
    >
      <form className="flex flex-col gap-3" onSubmit={handleSubmit} noValidate>
        <Alert messages={errors} />
        {DEMO_MODE && (
          <div className="rounded-box border border-base-300 bg-base-200 p-3 text-sm">
            <p className="font-semibold">{t('Demo workspace')}</p>
            <p className="text-xs opacity-70">
              {DEMO_EMAIL} · {DEMO_PASSWORD}
            </p>
            <button
              type="button"
              className="btn btn-xs mt-2"
              onClick={() => {
                setIdentifier(DEMO_EMAIL)
                setPassword(DEMO_PASSWORD)
              }}
            >
              {t('Fill demo credentials')}
            </button>
          </div>
        )}
        <TextField
          id="login-identifier"
          label={t('Email or username')}
          value={identifier}
          onChange={setIdentifier}
          autoComplete="username"
          required
          disabled={busy}
        />
        <TextField
          id="login-password"
          label={t('Password')}
          type="password"
          value={password}
          onChange={setPassword}
          autoComplete="current-password"
          required
          disabled={busy}
        />
        <div className="flex justify-end">
          <Link to="/forgot-password" className="link link-hover text-xs">
            {t('Forgot password?')}
          </Link>
        </div>
        <button type="submit" className="btn btn-primary" disabled={busy}>
          {busy ? <span className="loading loading-spinner loading-sm" /> : t('Sign in')}
        </button>
      </form>
    </AuthLayout>
  )
}
