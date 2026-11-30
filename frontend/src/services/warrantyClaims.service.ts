import { api } from './api'
import type {
  CreateWarrantyClaimRequest,
  UpdateWarrantyClaimRequest,
  WarrantyClaim
} from '../types'

export const warrantyClaimsService = {
  list: async (assetId: string): Promise<WarrantyClaim[]> =>
    (await api.get<WarrantyClaim[]>(`/assets/${assetId}/warranty-claims`)).data,

  create: async (assetId: string, data: CreateWarrantyClaimRequest): Promise<WarrantyClaim> =>
    (await api.post<WarrantyClaim>(`/assets/${assetId}/warranty-claims`, data)).data,

  update: async (
    assetId: string,
    id: string,
    data: UpdateWarrantyClaimRequest
  ): Promise<WarrantyClaim> =>
    (await api.put<WarrantyClaim>(`/assets/${assetId}/warranty-claims/${id}`, data)).data,

  remove: async (assetId: string, id: string): Promise<void> => {
    await api.delete(`/assets/${assetId}/warranty-claims/${id}`)
  }
}
