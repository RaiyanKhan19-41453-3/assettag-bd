import { api } from './api'
import type { ReportFormat } from '../types'

function downloadBlob(blob: Blob, filename: string): void {
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = filename
  document.body.appendChild(link)
  link.click()
  link.remove()
  // Give the browser a chance to start the download before revoking the URL.
  window.setTimeout(() => URL.revokeObjectURL(url), 10_000)
}

export const reportsService = {
  downloadAssets: async (format: ReportFormat): Promise<void> => {
    const response = await api.get<Blob>('/reports/assets', { params: { format }, responseType: 'blob' })
    downloadBlob(response.data, `assets.${format}`)
  },

  downloadAudit: async (format: ReportFormat): Promise<void> => {
    const response = await api.get<Blob>('/reports/audit', { params: { format }, responseType: 'blob' })
    downloadBlob(response.data, `audit-report.${format}`)
  },

  downloadCampaign: async (id: string, format: ReportFormat): Promise<void> => {
    const response = await api.get<Blob>(`/reports/campaigns/${id}`, { params: { format }, responseType: 'blob' })
    downloadBlob(response.data, `campaign-${id}.${format}`)
  }
}
