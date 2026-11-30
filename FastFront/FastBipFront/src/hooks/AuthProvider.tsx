import { useCallback, useEffect, useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import {
  TOKEN_REFRESHED_EVENT,
  UNAUTHORIZED_EVENT,
  refreshSession,
  refreshTokenStorage,
  tokenStorage,
} from '../services/apiClient'
import { authService } from '../services/authService'
import { pushService } from '../services/pushService'
import { isTokenExpired, parseAuthUser } from '../services/jwt'
import type { AuthUser, LoginRequest, RegisterRequest } from '../types/auth'
import { AuthContext } from './authContext'

export function AuthProvider({ children }: { children: ReactNode }) {
  const [token, setToken] = useState<string | null>(() => tokenStorage.get())

  const user = useMemo(() => (token ? parseAuthUser(token) : null), [token])

  const signOut = useCallback(() => {
    tokenStorage.clear()
    refreshTokenStorage.clear()
    setToken(null)
  }, [])

  const login = useCallback(async (credentials: LoginRequest): Promise<AuthUser> => {
    const response = await authService.login(credentials)
    const nextUser = parseAuthUser(response.token)

    if (!nextUser) {
      tokenStorage.clear()
      throw new Error('The API returned a token that could not be read.')
    }

    tokenStorage.set(response.token)
    if (response.refreshToken) refreshTokenStorage.set(response.refreshToken)
    setToken(response.token)
    return nextUser
  }, [])

  const register = useCallback(async (payload: RegisterRequest): Promise<string> => {
    const response = await authService.register(payload)
    return response.message
  }, [])

  const logout = useCallback(async () => {
    const refreshToken = refreshTokenStorage.get()

    // Detach this device while the token the DELETE needs is still valid.
    await pushService.disable().catch(() => undefined)

    try {
      if (tokenStorage.get()) await authService.logout(refreshToken)
    } catch {
      // The token may already be expired or revoked; the local session is cleared regardless.
    }
    signOut()
  }, [signOut])

  // Any 401 from the API ends the session once, centrally.
  useEffect(() => {
    const handleUnauthorized = () => signOut()
    window.addEventListener(UNAUTHORIZED_EVENT, handleUnauthorized)
    return () => window.removeEventListener(UNAUTHORIZED_EVENT, handleUnauthorized)
  }, [signOut])

  // Keep tabs in sync and drop tokens that expired while the app was closed.
  useEffect(() => {
    const handleStorage = () => setToken(tokenStorage.get())
    window.addEventListener('storage', handleStorage)
    return () => window.removeEventListener('storage', handleStorage)
  }, [])

  // A refreshed access token was written by the API client: adopt it.
  useEffect(() => {
    const handleRefreshed = () => setToken(tokenStorage.get())
    window.addEventListener(TOKEN_REFRESHED_EVENT, handleRefreshed)
    return () => window.removeEventListener(TOKEN_REFRESHED_EVENT, handleRefreshed)
  }, [])

  // Expired access token: try the refresh token before ending the session.
  useEffect(() => {
    if (!user || !isTokenExpired(user)) return

    let active = true

    refreshSession().then((refreshed) => {
      if (active && !refreshed) signOut()
    })

    return () => {
      active = false
    }
  }, [user, signOut])

  const value = {
    token,
    user,
    // An expired access token with a refresh token next to it is still a session:
    // the guard lets it through and the API client rotates the token on the next call.
    isAuthenticated: Boolean(
      token && user && (!isTokenExpired(user) || refreshTokenStorage.get() !== null),
    ),
    login,
    register,
    logout,
    signOut,
  }

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
