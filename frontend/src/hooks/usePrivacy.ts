import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { privacyService } from '../services/privacy.service'
import { queryKeys } from '../services/queryKeys'
import type { CreateRetentionPolicyRequest, UpdateRetentionPolicyRequest } from '../types'

export function useRetentionPolicies() {
  return useQuery({
    queryKey: queryKeys.privacy.retentionPolicies,
    queryFn: () => privacyService.listRetentionPolicies()
  })
}

function useInvalidatePrivacy() {
  const queryClient = useQueryClient()
  return () => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.privacy.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.users.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.assets.all })
  }
}

export function useCreateRetentionPolicy() {
  const invalidate = useInvalidatePrivacy()
  return useMutation({
    mutationFn: (data: CreateRetentionPolicyRequest) => privacyService.createRetentionPolicy(data),
    onSuccess: () => { invalidate(); toast.success('Retention policy created') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useUpdateRetentionPolicy() {
  const invalidate = useInvalidatePrivacy()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: UpdateRetentionPolicyRequest }) =>
      privacyService.updateRetentionPolicy(id, data),
    onSuccess: () => { invalidate(); toast.success('Retention policy updated') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useDeleteRetentionPolicy() {
  const invalidate = useInvalidatePrivacy()
  return useMutation({
    mutationFn: (id: string) => privacyService.deleteRetentionPolicy(id),
    onSuccess: () => { invalidate(); toast.success('Retention policy deleted') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useAnonymizeUser() {
  const invalidate = useInvalidatePrivacy()
  return useMutation({
    mutationFn: (userId: string) => privacyService.anonymize(userId),
    onSuccess: () => { invalidate(); toast.success('User data anonymized') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

/** Fetches a user's data export and downloads it as a JSON file. */
export function usePrivacyExport() {
  return useMutation({
    mutationFn: async (email: string) => {
      const data = await privacyService.exportData(email)
      const blob = new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' })
      const url = URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url
      link.download = `privacy-export-${email.replace(/[^a-z0-9@._-]/gi, '_')}.json`
      document.body.appendChild(link)
      link.click()
      link.remove()
      window.setTimeout(() => URL.revokeObjectURL(url), 10_000)
    },
    onSuccess: () => toast.success('Data export downloaded'),
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}
