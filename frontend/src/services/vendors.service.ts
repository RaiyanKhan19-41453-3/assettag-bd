import { api } from './api'
import type { NamedEntityRequest, Vendor } from '../types'

export const vendorsService = {
  list: async (): Promise<Vendor[]> => (await api.get<Vendor[]>('/vendors')).data,

  create: async (data: NamedEntityRequest): Promise<Vendor> =>
    (await api.post<Vendor>('/vendors', data)).data,

  update: async (id: string, data: NamedEntityRequest): Promise<Vendor> =>
    (await api.put<Vendor>(`/vendors/${id}`, data)).data,

  remove: async (id: string): Promise<void> => {
    await api.delete(`/vendors/${id}`)
  }
}
