import { api } from './api'
import type { DashboardSummary, DashboardTrend } from '../types'

export const dashboardService = {
  summary: async (): Promise<DashboardSummary> =>
    (await api.get<DashboardSummary>('/dashboard/summary')).data,

  trends: async (months = 6): Promise<DashboardTrend[]> =>
    (await api.get<DashboardTrend[]>('/dashboard/trends', { params: { months } })).data
}
