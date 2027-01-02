/** Mirrors the OrderStatus enum in FastBip.Models.Order. */
export type OrderStatus = 'Pending' | 'Preparing' | 'Ready' | 'Completed' | 'Cancelled'

/** Mirrors FastBip.DTOs.Order.CreateOrderDTO. */
export interface CreateOrderRequest {
  storeId: string
  orderNumber: string
}

/** Mirrors FastBip.DTOs.Order.OrderNumberRangeDTO. */
export interface OrderNumberRange {
  start: number
  end: number
}

/** Mirrors FastBip.DTOs.Order.OrderNumberAvailabilityDTO. */
export interface OrderNumberAvailability {
  ranges: OrderNumberRange[]
  available: number[]
}

/** Mirrors FastBip.DTOs.Order.OrderResponseDTO. */
export interface OrderResponse {
  id: string
  storeId: string
  orderNumber: string
  status: OrderStatus
  customerUrl: string
  createdAt: string
  expiresAt: string
  /** Account that took the order. */
  takenByUserId: string | null
  takenByName: string | null
}

/** Mirrors FastBip.DTOs.Order.OrderListItemDTO. */
export interface OrderListItem {
  id: string
  storeId: string
  storeName: string
  orderNumber: string
  status: OrderStatus
  createdAt: string
  readyAt: string | null
  /** Customer tracking URL, empty for orders created before tokens were stored. */
  customerUrl: string
  /** Account that took the order; null on orders created before this was tracked. */
  takenByUserId: string | null
  takenByName: string | null
}

/** One line of the POST /orders/ready answer. */
export interface MarkReadyResult {
  orderId: string
  ok: boolean
  /** The updated order when ok is true; null otherwise. */
  order: OrderListItem | null
  /** English reason when ok is false; null otherwise. */
  error: string | null
}

/** Mirrors FastBip.DTOs.Order.OrderReminderResultDTO. */
export interface OrderReminderResult {
  devices: number
}

/** Mirrors FastBip.DTOs.Order.PublicOrderResponseDTO. */
export interface PublicOrderResponse {
  /** Unique internal order id, independent of the number. */
  orderId: string
  storeName: string
  /** Workspace behind the store, used for the Home Screen icon and logo. */
  tenantId: string
  tenantName: string
  tenantLogoUrl: string | null
  websiteUrl: string | null
  instagramUrl: string | null
  orderNumber: string
  status: OrderStatus
  createdAt: string
  expiresAt: string
  /** Set only on the permanent-QR lookup: used to stop the ready alerts. */
  orderKey: string | null
}

/** Mirrors FastBip.DTOs.Order.PublicStoreOrderDTO. */
export interface PublicStoreOrder {
  /** Unique internal order id, independent of the number. */
  orderId: string
  orderNumber: string
  status: OrderStatus
}
