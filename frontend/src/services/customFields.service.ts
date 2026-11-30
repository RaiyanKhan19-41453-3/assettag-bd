import { api } from './api'
import type { CreateCustomFieldRequest, CustomFieldDefinition } from '../types'

export const customFieldsService = {
  list: async (): Promise<CustomFieldDefinition[]> =>
    (await api.get<CustomFieldDefinition[]>('/custom-fields')).data,

  getById: async (id: string): Promise<CustomFieldDefinition> =>
    (await api.get<CustomFieldDefinition>(`/custom-fields/${id}`)).data,

  create: async (data: CreateCustomFieldRequest): Promise<CustomFieldDefinition> =>
    (await api.post<CustomFieldDefinition>('/custom-fields', data)).data,

  remove: async (id: string): Promise<void> => {
    await api.delete(`/custom-fields/${id}`)
  }
}
