import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { queryKeys } from '../services/queryKeys'
import { repairsService } from '../services/repairs.service'
import type {
  CreateRepairRecordRequest,
  UpdateRepairRecordRequest
} from '../types'

export function useRepairs(assetId: string | undefined) {
  return useQuery({
    queryKey: queryKeys.repairs.byAsset(assetId ?? ''),
    queryFn: () => repairsService.list(assetId!),
    enabled: Boolean(assetId)
  })
}

function useInvalidateRepairs() {
  const queryClient = useQueryClient()
  return (assetId: string) => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.repairs.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.repairs.byAsset(assetId) })
    void queryClient.invalidateQueries({ queryKey: queryKeys.assets.detail(assetId) })
    void queryClient.invalidateQueries({ queryKey: queryKeys.assets.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary })
  }
}

export function useCreateRepair() {
  const invalidate = useInvalidateRepairs()
  return useMutation({
    mutationFn: ({ assetId, data }: { assetId: string; data: CreateRepairRecordRequest }) =>
      repairsService.create(assetId, data),
    onSuccess: (_repair, variables) => {
      invalidate(variables.assetId)
      toast.success('Repair record added')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useUpdateRepair() {
  const invalidate = useInvalidateRepairs()
  return useMutation({
    mutationFn: ({
      assetId,
      id,
      data
    }: {
      assetId: string
      id: string
      data: UpdateRepairRecordRequest
    }) => repairsService.update(assetId, id, data),
    onSuccess: (_repair, variables) => {
      invalidate(variables.assetId)
      toast.success('Repair record updated')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useDeleteRepair() {
  const invalidate = useInvalidateRepairs()
  return useMutation({
    mutationFn: ({ assetId, id }: { assetId: string; id: string }) =>
      repairsService.remove(assetId, id),
    onSuccess: (_result, variables) => {
      invalidate(variables.assetId)
      toast.success('Repair record deleted')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}
