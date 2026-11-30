import { useState } from 'react'
import type { FormEvent } from 'react'
import { getErrorMessages } from '../../services/apiClient'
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
  label = 'Name',
  initialName = '',
  submitLabel,
  hint,
  onSubmit,
  onCancel,
}: NameFormProps) {
  const [name, setName] = useState(initialName)
  const [busy, setBusy] = useState(false)
  const [errors, setErrors] = useState<string[] | null>(null)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const trimmed = name.trim()

    if (!trimmed) {
      setErrors([`${label} is required.`])
      return
    }
    if (trimmed.length > 200) {
      setErrors([`${label} must be 200 characters or fewer.`])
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
        label={label}
        value={name}
        onChange={setName}
        hint={hint}
        required
        disabled={busy}
      />
      <div className="flex justify-end gap-2">
        {onCancel && (
          <button type="button" className="btn btn-ghost btn-sm" onClick={onCancel} disabled={busy}>
            Cancel
          </button>
        )}
        <button type="submit" className="btn btn-primary btn-sm" disabled={busy}>
          {busy ? <span className="loading loading-spinner loading-xs" /> : submitLabel}
        </button>
      </div>
    </form>
  )
}
