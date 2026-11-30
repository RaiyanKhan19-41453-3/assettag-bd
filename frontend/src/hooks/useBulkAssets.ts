import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { assetsService } from '../services/assets.service'
import { queryKeys } from '../services/queryKeys'
import type { BulkOperationResult } from '../types'

function reportResult(result: BulkOperationResult, verb: string) {
  if (result.failed > 0) {
    toast.error(`${verb} ${result.succeeded} asset${result.succeeded === 1 ? '' : 's'}; ${result.failed} failed. ${result.errors.join(' · ')}`.trim())
  } else {
    toast.success(`${verb} ${result.succeeded} asset${result.succeeded === 1 ? '' : 's'}`)
  }
}

function useInvalidateBulkAssets() {
  const queryClient = useQueryClient()
  return () => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.assets.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.assets.duplicates })
    void queryClient.invalidateQueries({ queryKey: queryKeys.assignments.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary })
    void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.alerts })
  }
}

export function useBulkUpdateAssets() {
  const invalidate = useInvalidateBulkAssets()
  return useMutation({
    mutationFn: (data: Parameters<typeof assetsService.bulkUpdate>[0]) => assetsService.bulkUpdate(data),
    onSuccess: (result) => { invalidate(); reportResult(result, 'Updated') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useBulkAssignAssets() {
  const invalidate = useInvalidateBulkAssets()
  return useMutation({
    mutationFn: (data: Parameters<typeof assetsService.bulkAssign>[0]) => assetsService.bulkAssign(data),
    onSuccess: (result) => { invalidate(); reportResult(result, 'Assigned') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useBulkDeleteAssets() {
  const invalidate = useInvalidateBulkAssets()
  return useMutation({
    mutationFn: (ids: string[]) => assetsService.bulkDelete(ids),
    onSuccess: (result) => { invalidate(); reportResult(result, 'Deleted') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useDuplicateAssets() {
  return useQuery({
    queryKey: queryKeys.assets.duplicates,
    queryFn: () => assetsService.duplicates()
  })
}
