import axios, { AxiosError } from 'axios'
import type { InternalAxiosRequestConfig } from 'axios'
import type { ApiErrorResponse } from '../types'
import { getCsrfToken, isUnsafeMethod } from '../utils/csrf'

const API_URL: string = import.meta.env.VITE_API_URL ?? 'http://localhost:5080/api'

/** Dispatched when a session cannot be refreshed, so AuthContext can drop user state. */
export const AUTH_EXPIRED_EVENT = 'assettagbd:auth-expired'

/** Application-level error carrying the API's error code and field details. */
export class ApiError extends Error {
  readonly code: string
  readonly status: number
  readonly details?: Record<string, string[]>

  constructor(message: string, code: string, status: number, details?: Record<string, string[]>) {
    super(message)
    this.name = 'ApiError'
    this.code = code
    this.status = status
    this.details = details
  }
}

// No global Content-Type: axios sets application/json for JSON bodies and
// multipart/form-data (with the correct boundary) for FormData uploads.
// Auth is cookie-based (BFF), so every instance must include credentials.
export const api = axios.create({
  baseURL: API_URL,
  timeout: 30_000,
  withCredentials: true
})

// Client without the response interceptor. Used for cookie refresh (avoids
// recursion) and for logout (must work after the session has been cleared).
export const rawApi = axios.create({ baseURL: API_URL, timeout: 15_000, withCredentials: true })

const AUTH_PATHS = [
  '/auth/cookie-login',
  '/auth/cookie-refresh',
  '/auth/cookie-logout',
  '/auth/login',
  '/auth/refresh',
  '/auth/revoke',
  '/auth/register',
  '/auth/signup-company',
  '/auth/forgot-password',
  '/auth/reset-password',
  // A rejected TOTP code is a 401, not a session expiry — never refresh or log out.
  '/auth/two-factor/enroll',
  '/auth/two-factor/verify',
  '/auth/two-factor/disable'
]

const PUBLIC_PAGES = ['/login', '/signup', '/forgot-password', '/reset-password']

type RetryConfig = InternalAxiosRequestConfig & { _retry?: boolean }

function isAuthPath(url?: string): boolean {
  return Boolean(url && AUTH_PATHS.some((path) => url.includes(path)))
}

function addCsrfHeader(config: InternalAxiosRequestConfig): InternalAxiosRequestConfig {
  if (isUnsafeMethod(config.method)) {
    const token = getCsrfToken()
    if (token) {
      config.headers.set('X-CSRF-Token', token)
    }
  }
  return config
}

api.interceptors.request.use(addCsrfHeader)
rawApi.interceptors.request.use(addCsrfHeader)

let refreshPromise: Promise<boolean> | null = null

/** Rotates the auth cookies. Concurrent callers share a single request. */
function refreshSession(): Promise<boolean> {
  refreshPromise ??= rawApi
    .post('/auth/cookie-refresh')
    .then(() => true)
    .catch(() => false)
    .finally(() => {
      refreshPromise = null
    })
  return refreshPromise
}

api.interceptors.response.use(
  (response) => response,
  async (error: AxiosError<ApiErrorResponse>) => {
    const original = error.config as RetryConfig | undefined
    const unauthorised = error.response?.status === 401

    if (unauthorised && original && !original._retry && !isAuthPath(original.url)) {
      original._retry = true
      try {
        if (await refreshSession()) {
          // Cookies are rotated by the server; the retry picks them up automatically.
          return await api(original)
        }
      } catch {
        // refreshSession never rejects; keep the failure path below as the fallback.
      }
    }

    if (unauthorised && !isAuthPath(original?.url)) {
      window.dispatchEvent(new Event(AUTH_EXPIRED_EVENT))
      if (!PUBLIC_PAGES.some((path) => window.location.pathname.startsWith(path))) {
        window.location.assign('/login')
      }
    }

    const rawPayload = error.response?.data
    let payload = rawPayload
    if (typeof Blob !== 'undefined' && rawPayload instanceof Blob) {
      try {
        payload = JSON.parse(await rawPayload.text())
      } catch {
        payload = { message: 'The server returned an unreadable error response.' }
      }
    }
    const message =
      payload?.message ??
      (typeof error.message === 'string' && error.message !== 'Request failed with status code 401'
        ? error.message
        : 'Your session has expired. Please sign in again.')

    return Promise.reject(
      new ApiError(message, payload?.code ?? 'UnknownError', error.response?.status ?? 0, payload?.errors)
    )
  }
)

export function getErrorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    if (error.details && Object.keys(error.details).length > 0) {
      const fields = Object.entries(error.details)
        .map(([field, messages]) => `${field}: ${messages.join(', ')}`)
        .join(' · ')
      return `${error.message} ${fields}`.trim()
    }
    return error.message
  }
  if (error instanceof Error) return error.message
  return 'Something went wrong. Please try again.'
}
