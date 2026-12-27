import type { OrderStatus } from '../../types/order'

export interface StatusAction {
  target: OrderStatus
  label: string
  className: string
}

/** Mirrors the transitions allowed by OrderService.IsTransitionAllowed. */
export function actionsForStatus(status: OrderStatus): StatusAction[] {
  switch (status) {
    case 'Pending':
      return [
        { target: 'Preparing', label: 'Preparing', className: 'btn-info' },
        { target: 'Ready', label: 'Mark ready', className: 'btn-success' },
        { target: 'Cancelled', label: 'Cancel', className: 'btn-error' },
      ]
    case 'Preparing':
      return [
        { target: 'Ready', label: 'Mark ready', className: 'btn-success' },
        { target: 'Cancelled', label: 'Cancel', className: 'btn-error' },
      ]
    case 'Ready':
      return [{ target: 'Completed', label: 'Completed', className: 'btn-neutral' }]
    default:
      return []
  }
}
