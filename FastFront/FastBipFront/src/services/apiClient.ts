import { storedLanguage, translateServerMessage } from '../i18n/messages'

const DEFAULT_API_BASE_URL = 'http://localhost:5149'

/**
 * Base URL of the ASP.NET Core API. Override with VITE_API_BASE_URL.
 * The backend's CORS policy allows http://localhost:5173 (Vite's default port).
 */
export const API_BASE_URL = (
  import.meta.env.VITE_API_BASE_URL ?? DEFAULT_API_BASE_URL
).replace(/\/+$/, '')

const TOKEN_STORAGE_KEY = 'fastbip.token'
const REFRESH_TOKEN_STORAGE_KEY = 'fastbip.refreshToken'

/** Fired when the API answers 401 so the session can be cleared once, centrally. */
export const UNAUTHORIZED_EVENT = 'fastbip:unauthorized'

/** Fired after a refresh token produced a new access token. */
export const TOKEN_REFRESHED_EVENT = 'fastbip:token-refreshed'

export const tokenStorage = {
  get(): string | null {
    try {
      return window.localStorage.getItem(TOKEN_STORAGE_KEY)
    } catch {
      return null
    }
  },
  set(token: string): void {
    try {
      window.localStorage.setItem(TOKEN_STORAGE_KEY, token)
    } catch {
      // Storage can be unavailable (private mode); the in-memory session still works.
    }
  },
  clear(): void {
    try {
      window.localStorage.removeItem(TOKEN_STORAGE_KEY)
    } catch {
      // Ignore: nothing to clear.
    }
  },
}

export const refreshTokenStorage = {
  get(): string | null {
    try {
      return window.localStorage.getItem(REFRESH_TOKEN_STORAGE_KEY)
    } catch {
      return null
    }
  },
  set(token: string): void {
    try {
      window.localStorage.setItem(REFRESH_TOKEN_STORAGE_KEY, token)
    } catch {
      // Storage can be unavailable; the session simply ends when the token expires.
    }
  },
  clear(): void {
    try {
      window.localStorage.removeItem(REFRESH_TOKEN_STORAGE_KEY)
    } catch {
      // Ignore: nothing to clear.
    }
  },
}

let refreshPromise: Promise<boolean> | null = null

async function requestNewTokens(refreshToken: string): Promise<boolean> {
  try {
    const response = await fetch(`${API_BASE_URL}/api/Auth/refresh`, {
      method: 'POST',
      headers: { Accept: 'application/json', 'Content-Type': 'application/json' },
      body: JSON.stringify({ refreshToken }),
    })

    if (!response.ok) return false

    const data = (await response.json()) as { token?: unknown; refreshToken?: unknown }

    if (typeof data.token !== 'string' || data.token.length === 0) return false

    tokenStorage.set(data.token)

    if (typeof data.refreshToken === 'string' && data.refreshToken.length > 0) {
      refreshTokenStorage.set(data.refreshToken)
    }

    window.dispatchEvent(new Event(TOKEN_REFRESHED_EVENT))
    return true
  } catch {
    return false
  }
}

/**
 * Trades the stored refresh token for a new access token. Concurrent callers
 * share one request, so a burst of 401s rotates the token only once.
 */
export function refreshSession(): Promise<boolean> {
  const refreshToken = refreshTokenStorage.get()
  if (!refreshToken) return Promise.resolve(false)

  if (!refreshPromise) {
    refreshPromise = requestNewTokens(refreshToken).finally(() => {
      refreshPromise = null
    })
  }

  return refreshPromise
}

export class ApiError extends Error {
  readonly status: number
  readonly messages: string[]

  constructor(status: number, messages: string[]) {
    super(messages[0] ?? `Request failed with status ${status}.`)
    this.name = 'ApiError'
    this.status = status
    this.messages = messages.length > 0 ? messages : [`Request failed with status ${status}.`]
  }
}

const STATUS_MESSAGES: Record<number, string> = {
  400: 'The request was rejected by the API.',
  401: 'You are not signed in or your session has expired.',
  403: 'You do not have permission to perform this action.',
  404: 'The requested resource was not found.',
  409: 'The request conflicts with the current server state.',
  500: 'The API encountered an unexpected error.',
}

function defaultMessageFor(status: number): string {
  return STATUS_MESSAGES[status] ?? `Request failed with status ${status}.`
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null
}

/** Reads the error shapes the API produces: { error }, { message }, { errors } or ProblemDetails. */
function extractMessages(payload: unknown, status: number): string[] {
  if (!isRecord(payload)) return [defaultMessageFor(status)]

  const messages: string[] = []

  if (typeof payload.error === 'string' && payload.error.trim()) {
    messages.push(payload.error)
  }
  if (typeof payload.message === 'string' && payload.message.trim()) {
    messages.push(payload.message)
  }

  const errors = payload.errors
  if (Array.isArray(errors)) {
    messages.push(...errors.filter((item): item is string => typeof item === 'string'))
  } else if (isRecord(errors)) {
    for (const value of Object.values(errors)) {
      if (Array.isArray(value)) {
        messages.push(...value.filter((item): item is string => typeof item === 'string'))
      }
    }
  }

  if (messages.length === 0 && typeof payload.title === 'string' && payload.title.trim()) {
    messages.push(payload.title)
  }
  if (messages.length === 0 && typeof payload.detail === 'string' && payload.detail.trim()) {
    messages.push(payload.detail)
  }

  return messages.length > 0 ? [...new Set(messages)] : [defaultMessageFor(status)]
}

export function getErrorMessages(error: unknown): string[] {
  const language = storedLanguage()

  if (error instanceof ApiError) {
    return error.messages.map((message) => translateServerMessage(language, message))
  }
  if (error instanceof Error) return [translateServerMessage(language, error.message)]
  return [translateServerMessage(language, 'Something went wrong.')]
}

export function getErrorMessage(error: unknown): string {
  return getErrorMessages(error).join(' ')
}

type HttpMethod = 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'

interface RequestOptions {
  method?: HttpMethod
  body?: unknown
  /** Attach the stored bearer token (default true). */
  auth?: boolean
  /** Set internally after a token refresh so a request retries only once. */
  retried?: boolean
}

export async function apiRequest<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const { method = 'GET', body, auth = true, retried = false } = options
  const headers: Record<string, string> = { Accept: 'application/json' }

  if (auth) {
    const token = tokenStorage.get()
    if (!token) throw new ApiError(401, ['You are not signed in.'])
    headers.Authorization = `Bearer ${token}`
  }

  if (body !== undefined) headers['Content-Type'] = 'application/json'

  let response: Response
  try {
    response = await fetch(`${API_BASE_URL}${path}`, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
    })
  } catch {
    throw new ApiError(0, [
      `Cannot reach the API at ${API_BASE_URL}. Make sure the backend is running.`,
    ])
  }

  if (response.status === 401 && auth) {
    // The access token may simply have expired: rotate it once, then retry.
    if (!retried && (await refreshSession())) {
      return apiRequest<T>(path, { ...options, retried: true })
    }

    window.dispatchEvent(new Event(UNAUTHORIZED_EVENT))
  }

  const text = await response.text()
  let payload: unknown = null
  if (text) {
    try {
      payload = JSON.parse(text)
    } catch {
      payload = text
    }
  }

  if (!response.ok) {
    throw new ApiError(response.status, extractMessages(payload, response.status))
  }

  return payload as T
}
