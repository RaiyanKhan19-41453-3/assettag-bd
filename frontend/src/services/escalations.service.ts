import { api } from './api'
import type {
  CreateDelegationRequest,
  CreateEscalationPolicyRequest,
  Delegation,
  Escalation,
  EscalationPolicy
} from '../types'

export const escalationPoliciesService = {
  list: async (): Promise<EscalationPolicy[]> =>
    (await api.get<EscalationPolicy[]>('/escalation-policies')).data,

  create: async (data: CreateEscalationPolicyRequest): Promise<EscalationPolicy> =>
    (await api.post<EscalationPolicy>('/escalation-policies', data)).data,

  remove: async (id: string): Promise<void> => {
    await api.delete(`/escalation-policies/${id}`)
  }
}

export const delegationsService = {
  list: async (): Promise<Delegation[]> =>
    (await api.get<Delegation[]>('/delegations')).data,

  create: async (data: CreateDelegationRequest): Promise<Delegation> =>
    (await api.post<Delegation>('/delegations', data)).data,

  remove: async (id: string): Promise<void> => {
    await api.delete(`/delegations/${id}`)
  }
}

export const escalationsService = {
  list: async (): Promise<Escalation[]> =>
    (await api.get<Escalation[]>('/escalations')).data
}
