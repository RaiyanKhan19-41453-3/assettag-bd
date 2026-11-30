import { api } from './api'
import type {
  CreateRepairRecordRequest,
  RepairRecord,
  UpdateRepairRecordRequest
} from '../types'

export const repairsService = {
  list: async (assetId: string): Promise<RepairRecord[]> =>
    (await api.get<RepairRecord[]>(`/assets/${assetId}/repairs`)).data,

  create: async (assetId: string, data: CreateRepairRecordRequest): Promise<RepairRecord> =>
    (await api.post<RepairRecord>(`/assets/${assetId}/repairs`, data)).data,

  update: async (
    assetId: string,
    id: string,
    data: UpdateRepairRecordRequest
  ): Promise<RepairRecord> =>
    (await api.put<RepairRecord>(`/assets/${assetId}/repairs/${id}`, data)).data,

  remove: async (assetId: string, id: string): Promise<void> => {
    await api.delete(`/assets/${assetId}/repairs/${id}`)
  }
}
