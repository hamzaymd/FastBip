import { API_BASE_URL, ApiError, apiRequest, tokenStorage } from './apiClient'
import type {
  CreateOrderRequest,
  MarkReadyResult,
  OrderListItem,
  OrderNumberAvailability,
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

  /**
   * GET /orders/events?storeId=... — Server-Sent Events stream for staff.
   * Calls `onEvent` for each order change at the store and resolves when the
   * stream closes; the caller reconnects.
   */
  subscribeStoreEvents(
    storeId: string,
    onEvent: () => void,
    signal: AbortSignal,
  ): Promise<void> {
    const token = tokenStorage.get()
    if (!token) return Promise.reject(new ApiError(401, ['You are not signed in.']))

    return fetch(
      `${API_BASE_URL}/api/orders/events?storeId=${encodeURIComponent(storeId)}`,
      {
        headers: { Accept: 'text/event-stream', Authorization: `Bearer ${token}` },
        signal,
      },
    ).then(async (response) => {
      if (!response.ok) {
        throw new ApiError(response.status, [
          `Request failed with status ${response.status}.`,
        ])
      }

      if (!response.body) return

      const reader = response.body.getReader()
      const decoder = new TextDecoder()
      let buffer = ''

      for (;;) {
        const { done, value } = await reader.read()
        if (done) break

        buffer += decoder.decode(value, { stream: true })

        let boundary = buffer.indexOf('\n\n')
        while (boundary >= 0) {
          const block = buffer.slice(0, boundary)
          buffer = buffer.slice(boundary + 2)

          if (block.split('\n').some((line) => line.startsWith('event: orders'))) {
            onEvent()
          }

          boundary = buffer.indexOf('\n\n')
        }
      }
    })
  },

  /** GET /orders/available?storeId=... — the caller's number blocks and free numbers. */
  availableNumbers(storeId: string): Promise<OrderNumberAvailability> {
    return apiRequest<OrderNumberAvailability>(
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

  /**
   * GET /public/stores/{storeId}/orders/{number} — 404 when the number is not live.
   * With `key`, the answer is tied to that exact order: when the number is reused
   * after a cancel or pickup, the old page gets 404 instead of the new order.
   */
  getPublicStoreOrder(
    storeId: string,
    orderNumber: string,
    key?: string | null,
  ): Promise<PublicOrderResponse> {
    const query = key ? `?key=${encodeURIComponent(key)}` : ''
    return apiRequest<PublicOrderResponse>(
      `/api/public/stores/${encodeURIComponent(storeId)}/orders/${encodeURIComponent(orderNumber)}${query}`,
      { auth: false },
    )
  },
}
