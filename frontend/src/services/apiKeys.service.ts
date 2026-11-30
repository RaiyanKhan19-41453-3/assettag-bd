import { api } from './api'
import type { ApiKey, ApiKeyResult } from '../types'

export const apiKeysService = {
  list: async (): Promise<ApiKey[]> => (await api.get<ApiKey[]>('/api-keys')).data,

  create: async (name: string): Promise<ApiKeyResult> =>
    (await api.post<ApiKeyResult>('/api-keys', { name })).data,

  remove: async (id: string): Promise<void> => {
    await api.delete(`/api-keys/${id}`)
  }
}
