import { api } from './api'
import type { TwoFactorEnrollResult, TwoFactorVerifyRequest, User } from '../types'

export const twoFactorService = {
  enroll: async (): Promise<TwoFactorEnrollResult> =>
    (await api.post<TwoFactorEnrollResult>('/auth/two-factor/enroll')).data,

  verify: async (data: TwoFactorVerifyRequest): Promise<User> =>
    (await api.post<User>('/auth/two-factor/verify', data)).data,

  disable: async (data: TwoFactorVerifyRequest): Promise<User> =>
    (await api.post<User>('/auth/two-factor/disable', data)).data
}
