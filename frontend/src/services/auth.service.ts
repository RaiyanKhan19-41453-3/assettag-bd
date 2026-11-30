import { api, rawApi } from './api'
import type {
  AuthResponse,
  ForgotPasswordRequest,
  ForgotPasswordResponse,
  LoginRequest,
  RegisterRequest,
  ResetPasswordRequest,
  SignupCompanyRequest,
  User
} from '../types'

export const authService = {
  /** BFF login: auth cookies are set by the server, only the user is returned. */
  login: async (data: LoginRequest): Promise<User> =>
    (await api.post<User>('/auth/cookie-login', data)).data,

  signupCompany: async (data: SignupCompanyRequest): Promise<User> => {
    // The signup response may carry legacy tokens, which we deliberately ignore.
    // Establish the cookie session with the freshly created admin credentials.
    await api.post<AuthResponse | User>('/auth/signup-company', data)
    return authService.login({ email: data.adminEmail, password: data.password })
  },

  register: async (data: RegisterRequest): Promise<User> =>
    (await api.post<User>('/auth/register', data)).data,

  /** Rotates auth cookies; no token is handled by the client. */
  refresh: async (): Promise<User> =>
    (await rawApi.post<User>('/auth/cookie-refresh')).data,

  revoke: async (): Promise<void> => {
    await rawApi.post('/auth/cookie-logout')
  },

  forgotPassword: async (email: string): Promise<ForgotPasswordResponse> =>
    (await api.post<ForgotPasswordResponse>('/auth/forgot-password', { email } satisfies ForgotPasswordRequest)).data,

  resetPassword: async (data: ResetPasswordRequest): Promise<void> => {
    await api.post('/auth/reset-password', data)
  },

  me: async (): Promise<User> => (await api.get<User>('/auth/me')).data
}
