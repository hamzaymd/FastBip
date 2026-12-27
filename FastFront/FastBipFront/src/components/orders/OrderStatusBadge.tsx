import { useI18n } from '../../i18n/i18nContext'

const STATUS_CLASS: Record<string, string> = {
  Pending: 'badge-warning',
  Preparing: 'badge-info',
  Ready: 'badge-success',
  Completed: 'badge-neutral',
  Cancelled: 'badge-error',
}

export function OrderStatusBadge({ status }: { status: string }) {
  const { t } = useI18n()

  return (
    <span className={`badge badge-md font-semibold ${STATUS_CLASS[status] ?? 'badge-ghost'}`}>
      {t(status)}
    </span>
  )
}
