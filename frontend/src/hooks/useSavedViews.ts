import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { queryKeys } from '../services/queryKeys'
import { savedViewsService } from '../services/savedViews.service'
import type { CreateSavedViewRequest } from '../services/savedViews.service'

export function useSavedViews() {
  return useQuery({ queryKey: queryKeys.savedViews.list(), queryFn: () => savedViewsService.list() })
}

export function useCreateSavedView() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (data: CreateSavedViewRequest) => savedViewsService.create(data),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.savedViews.all })
      toast.success('View saved')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useDeleteSavedView() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => savedViewsService.remove(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.savedViews.all })
      toast.success('Saved view deleted')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}
