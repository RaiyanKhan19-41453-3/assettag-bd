import { api } from './api'
import type {
  Asset,
  AssetFile,
  AssetFilters,
  BulkAssignRequest,
  BulkOperationResult,
  BulkUpdateRequest,
  CreateAssetRequest,
  DisposeAssetRequest,
  DuplicateGroup,
  ImportAssetsResult,
  PagedResult,
  TransferAssetRequest,
  UpdateAssetRequest
} from '../types'

export const assetsService = {
  list: async (filters: AssetFilters = {}): Promise<PagedResult<Asset>> =>
    (await api.get<PagedResult<Asset>>('/assets', { params: filters })).data,

  mine: async (): Promise<Asset[]> =>
    (await api.get<Asset[]>('/assets/mine')).data,

  getByTags: async (tags: string[]): Promise<Asset[]> =>
    (await api.post<Asset[]>('/assets/by-tags', { tags })).data,

  getById: async (id: string): Promise<Asset> =>
    (await api.get<Asset>(`/assets/${id}`)).data,

  getByTag: async (tag: string): Promise<Asset> =>
    (await api.get<Asset>(`/assets/tag/${encodeURIComponent(tag)}`)).data,

  create: async (data: CreateAssetRequest): Promise<Asset> =>
    (await api.post<Asset>('/assets', data)).data,

  import: async (file: File): Promise<ImportAssetsResult> => {
    const formData = new FormData()
    formData.append('file', file)
    return (await api.post<ImportAssetsResult>('/assets/import', formData)).data
  },

  update: async (id: string, data: UpdateAssetRequest): Promise<Asset> =>
    (await api.put<Asset>(`/assets/${id}`, data)).data,

  remove: async (id: string): Promise<void> => {
    await api.delete(`/assets/${id}`)
  },

  advanced: async (filters: AssetFilters = {}): Promise<PagedResult<Asset>> =>
    (await api.get<PagedResult<Asset>>('/assets/advanced', { params: filters })).data,

  transfer: async (id: string, data: TransferAssetRequest): Promise<Asset> =>
    (await api.post<Asset>(`/assets/${id}/transfer`, data)).data,

  dispose: async (id: string, data: DisposeAssetRequest): Promise<Asset> =>
    (await api.post<Asset>(`/assets/${id}/dispose`, data)).data,

  listFiles: async (id: string): Promise<AssetFile[]> =>
    (await api.get<AssetFile[]>(`/assets/${id}/files`)).data,

  uploadFile: async (id: string, file: File, kind = 'Document'): Promise<AssetFile> => {
    const formData = new FormData()
    formData.append('file', file)
    formData.append('kind', kind)
    return (await api.post<AssetFile>(`/assets/${id}/files`, formData)).data
  },

  downloadFile: async (assetId: string, fileId: string): Promise<void> => {
    const response = await api.get<Blob>(`/assets/${assetId}/files/${fileId}/download`, {
      responseType: 'blob'
    })
    const url = URL.createObjectURL(response.data)
    const link = document.createElement('a')
    link.href = url
    const disposition = response.headers?.['content-disposition'] as string | undefined
    const match = disposition?.match(/filename="?([^";]+)"?/i)
    link.download = match?.[1] ?? 'download'
    document.body.appendChild(link)
    link.click()
    link.remove()
    window.setTimeout(() => URL.revokeObjectURL(url), 10_000)
  },

  removeFile: async (assetId: string, fileId: string): Promise<void> => {
    await api.delete(`/assets/${assetId}/files/${fileId}`)
  },

  bulkUpdate: async (data: BulkUpdateRequest): Promise<BulkOperationResult> =>
    (await api.post<BulkOperationResult>('/assets/bulk/update', data)).data,

  bulkAssign: async (data: BulkAssignRequest): Promise<BulkOperationResult> =>
    (await api.post<BulkOperationResult>('/assets/bulk/assign', data)).data,

  bulkDelete: async (ids: string[]): Promise<BulkOperationResult> =>
    (await api.post<BulkOperationResult>('/assets/bulk/delete', { ids })).data,

  duplicates: async (): Promise<DuplicateGroup[]> =>
    (await api.get<DuplicateGroup[]>('/assets/duplicates')).data
}
