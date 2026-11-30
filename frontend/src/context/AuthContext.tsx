import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState
} from 'react'
import type { ReactNode } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { AUTH_EXPIRED_EVENT } from '../services/api'
import { authService } from '../services/auth.service'
import type { LoginRequest, SignupCompanyRequest, User, UserRole } from '../types'

interface AuthContextValue {
  user: User | null
  isLoading: boolean
  isAuthenticated: boolean
  login: (data: LoginRequest) => Promise<User>
  signupCompany: (data: SignupCompanyRequest) => Promise<void>
  logout: () => void
  hasRole: (...roles: UserRole[]) => boolean
}

const AuthContext = createContext<AuthContextValue | null>(null)

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(null)
  const [isLoading, setIsLoading] = useState(true)
  const queryClient = useQueryClient()

  // The BFF owns the session: restore it by asking the server who we are.
  useEffect(() => {
    let active = true

    const clearSession = () => {
      setUser(null)
      queryClient.clear()
    }

    authService
      .me()
      .then((currentUser) => {
        if (active) setUser(currentUser)
      })
      .catch(() => {
        // StrictMode runs this effect twice; a stale failure must not wipe a
        // session that a later attempt already restored.
        if (active) clearSession()
      })
      .finally(() => {
        if (active) setIsLoading(false)
      })

    window.addEventListener(AUTH_EXPIRED_EVENT, clearSession)
    return () => {
      active = false
      window.removeEventListener(AUTH_EXPIRED_EVENT, clearSession)
    }
  }, [queryClient])

  const login = useCallback(
    async (data: LoginRequest) => {
      const currentUser = await authService.login(data)
      setUser(currentUser)
      queryClient.clear()
      return currentUser
    },
    [queryClient]
  )

  const signupCompany = useCallback(
    async (data: SignupCompanyRequest) => {
      const currentUser = await authService.signupCompany(data)
      setUser(currentUser)
      queryClient.clear()
    },
    [queryClient]
  )

  const logout = useCallback(() => {
    void authService.revoke().catch(() => undefined)
    setUser(null)
    queryClient.clear()
  }, [queryClient])

  const hasRole = useCallback(
    (...roles: UserRole[]) => (user ? roles.includes(user.role) : false),
    [user]
  )

  const value = useMemo<AuthContextValue>(
    () => ({
      user,
      isLoading,
      isAuthenticated: user !== null,
      login,
      signupCompany,
      logout,
      hasRole
    }),
    [user, isLoading, login, signupCompany, logout, hasRole]
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext)
  if (!context) {
    throw new Error('useAuth must be used inside <AuthProvider>')
  }
  return context
}
