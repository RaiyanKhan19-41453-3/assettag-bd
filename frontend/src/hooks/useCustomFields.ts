import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { customFieldsService } from '../services/customFields.service'
import { queryKeys } from '../services/queryKeys'
import type { CreateCustomFieldRequest } from '../types'

export function useCustomFields() {
  return useQuery({ queryKey: queryKeys.customFields.list(), queryFn: () => customFieldsService.list() })
}

export function useCreateCustomField() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (data: CreateCustomFieldRequest) => customFieldsService.create(data),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.customFields.all })
      toast.success('Custom field created')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useDeleteCustomField() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => customFieldsService.remove(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.customFields.all })
      void queryClient.invalidateQueries({ queryKey: queryKeys.assets.all })
      toast.success('Custom field deleted')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}
