import { api } from './api'
import type { Department, NamedEntityRequest } from '../types'

export const departmentsService = {
  list: async (): Promise<Department[]> => (await api.get<Department[]>('/departments')).data,

  create: async (data: NamedEntityRequest): Promise<Department> =>
    (await api.post<Department>('/departments', data)).data,

  update: async (id: string, data: NamedEntityRequest): Promise<Department> =>
    (await api.put<Department>(`/departments/${id}`, data)).data,

  remove: async (id: string): Promise<void> => {
    await api.delete(`/departments/${id}`)
  }
}
