import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { kioskService } from '../services/kiosk.service'
import { queryKeys } from '../services/queryKeys'
import type { KioskCheckoutRequest } from '../types'

export function useKioskTransactions() {
  return useQuery({
    queryKey: queryKeys.kiosk.transactions,
    queryFn: () => kioskService.transactions()
  })
}

function useInvalidateKiosk() {
  const queryClient = useQueryClient()
  return () => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.kiosk.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.assets.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.assignments.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary })
  }
}

export function useKioskCheckout() {
  const invalidate = useInvalidateKiosk()
  return useMutation({
    mutationFn: (data: KioskCheckoutRequest) => kioskService.checkout(data),
    onSuccess: (result) => {
      invalidate()
      toast.success(`${result.assetTag} checked out to ${result.userName}`)
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useKioskReturn() {
  const invalidate = useInvalidateKiosk()
  return useMutation({
    mutationFn: (id: string) => kioskService.returnAsset(id),
    onSuccess: () => {
      invalidate()
      toast.success('Asset returned at the kiosk')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}
