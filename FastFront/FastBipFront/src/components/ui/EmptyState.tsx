import type { ReactNode } from 'react'

interface EmptyStateProps {
  title: string
  description?: string
  action?: ReactNode
}

export function EmptyState({ title, description, action }: EmptyStateProps) {
  return (
    <div className="card border border-dashed border-base-300 bg-base-100">
      <div className="card-body items-center gap-2 py-10 text-center">
        <h2 className="card-title text-base">{title}</h2>
        {description && <p className="max-w-md text-sm text-base-content/70">{description}</p>}
        {action && <div className="mt-2">{action}</div>}
      </div>
    </div>
  )
}
