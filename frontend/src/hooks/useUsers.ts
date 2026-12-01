import { useMutation, useQueries, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { queryKeys } from '../services/queryKeys'
import { usersService } from '../services/users.service'
import type { UserRole } from '../types'
import { useDebounce } from './useDebounce'

export function useUsers(role?: UserRole, includeInactive = false) {
  return useQuery({
    queryKey: queryKeys.users.list(role, includeInactive),
    queryFn: () => usersService.list(role, includeInactive)
  })
}

const USER_PAGE_SIZE = 100 // the API validator rejects pageSize > 100
const USER_SEARCH_MAX_PAGES = 5 // documented cap: 500 users per picker
export const USER_SEARCH_MAX_USERS = USER_PAGE_SIZE * USER_SEARCH_MAX_PAGES

export function useUsersPaged(
  role?: UserRole, includeInactive = false, pageNumber = 1, pageSize = USER_PAGE_SIZE
) {
  return useQuery({
    queryKey: queryKeys.users.paged(role, includeInactive, pageNumber, pageSize),
    queryFn: () => usersService.paged(role, includeInactive, pageNumber, pageSize),
    staleTime: 60_000
  })
}

/** Exact user total for quota display without loading the whole list. */
export function useUsersCount(includeInactive = false): number {
  return useUsersPaged(undefined, includeInactive, 1, 1).data?.totalCount ?? 0
}

/**
 * Searchable picker for pages capped at 500 users. The API has no `search`
 * parameter, so the pages are filtered in the browser after fetching.
 */
export function useUserSearch(role?: UserRole, includeInactive = false) {
  const [searchTerm, setSearchTerm] = useState('')
  const debouncedTerm = useDebounce(searchTerm, 250)
  const first = useUsersPaged(role, includeInactive, 1, USER_PAGE_SIZE)
  const remaining = useQueries({
    queries: Array.from({ length: USER_SEARCH_MAX_PAGES - 1 }, (_, index) => {
      const pageNumber = index + 2
      return {
        queryKey: queryKeys.users.paged(role, includeInactive, pageNumber, USER_PAGE_SIZE),
        queryFn: () => usersService.paged(role, includeInactive, pageNumber, USER_PAGE_SIZE),
        enabled: Boolean(first.data && pageNumber <= first.data.totalPages),
        staleTime: 60_000
      }
    })
  })

  const allUsers = [first.data, ...remaining.map((result) => result.data)]
    .filter((page): page is NonNullable<typeof page> => Boolean(page))
    .flatMap((page) => page.items)

  const term = debouncedTerm.trim().toLowerCase()
  const users = term
    ? allUsers.filter((user) =>
        user.fullName.toLowerCase().includes(term) || user.email.toLowerCase().includes(term))
    : allUsers

  return {
    users,
    allUsers,
    searchTerm,
    setSearchTerm,
    isLoading: first.isLoading,
    truncated: (first.data?.totalCount ?? 0) > USER_SEARCH_MAX_PAGES * USER_PAGE_SIZE
  }
}

function useInvalidateUsers() {
  const queryClient = useQueryClient()
  return () => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.users.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.all })
  }
}

export function useDeactivateUser() {
  const invalidate = useInvalidateUsers()
  return useMutation({
    mutationFn: (id: string) => usersService.deactivate(id),
    onSuccess: (user) => { invalidate(); toast.success(`${user.fullName} deactivated`) },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useReactivateUser() {
  const invalidate = useInvalidateUsers()
  return useMutation({
    mutationFn: (id: string) => usersService.reactivate(id),
    onSuccess: (user) => { invalidate(); toast.success(`${user.fullName} reactivated`) },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useChangeUserRole() {
  const invalidate = useInvalidateUsers()
  return useMutation({
    mutationFn: ({ id, role }: { id: string; role: UserRole }) => usersService.changeRole(id, role),
    onSuccess: (user) => { invalidate(); toast.success(`Role updated for ${user.fullName}`) },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useAssignUserDepartment() {
  const invalidate = useInvalidateUsers()
  return useMutation({
    mutationFn: ({ id, departmentId }: { id: string; departmentId?: string | null }) =>
      usersService.setDepartment(id, departmentId),
    onSuccess: (user) => { invalidate(); toast.success(`Department updated for ${user.fullName}`) },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}
