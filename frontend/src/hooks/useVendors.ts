import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { queryKeys } from '../services/queryKeys'
import { vendorsService } from '../services/vendors.service'
import type { NamedEntityRequest } from '../types'

export function useVendors() {
  return useQuery({ queryKey: queryKeys.vendors.list(), queryFn: () => vendorsService.list() })
}

export function useInvalidateVendors() {
  const queryClient = useQueryClient()
  return () => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.vendors.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.assets.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary })
  }
}

export function useCreateVendor() {
  const invalidate = useInvalidateVendors()
  return useMutation({
    mutationFn: (data: NamedEntityRequest) => vendorsService.create(data),
    onSuccess: () => { invalidate(); toast.success('Vendor created') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useUpdateVendor() {
  const invalidate = useInvalidateVendors()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: NamedEntityRequest }) => vendorsService.update(id, data),
    onSuccess: () => { invalidate(); toast.success('Vendor updated') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useDeleteVendor() {
  const invalidate = useInvalidateVendors()
  return useMutation({
    mutationFn: (id: string) => vendorsService.remove(id),
    onSuccess: () => { invalidate(); toast.success('Vendor deleted') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}
