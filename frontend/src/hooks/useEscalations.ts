import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import {
  delegationsService,
  escalationsService,
  escalationPoliciesService
} from '../services/escalations.service'
import { queryKeys } from '../services/queryKeys'
import type { CreateDelegationRequest, CreateEscalationPolicyRequest } from '../types'

export function useEscalationPolicies() {
  return useQuery({
    queryKey: queryKeys.escalationPolicies.list(),
    queryFn: () => escalationPoliciesService.list()
  })
}

export function useDelegations() {
  return useQuery({
    queryKey: queryKeys.delegations.list(),
    queryFn: () => delegationsService.list()
  })
}

export function useEscalationHistory() {
  return useQuery({
    queryKey: queryKeys.escalations.list(),
    queryFn: () => escalationsService.list()
  })
}

function useInvalidateEscalationSettings() {
  const queryClient = useQueryClient()
  return () => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.escalationPolicies.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.delegations.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.escalations.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary })
    void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.alerts })
  }
}

export function useCreateEscalationPolicy() {
  const invalidate = useInvalidateEscalationSettings()
  return useMutation({
    mutationFn: (data: CreateEscalationPolicyRequest) => escalationPoliciesService.create(data),
    onSuccess: () => { invalidate(); toast.success('Escalation policy created') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useDeleteEscalationPolicy() {
  const invalidate = useInvalidateEscalationSettings()
  return useMutation({
    mutationFn: (id: string) => escalationPoliciesService.remove(id),
    onSuccess: () => { invalidate(); toast.success('Escalation policy deleted') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useCreateDelegation() {
  const invalidate = useInvalidateEscalationSettings()
  return useMutation({
    mutationFn: (data: CreateDelegationRequest) => delegationsService.create(data),
    onSuccess: () => { invalidate(); toast.success('Delegation created') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useDeleteDelegation() {
  const invalidate = useInvalidateEscalationSettings()
  return useMutation({
    mutationFn: (id: string) => delegationsService.remove(id),
    onSuccess: () => { invalidate(); toast.success('Delegation deleted') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}
