import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { queryKeys } from '../services/queryKeys'
import { warrantyClaimsService } from '../services/warrantyClaims.service'
import type {
  CreateWarrantyClaimRequest,
  UpdateWarrantyClaimRequest
} from '../types'

export function useWarrantyClaims(assetId: string | undefined) {
  return useQuery({
    queryKey: queryKeys.warrantyClaims.byAsset(assetId ?? ''),
    queryFn: () => warrantyClaimsService.list(assetId!),
    enabled: Boolean(assetId)
  })
}

function useInvalidateWarrantyClaims() {
  const queryClient = useQueryClient()
  return (assetId: string) => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.warrantyClaims.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.warrantyClaims.byAsset(assetId) })
    void queryClient.invalidateQueries({ queryKey: queryKeys.assets.detail(assetId) })
    void queryClient.invalidateQueries({ queryKey: queryKeys.assets.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary })
  }
}

export function useCreateWarrantyClaim() {
  const invalidate = useInvalidateWarrantyClaims()
  return useMutation({
    mutationFn: ({ assetId, data }: { assetId: string; data: CreateWarrantyClaimRequest }) =>
      warrantyClaimsService.create(assetId, data),
    onSuccess: (_claim, variables) => {
      invalidate(variables.assetId)
      toast.success('Warranty claim added')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useUpdateWarrantyClaim() {
  const invalidate = useInvalidateWarrantyClaims()
  return useMutation({
    mutationFn: ({
      assetId,
      id,
      data
    }: {
      assetId: string
      id: string
      data: UpdateWarrantyClaimRequest
    }) => warrantyClaimsService.update(assetId, id, data),
    onSuccess: (_claim, variables) => {
      invalidate(variables.assetId)
      toast.success('Warranty claim updated')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useDeleteWarrantyClaim() {
  const invalidate = useInvalidateWarrantyClaims()
  return useMutation({
    mutationFn: ({ assetId, id }: { assetId: string; id: string }) =>
      warrantyClaimsService.remove(assetId, id),
    onSuccess: (_result, variables) => {
      invalidate(variables.assetId)
      toast.success('Warranty claim deleted')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}
