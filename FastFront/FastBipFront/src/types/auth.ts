/**
 * Mirrors FastBip.DTOs.Auth.LoginDTO (one of email/username, never both).
 */
export interface LoginRequest {
  email?: string
  username?: string
  password: string
}

/** POST /api/Auth/login and /api/Auth/refresh return { token, refreshToken }. */
export interface LoginResponse {
  token: string
  refreshToken: string
}

/** Mirrors FastBip.DTOs.Auth.RegisterDTO. */
export interface RegisterRequest {
  firstName: string
  lastName: string
  email: string
  username: string
  password: string
  /** Optional: the workspace created with the account is named after it. */
  businessName?: string
}

/** POST /api/Auth/register returns { message }. */
export interface RegisterResponse {
  message: string
}

/** POST /api/Auth/forgot-password. Language picks the email text (en, fr, ar). */
export interface ForgotPasswordRequest {
  email: string
  language: string
}

/** POST /api/Auth/reset-password. */
export interface ResetPasswordRequest {
  email: string
  token: string
  newPassword: string
}

/** Generic { message } payload used by logout and user endpoints. */
export interface MessageResponse {
  message: string
}

/** Roles seeded by the backend (IdentitySeeder) and used by [Authorize(Roles = ...)]. */
export const APP_ROLES = ['Admin', 'Client', 'Employee'] as const

export type AppRole = (typeof APP_ROLES)[number]

/**
 * Session derived from the JWT returned by login. The API exposes no "current
 * user" endpoint, so identity and roles come from the token's claims.
 */
export interface AuthUser {
  id: string
  username: string
  email: string
  roles: string[]
  isAdmin: boolean
  /** Unix timestamp in seconds (JWT `exp`). */
  expiresAtEpochSeconds: number | null
}
