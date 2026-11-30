import { api } from './api'
import type { TenantBranding, TenantPlan } from '../types'

export const adminSettingsService = {
  getPlan: async (): Promise<TenantPlan> =>
    (await api.get<TenantPlan>('/admin/plan')).data,

  updatePlan: async (data: TenantPlan): Promise<TenantPlan> =>
    (await api.put<TenantPlan>('/admin/plan', data)).data,

  getBranding: async (): Promise<TenantBranding> =>
    (await api.get<TenantBranding>('/admin/branding')).data,

  updateBranding: async (data: TenantBranding): Promise<TenantBranding> =>
    (await api.put<TenantBranding>('/admin/branding', data)).data
}
