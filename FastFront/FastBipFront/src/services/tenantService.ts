import { ApiError, apiRequest } from './apiClient'
import type {
  AddTenantRequest,
  CreateTenantRequest,
  StoreBranding,
  TenantBranding,
  TenantResponse,
  UpdateTenantRequest,
} from '../types/tenant'
import type { StoreResponse } from '../types/store'

/** Maps FastBip.Controllers.TenantsController. */
export const tenantService = {
  /** GET /api/public/config — canonical public base URL used for QR codes. */
  publicConfig(): Promise<{ baseUrl: string }> {
    return apiRequest<{ baseUrl: string }>('/api/public/config', { auth: false })
  },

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

  /** GET /Tenants/{id}/stores — administrators only: stores of one workspace. */
  listStores(tenantId: string): Promise<StoreResponse[]> {
    return apiRequest<StoreResponse[]>(
      `/api/Tenants/${encodeURIComponent(tenantId)}/stores`,
    )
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

  /** GET /Tenants/mine/branding — any signed-in member: name and logo URL. */
  branding(): Promise<TenantBranding> {
    return apiRequest<TenantBranding>('/api/Tenants/mine/branding')
  },

  /**
   * POST /Tenants/mine/logo (owner) or /Tenants/{id}/logo (admin).
   * The image is a square PNG data URL built in the browser.
   */
  uploadLogo(imageBase64: string, tenantId?: string): Promise<TenantResponse> {
    const path = tenantId
      ? `/api/Tenants/${encodeURIComponent(tenantId)}/logo`
      : '/api/Tenants/mine/logo'
    return apiRequest<TenantResponse>(path, { method: 'POST', body: { imageBase64 } })
  },

  /** DELETE /Tenants/mine/logo (owner) or /Tenants/{id}/logo (admin). */
  removeLogo(tenantId?: string): Promise<TenantResponse> {
    const path = tenantId
      ? `/api/Tenants/${encodeURIComponent(tenantId)}/logo`
      : '/api/Tenants/mine/logo'
    return apiRequest<TenantResponse>(path, { method: 'DELETE' })
  },

  /**
   * PUT /Tenants/mine/links (owner) or /Tenants/{id}/links (admin).
   * An empty value removes that link and hides its button on customer pages.
   */
  updateSocialLinks(
    payload: { websiteUrl: string; instagramUrl: string },
    tenantId?: string,
  ): Promise<TenantResponse> {
    const path = tenantId
      ? `/api/Tenants/${encodeURIComponent(tenantId)}/links`
      : '/api/Tenants/mine/links'
    return apiRequest<TenantResponse>(path, { method: 'PUT', body: payload })
  },

  /** GET /public/stores/{storeId}/branding — anonymous; store name and logo. */
  publicStoreBranding(storeId: string): Promise<StoreBranding> {
    return apiRequest<StoreBranding>(
      `/api/public/stores/${encodeURIComponent(storeId)}/branding`,
      { auth: false },
    )
  },
}
