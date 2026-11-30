const STATUS_CLASS: Record<string, string> = {
  Pending: 'badge-warning',
  Preparing: 'badge-info',
  Ready: 'badge-success',
  Completed: 'badge-neutral',
  Cancelled: 'badge-error',
}

export function OrderStatusBadge({ status }: { status: string }) {
  return <span className={`badge ${STATUS_CLASS[status] ?? 'badge-ghost'}`}>{status}</span>
}
