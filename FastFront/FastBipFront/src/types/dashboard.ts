import type { OrderListItem, OrderStatus } from './order'

/** Mirrors FastBip.DTOs.Dashboard.DashboardStatusSliceDTO. */
export interface DashboardStatusSlice {
  status: OrderStatus
  count: number
}

/** Mirrors FastBip.DTOs.Dashboard.DashboardHourBucketDTO. */
export interface DashboardHourBucket {
  hourStart: string
  label: string
  count: number
}

/** Mirrors FastBip.DTOs.Dashboard.DashboardStoreSummaryDTO. */
export interface DashboardStoreSummary {
  storeId: string
  name: string
  open: number
  ready: number
  completed: number
  cancelled: number
  ordersInWindow: number
  averagePrepMinutes: number | null
  assignedStaff: number
}

/** Mirrors FastBip.DTOs.Dashboard.DashboardSummaryDTO. */
export interface DashboardSummary {
  /** "Workspace" for owners, "My stores" for staff. */
  scope: string
  windowHours: number
  generatedAt: string
  ordersInWindow: number
  openNow: number
  readyNow: number
  completedInWindow: number
  cancelledInWindow: number
  averagePrepMinutes: number | null
  averageWaitMinutes: number | null
  oldestOpenMinutes: number | null
  oldestOpenOrderNumber: string | null
  assignedStaff: number
  byStatus: DashboardStatusSlice[]
  byHour: DashboardHourBucket[]
  stores: DashboardStoreSummary[]
  activeOrders: OrderListItem[]
}
