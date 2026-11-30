import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { hrisService } from '../services/hris.service'
import { queryKeys } from '../services/queryKeys'
import type { HrisSyncRequest } from '../types'

export function useHrisSyncRuns() {
  return useQuery({
    queryKey: queryKeys.hrisSync.runs(),
    queryFn: () => hrisService.runs()
  })
}

export function useRunHrisSync() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (data: HrisSyncRequest) => hrisService.sync(data),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.hrisSync.all })
      void queryClient.invalidateQueries({ queryKey: queryKeys.users.all })
      void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.all })
      toast.success('HRIS sync finished')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}
