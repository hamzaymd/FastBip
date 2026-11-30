import type { AuthUser } from '../types/auth'

/**
 * The backend issues tokens with System.IdentityModel.Tokens.Jwt, which maps
 * ClaimTypes to short names (nameid, unique_name, email, role). The long claim
 * URIs are also accepted in case outbound mapping is disabled.
 */
const CLAIM_NAMES = {
  id: [
    'nameid',
    'sub',
    'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier',
  ],
  username: ['unique_name', 'name', 'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name'],
  email: ['email', 'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress'],
  roles: ['role', 'roles', 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role'],
} as const

function decodeBase64Url(value: string): string {
  const normalized = value.replace(/-/g, '+').replace(/_/g, '/')
  const padded = normalized.padEnd(Math.ceil(normalized.length / 4) * 4, '=')
  const binary = window.atob(padded)
  const bytes = Uint8Array.from(binary, (character) => character.charCodeAt(0))
  return new TextDecoder().decode(bytes)
}

function readClaims(payload: Record<string, unknown>, names: readonly string[]): string[] {
  for (const name of names) {
    const value = payload[name]
    if (typeof value === 'string' && value.length > 0) return [value]
    if (Array.isArray(value)) {
      const values = value.filter(
        (item): item is string => typeof item === 'string' && item.length > 0,
      )
      if (values.length > 0) return values
    }
  }
  return []
}

/** Returns the session encoded in the token, or null when it cannot be read. */
export function parseAuthUser(token: string): AuthUser | null {
  try {
    const parts = token.split('.')
    if (parts.length !== 3) return null

    const payload = JSON.parse(decodeBase64Url(parts[1])) as Record<string, unknown>
    const roles = readClaims(payload, CLAIM_NAMES.roles)
    const expiresAt = typeof payload.exp === 'number' ? payload.exp : null

    return {
      id: readClaims(payload, CLAIM_NAMES.id)[0] ?? '',
      username: readClaims(payload, CLAIM_NAMES.username)[0] ?? '',
      email: readClaims(payload, CLAIM_NAMES.email)[0] ?? '',
      roles,
      isAdmin: roles.some((role) => role.toLowerCase() === 'admin'),
      expiresAtEpochSeconds: expiresAt,
    }
  } catch {
    return null
  }
}

export function isTokenExpired(user: AuthUser | null): boolean {
  if (!user || user.expiresAtEpochSeconds === null) return false
  return user.expiresAtEpochSeconds * 1000 <= Date.now()
}
