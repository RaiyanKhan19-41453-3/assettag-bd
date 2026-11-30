import { api } from './api'
import type { Notification, PagedResult, UnreadCount } from '../types'

export const notificationsService = {
  list: async (pageNumber = 1, pageSize = 20): Promise<PagedResult<Notification>> =>
    (await api.get<PagedResult<Notification>>('/notifications', { params: { pageNumber, pageSize } })).data,

  unreadCount: async (): Promise<UnreadCount> =>
    (await api.get<UnreadCount>('/notifications/unread-count')).data,

  markRead: async (id: string): Promise<void> => {
    await api.post(`/notifications/${id}/read`)
  },

  markAllRead: async (): Promise<void> => {
    await api.post('/notifications/read-all')
  }
}
