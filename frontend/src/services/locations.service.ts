import { api } from './api'
import type { Location, NamedEntityRequest } from '../types'

export const locationsService = {
  list: async (): Promise<Location[]> => (await api.get<Location[]>('/locations')).data,

  create: async (data: NamedEntityRequest): Promise<Location> =>
    (await api.post<Location>('/locations', data)).data,

  update: async (id: string, data: NamedEntityRequest): Promise<Location> =>
    (await api.put<Location>(`/locations/${id}`, data)).data,

  remove: async (id: string): Promise<void> => {
    await api.delete(`/locations/${id}`)
  }
}
