import { useMutation } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { getErrorMessage } from '../services/api'
import { reportsService } from '../services/reports.service'
import type { ReportFormat } from '../types'

export type ReportKind = 'assets' | 'audit' | 'campaign'

export function useDownloadReport() {
  return useMutation({
    mutationFn: ({ kind, format, campaignId }: { kind: ReportKind; format: ReportFormat; campaignId?: string }) => {
      if (kind === 'campaign' && campaignId) return reportsService.downloadCampaign(campaignId, format)
      if (kind === 'audit') return reportsService.downloadAudit(format)
      return reportsService.downloadAssets(format)
    },
    onSuccess: () => toast.success('Report downloaded'),
    onError: (error: unknown) => toast.error(getErrorMessage(error))
  })
}
