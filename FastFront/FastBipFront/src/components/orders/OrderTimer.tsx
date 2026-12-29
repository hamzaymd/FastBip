import { useEffect, useState } from 'react'
import { useI18n } from '../../i18n/i18nContext'
import type { OrderStatus } from '../../types/order'

/** Minutes an order may wait before the timer turns red. */
const WAIT_LIMIT_MINUTES = 10

/** Minutes a ready order may wait at the counter before the timer turns red. */
const READY_WAIT_LIMIT_MINUTES = 5

const SIZE_CLASS = {
  sm: 'text-xs',
  md: 'text-base',
  lg: 'text-4xl',
  xl: 'text-6xl',
} as const

function formatElapsed(totalSeconds: number): string {
  const seconds = Math.max(0, Math.floor(totalSeconds))
  const hours = Math.floor(seconds / 3600)
  const minutes = Math.floor((seconds % 3600) / 60)
  const rest = seconds % 60
  const pad = (value: number) => String(value).padStart(2, '0')

  return hours > 0 ? `${hours}:${pad(minutes)}:${pad(rest)}` : `${minutes}:${pad(rest)}`
}

interface OrderTimerProps {
  status: OrderStatus
  createdAt: string
  readyAt: string | null
  size?: keyof typeof SIZE_CLASS
  className?: string
}

/**
 * Live wait time of an active order. Pending and Preparing count from the
 * moment the order was taken; Ready counts from the moment it was marked ready.
 * The timer turns red once the wait passes its limit.
 */
export function OrderTimer({
  status,
  createdAt,
  readyAt,
  size = 'sm',
  className,
}: OrderTimerProps) {
  const { t } = useI18n()
  const [now, setNow] = useState(() => Date.now())
  const active = status === 'Pending' || status === 'Preparing' || status === 'Ready'

  useEffect(() => {
    if (!active) return

    const timer = window.setInterval(() => setNow(Date.now()), 1000)
    return () => window.clearInterval(timer)
  }, [active])

  if (!active) return null

  const startValue = status === 'Ready' && readyAt ? readyAt : createdAt
  const start = Date.parse(startValue)
  const elapsedSeconds = Number.isNaN(start) ? 0 : (now - start) / 1000
  const limitSeconds =
    (status === 'Ready' ? READY_WAIT_LIMIT_MINUTES : WAIT_LIMIT_MINUTES) * 60
  const late = elapsedSeconds > limitSeconds
  const text = formatElapsed(elapsedSeconds)

  return (
    <span
      className={`font-mono tabular-nums ${SIZE_CLASS[size]} ${
        late ? 'font-bold text-error' : 'text-base-content/70'
      } ${className ?? ''}`}
      title={late ? t('Waiting too long') : t('Waiting time')}
      aria-label={`${t('Waiting time')}: ${text}`}
    >
      {text}
    </span>
  )
}
