import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { adminSettingsService } from '../services/adminSettings.service'
import { queryKeys } from '../services/queryKeys'
import type { TenantBranding, TenantPlan } from '../types'

export const DEFAULT_PLAN: TenantPlan = {
  id: '',
  planName: 'Starter',
  maxUsers: 25,
  maxAssets: 250,
  monthlyPriceBdt: 0,
  isActive: true
}

export const DEFAULT_BRANDING: TenantBranding = {
  id: '',
  companyName: '',
  logoDataUrl: null,
  primaryColor: '#2563eb',
  emailFooterHtml: null
}

export function useTenantPlan() {
  return useQuery({
    queryKey: queryKeys.adminSettings.plan,
    queryFn: () => adminSettingsService.getPlan(),
    placeholderData: DEFAULT_PLAN
  })
}

export function useTenantBranding() {
  return useQuery({
    queryKey: queryKeys.adminSettings.branding,
    queryFn: () => adminSettingsService.getBranding(),
    placeholderData: DEFAULT_BRANDING
  })
}

export function useUpdateTenantPlan() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (data: TenantPlan) => adminSettingsService.updatePlan(data),
    onSuccess: (plan) => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.adminSettings.plan })
      toast.success(`Plan ${plan.planName} saved`)
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useUpdateTenantBranding() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (data: TenantBranding) => adminSettingsService.updateBranding(data),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.adminSettings.branding })
      toast.success('Branding saved')
    },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}
