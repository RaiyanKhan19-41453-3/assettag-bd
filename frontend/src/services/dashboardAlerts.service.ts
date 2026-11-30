import { api } from './api'
import type { DashboardAlert } from '../types'

export const dashboardAlertsService = {
  list: async (): Promise<DashboardAlert[]> => (await api.get<DashboardAlert[]>('/dashboard/alerts')).data
}
