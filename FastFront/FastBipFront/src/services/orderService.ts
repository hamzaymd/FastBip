import { apiRequest } from './apiClient'
import type {
  CreateOrderRequest,
  OrderListItem,
  OrderResponse,
  PublicOrderResponse,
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
}
