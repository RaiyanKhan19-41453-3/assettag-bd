import { useQuery } from '@tanstack/react-query'
import { dashboardService } from '../services/dashboard.service'
import { queryKeys } from '../services/queryKeys'

export function useDashboardSummary() {
  return useQuery({
    queryKey: queryKeys.dashboard.summary,
    queryFn: () => dashboardService.summary()
  })
}

export function useDashboardTrends(months = 6) {
  return useQuery({
    queryKey: queryKeys.dashboard.trends(months),
    queryFn: () => dashboardService.trends(months)
  })
}
