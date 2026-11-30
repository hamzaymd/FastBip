import { ApiError, apiRequest } from './apiClient'
import type {
  AddTenantRequest,
  CreateTenantRequest,
  TenantResponse,
  UpdateTenantRequest,
} from '../types/tenant'

/** Maps FastBip.Controllers.TenantsController. */
export const tenantService = {
  /** GET /Tenants — administrators only. */
  list(): Promise<TenantResponse[]> {
    return apiRequest<TenantResponse[]>('/api/Tenants')
  },

  /** GET /Tenants/{id} — administrators only. */
  getById(id: string): Promise<TenantResponse> {
    return apiRequest<TenantResponse>(`/api/Tenants/${encodeURIComponent(id)}`)
  },

  /**
   * GET /Tenants/mine — the controller answers 404 when the signed-in user
   * has no tenant, which the UI treats as "not set up yet".
   */
  async mine(): Promise<TenantResponse | null> {
    try {
      return await apiRequest<TenantResponse>('/api/Tenants/mine')
    } catch (error) {
      if (error instanceof ApiError && error.status === 404) return null
      throw error
    }
  },

  /** POST /Tenants — administrators only. */
  create(payload: CreateTenantRequest): Promise<TenantResponse> {
    return apiRequest<TenantResponse>('/api/Tenants', { method: 'POST', body: payload })
  },

  /** POST /Tenants/self — any signed-in user; 400 if already assigned. */
  createSelf(payload: AddTenantRequest): Promise<TenantResponse> {
    return apiRequest<TenantResponse>('/api/Tenants/self', { method: 'POST', body: payload })
  },

  /** PUT /Tenants/{id} — administrators only. */
  update(id: string, payload: UpdateTenantRequest): Promise<TenantResponse> {
    return apiRequest<TenantResponse>(`/api/Tenants/${encodeURIComponent(id)}`, {
      method: 'PUT',
      body: payload,
    })
  },

  /** DELETE /Tenants/{id} — 400 while the tenant still has users or stores. */
  remove(id: string): Promise<void> {
    return apiRequest<void>(`/api/Tenants/${encodeURIComponent(id)}`, { method: 'DELETE' })
  },

  /** PUT /Tenants/{id}/users/{userId} — administrators only. */
  assignUser(tenantId: string, userId: string): Promise<void> {
    return apiRequest<void>(
      `/api/Tenants/${encodeURIComponent(tenantId)}/users/${encodeURIComponent(userId)}`,
      { method: 'PUT' },
    )
  },

  /** DELETE /Tenants/{id}/users/{userId} — administrators only. */
  removeUser(tenantId: string, userId: string): Promise<void> {
    return apiRequest<void>(
      `/api/Tenants/${encodeURIComponent(tenantId)}/users/${encodeURIComponent(userId)}`,
      { method: 'DELETE' },
    )
  },
}
