import type { OrderStatus } from '../../types/order'
import { useI18n } from '../../i18n/i18nContext'
import { nextActionForStatus } from './orderStatusActions'

const SIZE_CLASS = {
  md: 'min-h-14 text-lg',
  lg: 'min-h-16 text-xl',
  xl: 'min-h-24 text-3xl',
} as const

interface NextStatusButtonProps {
  status: OrderStatus
  /** Target currently being sent for this order, when any. */
  busy: OrderStatus | null
  disabled?: boolean
  size?: keyof typeof SIZE_CLASS
  className?: string
  onAction: (target: OrderStatus) => void
}

/**
 * The one big button that moves an order to its next step
 * (Pending → Preparing → Ready → Completed). Cancel and QR stay elsewhere.
 */
export function NextStatusButton({
  status,
  busy,
  disabled = false,
  size = 'md',
  className,
  onAction,
}: NextStatusButtonProps) {
  const { t } = useI18n()
  const action = nextActionForStatus(status)

  if (!action) return null

  return (
    <button
      type="button"
      className={`btn w-full ${action.className} ${SIZE_CLASS[size]} font-bold shadow-sm ${className ?? ''}`}
      onClick={() => onAction(action.target)}
      disabled={disabled || busy !== null}
    >
      {busy === action.target ? (
        <span className="loading loading-spinner loading-lg" />
      ) : (
        t(action.label)
      )}
    </button>
  )
}
