import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { assetRequestsService } from '../services/assetRequests.service'
import { queryKeys } from '../services/queryKeys'
import type { DecisionRequest, SubmitAssetRequest } from '../types'

export function useAssetRequests() {
  return useQuery({ queryKey: queryKeys.assetRequests.list(), queryFn: () => assetRequestsService.list() })
}

function useInvalidateRequests() {
  const queryClient = useQueryClient()
  return () => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.assetRequests.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.notifications.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.assets.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary })
  }
}

export function useCreateAssetRequest() {
  const invalidate = useInvalidateRequests()
  return useMutation({
    mutationFn: (data: SubmitAssetRequest) => assetRequestsService.create(data),
    onSuccess: () => { invalidate(); toast.success('Request submitted') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

function useDecideRequest(decide: (id: string, data: DecisionRequest) => Promise<unknown>, message: string) {
  const invalidate = useInvalidateRequests()
  return useMutation({
    mutationFn: ({ id, data = {} }: { id: string; data?: DecisionRequest }) => decide(id, data),
    onSuccess: () => { invalidate(); toast.success(message) },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useApproveAssetRequest() {
  return useDecideRequest((id, data) => assetRequestsService.approve(id, data), 'Request approved')
}

export function useRejectAssetRequest() {
  return useDecideRequest((id, data) => assetRequestsService.reject(id, data), 'Request rejected')
}

export function useFulfillAssetRequest() {
  return useDecideRequest((id, data) => assetRequestsService.fulfill(id, data), 'Request fulfilled')
}
