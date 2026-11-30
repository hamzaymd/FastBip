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
        { target: 'Preparing', label: 'Preparing', className: 'btn-info btn-outline' },
        { target: 'Ready', label: 'Mark ready', className: 'btn-success btn-outline' },
        { target: 'Cancelled', label: 'Cancel', className: 'btn-error btn-outline' },
      ]
    case 'Preparing':
      return [
        { target: 'Ready', label: 'Mark ready', className: 'btn-success btn-outline' },
        { target: 'Cancelled', label: 'Cancel', className: 'btn-error btn-outline' },
      ]
    case 'Ready':
      return [{ target: 'Completed', label: 'Completed', className: 'btn-neutral btn-outline' }]
    default:
      return []
  }
}
