import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { apiKeysService } from '../services/apiKeys.service'
import { queryKeys } from '../services/queryKeys'

export function useApiKeys() {
  return useQuery({ queryKey: queryKeys.apiKeys.list(), queryFn: () => apiKeysService.list() })
}

export function useCreateApiKey() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (name: string) => apiKeysService.create(name),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.apiKeys.all })
      toast.success('API key created')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useDeleteApiKey() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => apiKeysService.remove(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.apiKeys.all })
      toast.success('API key revoked')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}
