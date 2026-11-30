import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { queryKeys } from '../services/queryKeys'
import { scheduledReportsService } from '../services/scheduledReports.service'
import type {
  CreateScheduledReportRequest,
  UpdateScheduledReportRequest
} from '../types'

export function useScheduledReports() {
  return useQuery({
    queryKey: queryKeys.scheduledReports.list(),
    queryFn: () => scheduledReportsService.list()
  })
}

function useInvalidateScheduledReports() {
  const queryClient = useQueryClient()
  return () => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.scheduledReports.all })
  }
}

export function useCreateScheduledReport() {
  const invalidate = useInvalidateScheduledReports()
  return useMutation({
    mutationFn: (data: CreateScheduledReportRequest) => scheduledReportsService.create(data),
    onSuccess: () => { invalidate(); toast.success('Scheduled report created') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useUpdateScheduledReport() {
  const invalidate = useInvalidateScheduledReports()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: UpdateScheduledReportRequest }) =>
      scheduledReportsService.update(id, data),
    onSuccess: () => { invalidate(); toast.success('Scheduled report updated') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useDeleteScheduledReport() {
  const invalidate = useInvalidateScheduledReports()
  return useMutation({
    mutationFn: (id: string) => scheduledReportsService.remove(id),
    onSuccess: () => { invalidate(); toast.success('Scheduled report deleted') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}
