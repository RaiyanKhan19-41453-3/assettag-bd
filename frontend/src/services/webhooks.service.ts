import { api } from './api'
import type { Webhook, WebhookDelivery } from '../types'

export interface CreateWebhookRequest {
  name: string
  url: string
  eventsCsv?: string
  isActive?: boolean
}

export const webhooksService = {
  list: async (): Promise<Webhook[]> => (await api.get<Webhook[]>('/webhooks')).data,

  create: async (data: CreateWebhookRequest): Promise<Webhook> =>
    (await api.post<Webhook>('/webhooks', data)).data,

  remove: async (id: string): Promise<void> => {
    await api.delete(`/webhooks/${id}`)
  },

  deliveries: async (id: string): Promise<WebhookDelivery[]> =>
    (await api.get<WebhookDelivery[]>(`/webhooks/${id}/deliveries`)).data
}
