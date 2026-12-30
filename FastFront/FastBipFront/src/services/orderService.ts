import { apiRequest } from './apiClient'
import type {
  CreateOrderRequest,
  MarkReadyResult,
  OrderListItem,
  OrderReminderResult,
  OrderResponse,
  PublicOrderResponse,
  PublicStoreOrder,
} from '../types/order'

/** Maps FastBip.Controllers.OrderController and PublicOrderController. */
export const orderService = {
  /** POST /orders — the store must be accessible to the caller. */
  create(payload: CreateOrderRequest): Promise<OrderResponse> {
    return apiRequest<OrderResponse>('/api/orders', { method: 'POST', body: payload })
  },

  /** GET /orders?storeId=... */
  list(storeId: string): Promise<OrderListItem[]> {
    return apiRequest<OrderListItem[]>(
      `/api/orders?storeId=${encodeURIComponent(storeId)}`,
    )
  },

  /** GET /orders/available?storeId=... — free numbers 1–30. */
  availableNumbers(storeId: string): Promise<number[]> {
    return apiRequest<number[]>(
      `/api/orders/available?storeId=${encodeURIComponent(storeId)}`,
    )
  },

  /** PATCH /orders/{id}/preparing */
  markPreparing(id: string): Promise<OrderListItem> {
    return apiRequest<OrderListItem>(`/api/orders/${encodeURIComponent(id)}/preparing`, {
      method: 'PATCH',
    })
  },

  /** PATCH /orders/{id}/ready */
  markReady(id: string): Promise<OrderListItem> {
    return apiRequest<OrderListItem>(`/api/orders/${encodeURIComponent(id)}/ready`, {
      method: 'PATCH',
    })
  },

  /** POST /orders/ready — marks several Pending/Preparing orders Ready in one call. */
  markManyReady(ids: string[]): Promise<MarkReadyResult[]> {
    return apiRequest<MarkReadyResult[]>('/api/orders/ready', {
      method: 'POST',
      body: { orderIds: ids },
    })
  },

  /** POST /orders/{id}/reminder — one extra ready alert to the customer. */
  sendReminder(id: string): Promise<OrderReminderResult> {
    return apiRequest<OrderReminderResult>(
      `/api/orders/${encodeURIComponent(id)}/reminder`,
      { method: 'POST' },
    )
  },

  /** PATCH /orders/{id}/complete */
  markCompleted(id: string): Promise<OrderListItem> {
    return apiRequest<OrderListItem>(`/api/orders/${encodeURIComponent(id)}/complete`, {
      method: 'PATCH',
    })
  },

  /** PATCH /orders/{id}/cancel */
  cancel(id: string): Promise<OrderListItem> {
    return apiRequest<OrderListItem>(`/api/orders/${encodeURIComponent(id)}/cancel`, {
      method: 'PATCH',
    })
  },

  /** GET /public/orders/{token} — anonymous; 404 for unknown or expired tokens. */
  getPublic(token: string): Promise<PublicOrderResponse> {
    return apiRequest<PublicOrderResponse>(
      `/api/public/orders/${encodeURIComponent(token)}`,
      { auth: false },
    )
  },

  /** GET /public/stores/{storeId}/orders — live numbers behind the permanent QR. */
  getPublicStoreOrders(storeId: string): Promise<PublicStoreOrder[]> {
    return apiRequest<PublicStoreOrder[]>(
      `/api/public/stores/${encodeURIComponent(storeId)}/orders`,
      { auth: false },
    )
  },

  /** GET /public/stores/{storeId}/orders/{number} — 404 when the number is not live. */
  getPublicStoreOrder(storeId: string, orderNumber: string): Promise<PublicOrderResponse> {
    return apiRequest<PublicOrderResponse>(
      `/api/public/stores/${encodeURIComponent(storeId)}/orders/${encodeURIComponent(orderNumber)}`,
      { auth: false },
    )
  },
}
