import { useState } from 'react'
import { BarChart3, Download, FileSpreadsheet } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { useAuditCampaigns } from '../hooks/useAuditCampaigns'
import { useDownloadReport } from '../hooks/useReports'
import type { ReportFormat } from '../types'

interface ReportCardProps {
  title: string
  description: string
  icon: typeof BarChart3
  onDownload: (format: ReportFormat) => void
  busy: boolean
}

function ReportCard({ title, description, icon: Icon, onDownload, busy }: ReportCardProps) {
  return (
    <div className="card p-5">
      <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-brand-50 dark:bg-brand-900/40 text-brand-600 dark:bg-brand-900/40 dark:text-brand-200">
        <Icon className="h-5 w-5" />
      </div>
      <h2 className="mt-4 text-base font-bold text-slate-900 dark:text-slate-100">{title}</h2>
      <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{description}</p>
      <div className="mt-5 flex gap-2">
        <button type="button" className="btn-secondary flex-1 py-2 text-xs" disabled={busy} onClick={() => onDownload('xlsx')}>
          <Download className="h-3.5 w-3.5" /> XLSX
        </button>
        <button type="button" className="btn-secondary flex-1 py-2 text-xs" disabled={busy} onClick={() => onDownload('csv')}>
          <Download className="h-3.5 w-3.5" /> CSV
        </button>
      </div>
    </div>
  )
}

export function ReportsPage() {
  const { t } = useTranslation()
  const download = useDownloadReport()
  const { data: campaigns } = useAuditCampaigns()
  const [campaignId, setCampaignId] = useState('')

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t('pages.reports.title')}</h1>
        <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('pages.reports.subtitle')}</p>
      </div>

      <div className="card p-4">
        <label className="label-field" htmlFor="campaign-select">Audit campaign</label>
        <select id="campaign-select" className="input-field max-w-md" value={campaignId} onChange={(event) => setCampaignId(event.target.value)}>
          <option value="">Select a campaign…</option>
          {(campaigns ?? []).map((campaign) => <option key={campaign.id} value={campaign.id}>{campaign.name}</option>)}
        </select>
      </div>

      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        <ReportCard
          title="Asset register"
          description="Every asset with its status, assignee, purchase details and location."
          icon={FileSpreadsheet}
          busy={download.isPending}
          onDownload={(format) => void download.mutateAsync({ kind: 'assets', format })}
        />
        <ReportCard
          title="Audit report"
          description="Recent audit activity and counted items across campaigns."
          icon={BarChart3}
          busy={download.isPending}
          onDownload={(format) => void download.mutateAsync({ kind: 'audit', format })}
        />
        <ReportCard
          title="Campaign report"
          description="Open an audit campaign to download its specific report."
          icon={Download}
          busy={download.isPending || !campaignId}
          onDownload={(format) => { if (campaignId) void download.mutateAsync({ kind: 'campaign', format, campaignId }) }}
        />
      </div>

      <p className="text-xs text-slate-500 dark:text-slate-400">
        Campaign-specific exports are available from each audit campaign detail page.
      </p>
    </div>
  )
}
