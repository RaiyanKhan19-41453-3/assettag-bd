import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { notificationsService } from '../services/notifications.service'
import { queryKeys } from '../services/queryKeys'

export function useNotifications(pageNumber = 1, pageSize = 20) {
  return useQuery({
    queryKey: [...queryKeys.notifications.list(), pageNumber, pageSize] as const,
    queryFn: () => notificationsService.list(pageNumber, pageSize)
  })
}

export function useUnreadNotificationCount() {
  return useQuery({
    queryKey: queryKeys.notifications.unreadCount(),
    queryFn: () => notificationsService.unreadCount(),
    refetchInterval: 60_000
  })
}

function useInvalidateNotifications() {
  const queryClient = useQueryClient()
  return () => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.notifications.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.alerts })
  }
}

export function useMarkNotificationRead() {
  const invalidate = useInvalidateNotifications()
  return useMutation({
    mutationFn: (id: string) => notificationsService.markRead(id),
    onSuccess: () => invalidate(),
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useMarkAllNotificationsRead() {
  const invalidate = useInvalidateNotifications()
  return useMutation({
    mutationFn: () => notificationsService.markAllRead(),
    onSuccess: () => { invalidate(); toast.success('All notifications marked as read') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}
