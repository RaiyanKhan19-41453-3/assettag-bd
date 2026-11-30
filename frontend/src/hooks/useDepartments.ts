import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { departmentsService } from '../services/departments.service'
import { queryKeys } from '../services/queryKeys'
import type { NamedEntityRequest } from '../types'

export function useDepartments() {
  return useQuery({ queryKey: queryKeys.departments.list(), queryFn: () => departmentsService.list() })
}

export function useInvalidateDepartments() {
  const queryClient = useQueryClient()
  return () => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.departments.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.assets.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary })
  }
}

export function useCreateDepartment() {
  const invalidate = useInvalidateDepartments()
  return useMutation({
    mutationFn: (data: NamedEntityRequest) => departmentsService.create(data),
    onSuccess: () => { invalidate(); toast.success('Department created') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useUpdateDepartment() {
  const invalidate = useInvalidateDepartments()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: NamedEntityRequest }) => departmentsService.update(id, data),
    onSuccess: () => { invalidate(); toast.success('Department updated') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useDeleteDepartment() {
  const invalidate = useInvalidateDepartments()
  return useMutation({
    mutationFn: (id: string) => departmentsService.remove(id),
    onSuccess: () => { invalidate(); toast.success('Department deleted') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}
