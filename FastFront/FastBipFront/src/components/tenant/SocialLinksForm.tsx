import { useId, useState } from 'react'
import type { FormEvent } from 'react'
import { getErrorMessages } from '../../services/apiClient'
import { tenantService } from '../../services/tenantService'
import { useI18n } from '../../i18n/i18nContext'

interface SocialLinksFormProps {
  /** Omit for the signed-in owner's own workspace; set it for an admin edit. */
  tenantId?: string
  initialWebsiteUrl?: string | null
  initialInstagramUrl?: string | null
  onSaved?: () => void
  onCancel?: () => void
}

/**
 * Website and Instagram links for one workspace. Both links appear as buttons
 * on the customer order pages; an empty field hides its button.
 */
export function SocialLinksForm({
  tenantId,
  initialWebsiteUrl,
  initialInstagramUrl,
  onSaved,
  onCancel,
}: SocialLinksFormProps) {
  const { t } = useI18n()
  const id = useId()
  const [websiteUrl, setWebsiteUrl] = useState(initialWebsiteUrl ?? '')
  const [instagramUrl, setInstagramUrl] = useState(initialInstagramUrl ?? '')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setBusy(true)
    setError(null)
    setNotice(null)

    try {
      await tenantService.updateSocialLinks(
        { websiteUrl: websiteUrl.trim(), instagramUrl: instagramUrl.trim() },
        tenantId,
      )
      setNotice(t('Links updated.'))
      onSaved?.()
    } catch (err) {
      setError(getErrorMessages(err).join(' '))
    } finally {
      setBusy(false)
    }
  }

  return (
    <form
      className="flex flex-col gap-3 rounded-box border border-base-300 p-3"
      onSubmit={handleSubmit}
      noValidate
    >
      <div>
        <p className="text-sm font-semibold">{t('Follow buttons')}</p>
        <p className="mt-0.5 text-xs text-base-content/60">
          {t(
            'Shown on the customer order pages. Leave a field empty to hide its button.',
          )}
        </p>
      </div>

      <div className="flex flex-col gap-1">
        <label className="text-sm font-medium" htmlFor={`${id}-website`}>
          {t('Website link')}
        </label>
        <input
          id={`${id}-website`}
          className="input w-full"
          type="url"
          inputMode="url"
          autoComplete="url"
          placeholder="https://example.com"
          value={websiteUrl}
          disabled={busy}
          onChange={(event) => setWebsiteUrl(event.target.value)}
        />
      </div>

      <div className="flex flex-col gap-1">
        <label className="text-sm font-medium" htmlFor={`${id}-instagram`}>
          {t('Instagram link')}
        </label>
        <input
          id={`${id}-instagram`}
          className="input w-full"
          type="url"
          inputMode="url"
          autoComplete="url"
          placeholder="https://www.instagram.com/yourname/"
          value={instagramUrl}
          disabled={busy}
          onChange={(event) => setInstagramUrl(event.target.value)}
        />
      </div>

      {error && <p className="text-xs text-error">{error}</p>}
      {notice && <p className="text-xs text-success">{notice}</p>}

      <div className="flex flex-wrap gap-2">
        <button type="submit" className="btn btn-primary btn-sm" disabled={busy}>
          {busy ? <span className="loading loading-spinner loading-xs" /> : t('Save links')}
        </button>
        {onCancel && (
          <button
            type="button"
            className="btn btn-ghost btn-sm"
            onClick={onCancel}
            disabled={busy}
          >
            {t('Cancel')}
          </button>
        )}
      </div>
    </form>
  )
}
