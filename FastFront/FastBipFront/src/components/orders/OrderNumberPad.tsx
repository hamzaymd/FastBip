import { useI18n } from '../../i18n/i18nContext'

// FastBip range only: physical Bippers use 1–20, so 101–130 never collide.
const NUMBER_MIN = 101
const NUMBER_MAX = 130

const CELLS: number[] = Array.from(
  { length: NUMBER_MAX - NUMBER_MIN + 1 },
  (_, index) => NUMBER_MIN + index,
)

interface OrderNumberPadProps {
  /** Numbers the API reports as free for the selected store. */
  available: number[]
  value: string
  onChange: (value: string) => void
  disabled?: boolean
  loading?: boolean
}

/**
 * Calculator-style keypad for taking an order number.
 * Free numbers are tappable; number in use are struck through, and the
 * unavailable ones are also listed underneath the pad.
 */
export function OrderNumberPad({
  available,
  value,
  onChange,
  disabled = false,
  loading = false,
}: OrderNumberPadProps) {
  const { t } = useI18n()

  if (loading) {
    return (
      <div className="grid grid-cols-5 gap-2 sm:grid-cols-10" aria-hidden="true">
        {CELLS.map((number) => (
          <div key={number} className="skeleton h-12 rounded-field" />
        ))}
      </div>
    )
  }

  const availableSet = new Set(available)
  const unavailable = CELLS.filter((number) => !availableSet.has(number))

  return (
    <div className="flex flex-col gap-3">
      <div
        className="grid grid-cols-5 gap-2 sm:grid-cols-10"
        role="group"
        aria-label={t('Order numbers 101 to 130')}
      >
        {CELLS.map((number) => {
          const isAvailable = availableSet.has(number)
          const isSelected = value === String(number)

          return (
            <button
              key={number}
              type="button"
              className={`btn h-12 font-mono text-lg tabular-nums sm:text-base ${
                isSelected ? 'btn-primary' : 'btn-outline'
              } ${isAvailable ? '' : 'border-base-300 text-base-content/30 line-through'}`}
              onClick={() => onChange(String(number))}
              disabled={disabled || !isAvailable}
              aria-pressed={isSelected}
              aria-label={
                isAvailable
                  ? t('Order number {number}', { number: number })
                  : t('Order number {number} in use', { number: number })
              }
            >
              {number}
            </button>
          )
        })}
      </div>

      <p className="text-xs text-base-content/60">
        {loading
          ? t('Loading numbers…')
          : unavailable.length === 0
            ? t('All numbers 101–130 are free at this store.')
            : t('Unavailable: {list}', { list: unavailable.join(', ') })}
      </p>
    </div>
  )
}
