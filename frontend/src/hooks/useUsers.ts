import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { queryKeys } from '../services/queryKeys'
import { usersService } from '../services/users.service'
import type { UserRole } from '../types'

export function useUsers(role?: UserRole, includeInactive = false) {
  return useQuery({
    queryKey: queryKeys.users.list(role, includeInactive),
    queryFn: () => usersService.list(role, includeInactive)
  })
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
