import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { locationsService } from '../services/locations.service'
import { queryKeys } from '../services/queryKeys'
import type { NamedEntityRequest } from '../types'

export function useLocations() {
  return useQuery({ queryKey: queryKeys.locations.list(), queryFn: () => locationsService.list() })
}

export function useInvalidateLocations() {
  const queryClient = useQueryClient()
  return () => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.locations.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.assets.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary })
  }
}

export function useCreateLocation() {
  const invalidate = useInvalidateLocations()
  return useMutation({
    mutationFn: (data: NamedEntityRequest) => locationsService.create(data),
    onSuccess: () => { invalidate(); toast.success('Location created') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useUpdateLocation() {
  const invalidate = useInvalidateLocations()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: NamedEntityRequest }) => locationsService.update(id, data),
    onSuccess: () => { invalidate(); toast.success('Location updated') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useDeleteLocation() {
  const invalidate = useInvalidateLocations()
  return useMutation({
    mutationFn: (id: string) => locationsService.remove(id),
    onSuccess: () => { invalidate(); toast.success('Location deleted') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}
