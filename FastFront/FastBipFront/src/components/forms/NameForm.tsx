import { useState } from 'react'
import type { FormEvent } from 'react'
import { getErrorMessages } from '../../services/apiClient'
import { useI18n } from '../../i18n/I18nProvider'
import { Alert } from '../ui/Alert'
import { TextField } from '../ui/TextField'

interface NameFormProps {
  idPrefix: string
  label?: string
  initialName?: string
  submitLabel: string
  hint?: string
  onSubmit: (name: string) => Promise<void>
  onCancel?: () => void
}

/**
 * Shared form for the DTOs that only carry a name: Store, Tenant (create,
 * self-service and update). Errors from the API are displayed inline.
 */
export function NameForm({
  idPrefix,
  label,
  initialName = '',
  submitLabel,
  hint,
  onSubmit,
  onCancel,
}: NameFormProps) {
  const { t } = useI18n()
  const fieldLabel = label ?? t('Name')
  const [name, setName] = useState(initialName)
  const [busy, setBusy] = useState(false)
  const [errors, setErrors] = useState<string[] | null>(null)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const trimmed = name.trim()

    if (!trimmed) {
      setErrors([t('{label} is required.', { label: fieldLabel })])
      return
    }
    if (trimmed.length > 200) {
      setErrors([t('{label} must be 200 characters or fewer.', { label: fieldLabel })])
      return
    }

    setBusy(true)
    setErrors(null)
    try {
      await onSubmit(trimmed)
    } catch (error) {
      setErrors(getErrorMessages(error))
    } finally {
      setBusy(false)
    }
  }

  return (
    <form className="flex flex-col gap-3" onSubmit={handleSubmit} noValidate>
      <Alert messages={errors} />
      <TextField
        id={`${idPrefix}-name`}
        label={fieldLabel}
        value={name}
        onChange={setName}
        hint={hint}
        required
        disabled={busy}
      />
      <div className="flex justify-end gap-2">
        {onCancel && (
          <button type="button" className="btn btn-ghost btn-sm" onClick={onCancel} disabled={busy}>
            {t('Cancel')}
          </button>
        )}
        <button type="submit" className="btn btn-primary btn-sm" disabled={busy}>
          {busy ? <span className="loading loading-spinner loading-xs" /> : submitLabel}
        </button>
      </div>
    </form>
  )
}
