import { api } from './api'
import type { PagedResult, User, UserRole } from '../types'

export const usersService = {
  list: async (role?: UserRole, includeInactive = false): Promise<User[]> =>
    (await api.get<User[]>('/users', {
      params: {
        ...(role ? { role } : {}),
        ...(includeInactive ? { includeInactive: true } : {})
      }
    })).data,

  /** The API caps pageSize at 100 but reports the exact totalCount. */
  paged: async (
    role: UserRole | undefined, includeInactive: boolean, pageNumber: number, pageSize = 100
  ): Promise<PagedResult<User>> =>
    (await api.get<PagedResult<User>>('/users/paged', {
      params: {
        ...(role ? { role } : {}),
        includeInactive,
        pageNumber,
        pageSize
      }
    })).data,

  deactivate: async (id: string): Promise<User> =>
    (await api.post<User>(`/users/${id}/deactivate`)).data,

  reactivate: async (id: string): Promise<User> =>
    (await api.post<User>(`/users/${id}/reactivate`)).data,

  changeRole: async (id: string, role: UserRole): Promise<User> =>
    (await api.post<User>(`/users/${id}/change-role`, { role })).data,

  setDepartment: async (id: string, departmentId?: string | null): Promise<User> =>
    (await api.post<User>(`/users/${id}/department`, { departmentId: departmentId ?? null })).data
}
