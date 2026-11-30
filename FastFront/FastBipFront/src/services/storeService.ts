import { apiRequest } from './apiClient'
import type {
  AddStoreEmployeeRequest,
  CreateStoreRequest,
  StoreEmployee,
  StoreResponse,
} from '../types/store'

/** Maps FastBip.Controllers.StoresController. All endpoints require a bearer token. */
export const storeService = {
  /** GET /Stores */
  list(): Promise<StoreResponse[]> {
    return apiRequest<StoreResponse[]>('/api/Stores')
  },

  /** GET /Stores/{id} — 404 when the store is not visible to the user. */
  getById(id: string): Promise<StoreResponse> {
    return apiRequest<StoreResponse>(`/api/Stores/${encodeURIComponent(id)}`)
  },

  /** POST /Stores — 400 when the user does not belong to a tenant yet. */
  create(payload: CreateStoreRequest): Promise<StoreResponse> {
    return apiRequest<StoreResponse>('/api/Stores', { method: 'POST', body: payload })
  },

  /** DELETE /Stores/{id} */
  remove(id: string): Promise<void> {
    return apiRequest<void>(`/api/Stores/${encodeURIComponent(id)}`, { method: 'DELETE' })
  },

  /** GET /Stores/{id}/employees */
  listEmployees(storeId: string): Promise<StoreEmployee[]> {
    return apiRequest<StoreEmployee[]>(
      `/api/Stores/${encodeURIComponent(storeId)}/employees`,
    )
  },

  /**
   * POST /Stores/{id}/employees.
   *
   * `createAccount: true` creates a brand new Employee account in the store's
   * workspace (the normal way to onboard staff) and returns the password once in
   * `temporaryPassword`. Without the flag the API links an existing account.
   */
  addEmployee(storeId: string, payload: AddStoreEmployeeRequest): Promise<StoreEmployee> {
    return apiRequest<StoreEmployee>(
      `/api/Stores/${encodeURIComponent(storeId)}/employees`,
      { method: 'POST', body: payload },
    )
  },

  /** DELETE /Stores/{id}/employees/{userId} */
  removeEmployee(storeId: string, userId: string): Promise<void> {
    return apiRequest<void>(
      `/api/Stores/${encodeURIComponent(storeId)}/employees/${encodeURIComponent(userId)}`,
      { method: 'DELETE' },
    )
  },
}
