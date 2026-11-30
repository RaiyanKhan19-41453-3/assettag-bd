import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { auditCampaignsService } from '../services/auditCampaigns.service'
import { queryKeys } from '../services/queryKeys'
import type { CountAssetRequest } from '../types'

export function useAuditCampaigns() {
  return useQuery({ queryKey: queryKeys.auditCampaigns.list(), queryFn: () => auditCampaignsService.list() })
}

export function useAuditCampaign(id: string | undefined) {
  return useQuery({
    queryKey: queryKeys.auditCampaigns.detail(id ?? ''),
    queryFn: () => auditCampaignsService.getById(id!),
    enabled: Boolean(id)
  })
}

function useInvalidateCampaigns() {
  const queryClient = useQueryClient()
  return (id?: string) => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.auditCampaigns.all })
    if (id) void queryClient.invalidateQueries({ queryKey: queryKeys.auditCampaigns.detail(id) })
    void queryClient.invalidateQueries({ queryKey: queryKeys.assets.all })
    void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary })
    void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.alerts })
  }
}

export function useCreateAuditCampaign() {
  const invalidate = useInvalidateCampaigns()
  return useMutation({
    mutationFn: (data: { name: string; notes?: string | null }) => auditCampaignsService.create(data),
    onSuccess: () => { invalidate(); toast.success('Audit campaign created') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useStartAuditCampaign() {
  const invalidate = useInvalidateCampaigns()
  return useMutation({
    mutationFn: (id: string) => auditCampaignsService.start(id),
    onSuccess: (_data, id) => { invalidate(id); toast.success('Audit campaign started') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useCompleteAuditCampaign() {
  const invalidate = useInvalidateCampaigns()
  return useMutation({
    mutationFn: (id: string) => auditCampaignsService.complete(id),
    onSuccess: (_data, id) => { invalidate(id); toast.success('Audit campaign completed') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

export function useCountAuditAsset(campaignId: string) {
  const invalidate = useInvalidateCampaigns()
  return useMutation({
    mutationFn: (data: CountAssetRequest) => auditCampaignsService.count(campaignId, data),
    onSuccess: () => { invalidate(campaignId); toast.success('Asset counted') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}

/** Used by the scanner's offline replay, where the campaign comes from the queue. */
export function useCountAuditAssetAny() {
  const invalidate = useInvalidateCampaigns()
  return useMutation({
    mutationFn: ({ campaignId, data }: { campaignId: string; data: CountAssetRequest }) =>
      auditCampaignsService.count(campaignId, data),
    onSuccess: (_data, variables) => { invalidate(variables.campaignId); toast.success('Asset counted') },
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}
