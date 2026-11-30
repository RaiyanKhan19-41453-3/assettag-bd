import { api } from './api'
import type {
  AuditCampaign,
  AuditCampaignDetail,
  CountAssetRequest
} from '../types'

export const auditCampaignsService = {
  list: async (): Promise<AuditCampaign[]> =>
    (await api.get<AuditCampaign[]>('/audit-campaigns')).data,

  getById: async (id: string): Promise<AuditCampaignDetail> =>
    (await api.get<AuditCampaignDetail>(`/audit-campaigns/${id}`)).data,

  create: async (data: { name: string; notes?: string | null }): Promise<AuditCampaign> =>
    (await api.post<AuditCampaign>('/audit-campaigns', data)).data,

  start: async (id: string): Promise<AuditCampaign> =>
    (await api.post<AuditCampaign>(`/audit-campaigns/${id}/start`)).data,

  complete: async (id: string): Promise<AuditCampaign> =>
    (await api.post<AuditCampaign>(`/audit-campaigns/${id}/complete`)).data,

  count: async (id: string, data: CountAssetRequest): Promise<unknown> =>
    (await api.post(`/audit-campaigns/${id}/count`, data)).data
}
