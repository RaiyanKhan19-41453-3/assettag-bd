import { api } from './api'
import type {
  AnonymizeUserRequest,
  CreateRetentionPolicyRequest,
  PrivacyExportData,
  RetentionPolicy,
  UpdateRetentionPolicyRequest
} from '../types'

export const privacyService = {
  exportData: async (email: string): Promise<PrivacyExportData> =>
    (await api.get<PrivacyExportData>('/privacy/export', { params: { email } })).data,

  anonymize: async (userId: string): Promise<void> => {
    await api.post('/privacy/anonymize', { userId } satisfies AnonymizeUserRequest)
  },

  listRetentionPolicies: async (): Promise<RetentionPolicy[]> =>
    (await api.get<RetentionPolicy[]>('/retention-policies')).data,

  createRetentionPolicy: async (data: CreateRetentionPolicyRequest): Promise<RetentionPolicy> =>
    (await api.post<RetentionPolicy>('/retention-policies', data)).data,

  updateRetentionPolicy: async (id: string, data: UpdateRetentionPolicyRequest): Promise<RetentionPolicy> =>
    (await api.put<RetentionPolicy>(`/retention-policies/${encodeURIComponent(id)}`, data)).data,

  deleteRetentionPolicy: async (id: string): Promise<void> => {
    await api.delete(`/retention-policies/${encodeURIComponent(id)}`)
  }
}
