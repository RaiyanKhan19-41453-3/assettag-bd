import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { maintenanceSchedulesService } from '../services/maintenanceSchedules.service'
import { queryKeys } from '../services/queryKeys'
import type {
  CreateMaintenanceScheduleRequest,
  UpdateMaintenanceScheduleRequest
} from '../types'

export function useMaintenanceSchedules() {
  return useQuery({
    queryKey: queryKeys.maintenanceSchedules.list(),
    queryFn: () => maintenanceSchedulesService.list()
  })
}

function useInvalidateSchedules() {
  const queryClient = useQueryClient()
  return () => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.maintenanceSchedules.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.assets.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.maintenance.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary })
    void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.alerts })
  }
}

export function useCreateMaintenanceSchedule() {
  const invalidate = useInvalidateSchedules()
  return useMutation({
    mutationFn: (data: CreateMaintenanceScheduleRequest) => maintenanceSchedulesService.create(data),
    onSuccess: () => { invalidate(); toast.success('Maintenance schedule created') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useUpdateMaintenanceSchedule() {
  const invalidate = useInvalidateSchedules()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: UpdateMaintenanceScheduleRequest }) =>
      maintenanceSchedulesService.update(id, data),
    onSuccess: () => { invalidate(); toast.success('Maintenance schedule updated') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useDeleteMaintenanceSchedule() {
  const invalidate = useInvalidateSchedules()
  return useMutation({
    mutationFn: (id: string) => maintenanceSchedulesService.remove(id),
    onSuccess: () => { invalidate(); toast.success('Maintenance schedule deleted') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useGenerateMaintenanceTicket() {
  const invalidate = useInvalidateSchedules()
  return useMutation({
    mutationFn: (id: string) => maintenanceSchedulesService.generate(id),
    onSuccess: () => { invalidate(); toast.success('Maintenance ticket generated') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}
