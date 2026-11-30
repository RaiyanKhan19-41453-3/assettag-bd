import { useMutation } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { twoFactorService } from '../services/twoFactor.service'
import type { TwoFactorVerifyRequest, User } from '../types'

export function useEnrollTwoFactor() {
  return useMutation({
    mutationFn: () => twoFactorService.enroll(),
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

function useVerify(action: 'verify' | 'disable', message: string) {
  return useMutation({
    mutationFn: (data: TwoFactorVerifyRequest): Promise<User> => twoFactorService[action](data),
    onSuccess: () => toast.success(message),
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useVerifyTwoFactor() {
  return useVerify('verify', 'Two-factor authentication enabled')
}

export function useDisableTwoFactor() {
  return useVerify('disable', 'Two-factor authentication disabled')
}
