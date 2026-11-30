import { api } from './api'
import type { SavedView } from '../types'

export interface CreateSavedViewRequest {
  name: string
  filtersJson: string
  isShared?: boolean
}

export const savedViewsService = {
  list: async (): Promise<SavedView[]> => (await api.get<SavedView[]>('/saved-views')).data,

  create: async (data: CreateSavedViewRequest): Promise<SavedView> =>
    (await api.post<SavedView>('/saved-views', data)).data,

  remove: async (id: string): Promise<void> => {
    await api.delete(`/saved-views/${id}`)
  }
}
