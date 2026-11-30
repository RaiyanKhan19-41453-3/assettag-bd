import { api } from './api'
import type { AssetRequest, DecisionRequest, SubmitAssetRequest } from '../types'

export const assetRequestsService = {
  list: async (): Promise<AssetRequest[]> => (await api.get<AssetRequest[]>('/asset-requests')).data,

  create: async (data: SubmitAssetRequest): Promise<AssetRequest> =>
    (await api.post<AssetRequest>('/asset-requests', data)).data,

  approve: async (id: string, data: DecisionRequest = {}): Promise<AssetRequest> =>
    (await api.post<AssetRequest>(`/asset-requests/${id}/approve`, data)).data,

  reject: async (id: string, data: DecisionRequest = {}): Promise<AssetRequest> =>
    (await api.post<AssetRequest>(`/asset-requests/${id}/reject`, data)).data,

  fulfill: async (id: string, data: DecisionRequest = {}): Promise<AssetRequest> =>
    (await api.post<AssetRequest>(`/asset-requests/${id}/fulfill`, data)).data
}
