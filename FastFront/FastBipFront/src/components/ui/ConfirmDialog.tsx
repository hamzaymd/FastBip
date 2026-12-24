import { useI18n } from '../../i18n/I18nProvider'
import { Alert } from './Alert'
import { Modal } from './Modal'

interface ConfirmDialogProps {
  open: boolean
  title: string
  description: string
  confirmLabel?: string
  busy?: boolean
  error?: string | null
  onCancel: () => void
  onConfirm: () => void
}

export function ConfirmDialog({
  open,
  title,
  description,
  confirmLabel,
  busy,
  error,
  onCancel,
  onConfirm,
}: ConfirmDialogProps) {
  const { t } = useI18n()

  return (
    <Modal
      open={open}
      title={title}
      onClose={onCancel}
      footer={
        <>
          <button type="button" className="btn btn-ghost btn-sm" onClick={onCancel} disabled={busy}>
            {t('Cancel')}
          </button>
          <button type="button" className="btn btn-error btn-sm" onClick={onConfirm} disabled={busy}>
            {busy ? (
              <span className="loading loading-spinner loading-xs" />
            ) : (
              t(confirmLabel ?? 'Confirm')
            )}
          </button>
        </>
      }
    >
      <p className="text-sm text-base-content/70">{description}</p>
      {error && <Alert messages={[error]} />}
    </Modal>
  )
}
