import { apiRequest } from './apiClient'
import type { MessageResponse } from '../types/auth'
import type {
  ChangePasswordRequest,
  ChangeUserRoleRequest,
  CreateUserRequest,
  UpdateProfileRequest,
  UserResponse,
  UserRoleResponse,
} from '../types/user'

/** Maps FastBip.Controllers.UserController. */
export const userService = {
  /** GET /User/getUsers — administrators only. */
  list(): Promise<UserResponse[]> {
    return apiRequest<UserResponse[]>('/api/User/getUsers')
  },

  /** GET /User/{id} — administrators only. */
  getById(id: string): Promise<UserResponse> {
    return apiRequest<UserResponse>(`/api/User/${encodeURIComponent(id)}`)
  },

  /** POST /User — administrators only. */
  create(payload: CreateUserRequest): Promise<UserResponse> {
    return apiRequest<UserResponse>('/api/User', {
      method: 'POST',
      body: payload,
    })
  },

  /** PUT /User/updateProfile — the signed-in user. */
  updateProfile(payload: UpdateProfileRequest): Promise<UserResponse> {
    return apiRequest<UserResponse>('/api/User/updateProfile', {
      method: 'PUT',
      body: payload,
    })
  },

  /** PUT /User/{id}/updateProfile — administrators only. */
  updateProfileById(id: string, payload: UpdateProfileRequest): Promise<UserResponse> {
    return apiRequest<UserResponse>(`/api/User/${encodeURIComponent(id)}/updateProfile`, {
      method: 'PUT',
      body: payload,
    })
  },

  /** PUT /User/changePassword — the signed-in user. */
  changePassword(payload: ChangePasswordRequest): Promise<MessageResponse> {
    return apiRequest<MessageResponse>('/api/User/changePassword', {
      method: 'PUT',
      body: payload,
    })
  },

  /** PUT /User/deactivate/{id} — administrators only. */
  deactivate(id: string): Promise<MessageResponse> {
    return apiRequest<MessageResponse>(`/api/User/deactivate/${encodeURIComponent(id)}`, {
      method: 'PUT',
    })
  },

  /** PUT /User/reactivate/{id} — administrators only. */
  reactivate(id: string): Promise<MessageResponse> {
    return apiRequest<MessageResponse>(`/api/User/reactivate/${encodeURIComponent(id)}`, {
      method: 'PUT',
    })
  },

  /** DELETE /User/{id} — administrators only. */
  remove(id: string): Promise<MessageResponse> {
    return apiRequest<MessageResponse>(`/api/User/${encodeURIComponent(id)}`, {
      method: 'DELETE',
    })
  },

  /** GET /User/{id}/role — administrators only. */
  getRole(id: string): Promise<UserRoleResponse> {
    return apiRequest<UserRoleResponse>(`/api/User/${encodeURIComponent(id)}/role`)
  },

  /** PUT /User/{id}/role — administrators only. */
  changeRole(id: string, payload: ChangeUserRoleRequest): Promise<MessageResponse> {
    return apiRequest<MessageResponse>(`/api/User/${encodeURIComponent(id)}/role`, {
      method: 'PUT',
      body: payload,
    })
  },
}
