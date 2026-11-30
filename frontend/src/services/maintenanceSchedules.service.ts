import { api } from './api'
import type {
  CreateMaintenanceScheduleRequest,
  MaintenanceSchedule,
  UpdateMaintenanceScheduleRequest
} from '../types'

export const maintenanceSchedulesService = {
  list: async (): Promise<MaintenanceSchedule[]> =>
    (await api.get<MaintenanceSchedule[]>('/maintenance-schedules')).data,

  create: async (data: CreateMaintenanceScheduleRequest): Promise<MaintenanceSchedule> =>
    (await api.post<MaintenanceSchedule>('/maintenance-schedules', data)).data,

  update: async (id: string, data: UpdateMaintenanceScheduleRequest): Promise<MaintenanceSchedule> =>
    (await api.put<MaintenanceSchedule>(`/maintenance-schedules/${id}`, data)).data,

  remove: async (id: string): Promise<void> => {
    await api.delete(`/maintenance-schedules/${id}`)
  },

  generate: async (id: string): Promise<unknown> =>
    (await api.post(`/maintenance-schedules/${id}/generate`)).data
}
