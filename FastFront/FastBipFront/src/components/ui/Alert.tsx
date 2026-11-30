import type { ReactNode } from 'react'

type AlertVariant = 'error' | 'success' | 'warning' | 'info'

const VARIANT_CLASS: Record<AlertVariant, string> = {
  error: 'alert-error',
  success: 'alert-success',
  warning: 'alert-warning',
  info: 'alert-info',
}

interface AlertProps {
  variant?: AlertVariant
  messages?: string[] | null
  children?: ReactNode
}

export function Alert({ variant = 'error', messages, children }: AlertProps) {
  const hasMessages = Boolean(messages && messages.length > 0)
  if (!hasMessages && !children) return null

  return (
    <div
      className={`alert ${VARIANT_CLASS[variant]} text-sm`}
      role={variant === 'error' ? 'alert' : 'status'}
    >
      <div className="flex flex-col gap-1">
        {messages?.map((message, index) => (
          <span key={`${index}-${message}`}>{message}</span>
        ))}
        {children}
      </div>
    </div>
  )
}
