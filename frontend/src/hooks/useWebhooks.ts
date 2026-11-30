import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { queryKeys } from '../services/queryKeys'
import { webhooksService } from '../services/webhooks.service'
import type { CreateWebhookRequest } from '../services/webhooks.service'

export function useWebhooks() {
  return useQuery({ queryKey: queryKeys.webhooks.list(), queryFn: () => webhooksService.list() })
}

export function useWebhookDeliveries(id: string | null | undefined) {
  return useQuery({
    queryKey: queryKeys.webhooks.deliveries(id ?? ''),
    queryFn: () => webhooksService.deliveries(id!),
    enabled: Boolean(id)
  })
}

export function useCreateWebhook() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (data: CreateWebhookRequest) => webhooksService.create(data),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.webhooks.all })
      toast.success('Webhook created')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useDeleteWebhook() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => webhooksService.remove(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.webhooks.all })
      toast.success('Webhook deleted')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}
