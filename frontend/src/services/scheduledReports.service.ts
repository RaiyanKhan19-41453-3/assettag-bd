import { api } from './api'
import type {
  CreateScheduledReportRequest,
  ScheduledReport,
  UpdateScheduledReportRequest
} from '../types'

export const scheduledReportsService = {
  list: async (): Promise<ScheduledReport[]> =>
    (await api.get<ScheduledReport[]>('/scheduled-reports')).data,

  create: async (data: CreateScheduledReportRequest): Promise<ScheduledReport> =>
    (await api.post<ScheduledReport>('/scheduled-reports', data)).data,

  update: async (id: string, data: UpdateScheduledReportRequest): Promise<ScheduledReport> =>
    (await api.put<ScheduledReport>(`/scheduled-reports/${id}`, data)).data,

  remove: async (id: string): Promise<void> => {
    await api.delete(`/scheduled-reports/${id}`)
  }
}
