/** The BFF stores a readable CSRF cookie alongside its HttpOnly auth cookies. */
export const CSRF_COOKIE_NAME = 'assettagbd.csrf'

/** Methods that mutate state and therefore must carry the CSRF header. */
const UNSAFE_METHODS = new Set(['post', 'put', 'patch', 'delete'])

export function isUnsafeMethod(method?: string): boolean {
  return UNSAFE_METHODS.has((method ?? '').toLowerCase())
}

/** Returns the CSRF token from document.cookie, or null when the session is anonymous. */
export function getCsrfToken(): string | null {
  if (typeof document === 'undefined') return null

  const prefix = `${CSRF_COOKIE_NAME}=`
  const entry = document.cookie.split('; ').find((part) => part.startsWith(prefix))
  if (!entry) return null

  const value = entry.slice(prefix.length)
  try {
    return decodeURIComponent(value)
  } catch {
    return value
  }
}
