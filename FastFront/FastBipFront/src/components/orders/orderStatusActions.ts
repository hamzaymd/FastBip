import type { OrderStatus } from '../../types/order'

export interface StatusAction {
  target: OrderStatus
  label: string
  className: string
  /** True for the next step: the one big button on phones and the kitchen screen. */
  primary?: boolean
}

/** Mirrors the transitions allowed by OrderService.IsTransitionAllowed. */
export function actionsForStatus(status: OrderStatus): StatusAction[] {
  switch (status) {
    case 'Pending':
      return [
        { target: 'Preparing', label: 'Start preparing', className: 'btn-info', primary: true },
        { target: 'Ready', label: 'Mark ready', className: 'btn-success' },
        { target: 'Cancelled', label: 'Cancel', className: 'btn-error' },
      ]
    case 'Preparing':
      return [
        { target: 'Ready', label: 'Mark ready', className: 'btn-success', primary: true },
        { target: 'Cancelled', label: 'Cancel', className: 'btn-error' },
      ]
    case 'Ready':
      return [{ target: 'Completed', label: 'Completed', className: 'btn-neutral', primary: true }]
    default:
      return []
  }
}

/** The one big button that moves an order to its next step, if any. */
export function nextActionForStatus(status: OrderStatus): StatusAction | null {
  return actionsForStatus(status).find((action) => action.primary) ?? null
}
