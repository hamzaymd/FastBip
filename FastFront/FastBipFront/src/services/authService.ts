import { apiRequest } from './apiClient'
import type {
  LoginRequest,
  LoginResponse,
  MessageResponse,
  RegisterRequest,
  RegisterResponse,
} from '../types/auth'

/** Maps FastBip.Controllers.AuthController. */
export const authService = {
  /** POST /Auth/login — anonymous. */
  login(credentials: LoginRequest): Promise<LoginResponse> {
    return apiRequest<LoginResponse>('/api/Auth/login', {
      method: 'POST',
      body: credentials,
      auth: false,
    })
  },

  /** POST /Auth/register — anonymous; assigns the Client role. */
  register(payload: RegisterRequest): Promise<RegisterResponse> {
    return apiRequest<RegisterResponse>('/api/Auth/register', {
      method: 'POST',
      body: payload,
      auth: false,
    })
  },

  /** POST /Auth/refresh — exchanges a refresh token for a new pair. */
  refresh(refreshToken: string): Promise<LoginResponse> {
    return apiRequest<LoginResponse>('/api/Auth/refresh', {
      method: 'POST',
      body: { refreshToken },
      auth: false,
    })
  },

  /** POST /Auth/logout — revokes the access token's jti and the refresh token. */
  logout(refreshToken?: string | null): Promise<MessageResponse> {
    return apiRequest<MessageResponse>('/api/Auth/logout', {
      method: 'POST',
      body: refreshToken ? { refreshToken } : undefined,
    })
  },
}
