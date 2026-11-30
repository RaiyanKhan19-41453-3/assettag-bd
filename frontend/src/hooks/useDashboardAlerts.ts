import { useQuery } from '@tanstack/react-query'
import { dashboardAlertsService } from '../services/dashboardAlerts.service'
import { queryKeys } from '../services/queryKeys'

export function useDashboardAlerts() {
  return useQuery({ queryKey: queryKeys.dashboard.alerts, queryFn: () => dashboardAlertsService.list() })
}
