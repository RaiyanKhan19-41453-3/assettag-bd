import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useParams } from 'react-router-dom'
import { ArrowLeft, Download, Play, CheckCircle2 } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { EmptyState } from '../components/common/EmptyState'
import { ErrorState } from '../components/common/ErrorState'
import { LoadingSpinner } from '../components/common/LoadingSpinner'
import { Pagination } from '../components/common/Pagination'
import { AUDIT_ITEM_STATUSES } from '../constants'
import {
  useAuditCampaign,
  useCompleteAuditCampaign,
  useCountAuditAsset,
  useStartAuditCampaign
} from '../hooks/useAuditCampaigns'
import { useDownloadReport } from '../hooks/useReports'
import { enqueueCount } from '../services/offlineQueue'
import type { AuditItemStatus, ReportFormat } from '../types'
import { formatDateTime } from '../utils/format'

export function AuditCampaignDetailPage() {
  const { id } = useParams<{ id: string }>()
  const { t } = useTranslation()
  const { data, isLoading, isError, refetch } = useAuditCampaign(id)
  const start = useStartAuditCampaign()
  const complete = useCompleteAuditCampaign()
  const count = useCountAuditAsset(id ?? '')
  const download = useDownloadReport()

  const [assetTag, setAssetTag] = useState('')
  const [status, setStatus] = useState<AuditItemStatus>('Found')
  const [notes, setNotes] = useState('')
  const [page, setPage] = useState(1)

  if (isLoading) return <div className="card flex min-h-64 items-center justify-center"><LoadingSpinner label={t('common.loading')} /></div>
  if (isError || !data) return <ErrorState onRetry={() => void refetch()} />

  const items = data.items ?? []
  const totalPages = Math.max(1, Math.ceil(items.length / 10))
  const visible = items.slice((page - 1) * 10, page * 10)

  const submitCount = async (event: FormEvent) => {
    event.preventDefault()
    const tag = assetTag.trim().toUpperCase()
    if (!tag || !id) return
    if (!navigator.onLine) {
      enqueueCount({ campaignId: id, assetTag: tag, status, notes: notes.trim() || null })
    } else {
      await count.mutateAsync({ assetTag: tag, status, notes: notes.trim() || null })
    }
    setAssetTag(''); setNotes('')
  }

  const exportReport = (format: ReportFormat) => {
    if (id) void download.mutateAsync({ kind: 'campaign', format, campaignId: id })
  }

  return (
    <div className="space-y-6">
      <Link to="/audit-campaigns" className="inline-flex items-center gap-1.5 text-sm text-brand-600 dark:text-brand-300 hover:underline dark:text-brand-300">
        <ArrowLeft className="h-4 w-4" /> {t('nav.campaigns')}
      </Link>

      <div className="flex flex-col gap-3 sm:flex-row sm:items-start sm:justify-between">
        <div>
          <div className="flex flex-wrap items-center gap-3">
            <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{data.name}</h1>
            <span className="rounded-full bg-brand-50 dark:bg-brand-900/40 px-2.5 py-0.5 text-xs font-medium text-brand-700 dark:bg-brand-900/40 dark:text-brand-200">{data.status}</span>
          </div>
          <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">
            {data.notes || 'No notes'} · {formatDateTime(data.startedAt ?? data.createdAt)}
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          {data.status === 'Draft' && (
            <button type="button" className="btn-primary" onClick={() => void start.mutateAsync(data.id)}><Play className="h-4 w-4" /> Start</button>
          )}
          {data.status === 'InProgress' && (
            <button type="button" className="btn-primary" onClick={() => void complete.mutateAsync(data.id)}><CheckCircle2 className="h-4 w-4" /> Complete</button>
          )}
          <button type="button" className="btn-secondary" onClick={() => exportReport('xlsx')}><Download className="h-4 w-4" /> XLSX</button>
          <button type="button" className="btn-secondary" onClick={() => exportReport('csv')}><Download className="h-4 w-4" /> CSV</button>
        </div>
      </div>

      <div className="grid gap-4 lg:grid-cols-3">
        <div className="card p-5 lg:col-span-1">
          <h2 className="text-base font-bold text-slate-900 dark:text-slate-100">{t('scanner.count')}</h2>
          <form onSubmit={(event) => void submitCount(event)} className="mt-4 space-y-4">
            <div>
              <label className="label-field" htmlFor="count-tag">Asset tag *</label>
              <input id="count-tag" className="input-field font-mono uppercase" value={assetTag} onChange={(event) => setAssetTag(event.target.value)} placeholder="ATBD-LAP-2026-000001" required />
            </div>
            <div>
              <label className="label-field" htmlFor="count-status">Status</label>
              <select id="count-status" className="input-field" value={status} onChange={(event) => setStatus(event.target.value as AuditItemStatus)}>
                {AUDIT_ITEM_STATUSES.map((item) => <option key={item} value={item}>{item}</option>)}
              </select>
            </div>
            <div>
              <label className="label-field" htmlFor="count-notes">{t('common.notes')}</label>
              <textarea id="count-notes" className="input-field min-h-20 resize-y" value={notes} onChange={(event) => setNotes(event.target.value)} />
            </div>
            <button type="submit" className="btn-primary w-full" disabled={count.isPending || !assetTag.trim()}>
              {t('scanner.count')}
            </button>
            {!navigator.onLine && <p className="text-xs text-amber-600">Offline — counts are queued until you reconnect.</p>}
          </form>
        </div>

        <div className="card overflow-hidden lg:col-span-2">
          <div className="flex items-center justify-between border-b border-slate-200 dark:border-slate-700 px-5 py-4 dark:border-slate-700">
            <h2 className="text-base font-bold text-slate-900 dark:text-slate-100">Counted items</h2>
            <span className="text-xs text-slate-500 dark:text-slate-400">{data.countedItems ?? items.length} / {data.totalItems ?? items.length}</span>
          </div>
          {items.length === 0 ? (
            <EmptyState title={t('common.noData')} />
          ) : (
            <>
              <ul className="divide-y divide-slate-100 dark:divide-slate-700">
                {visible.map((item) => (
                  <li key={item.id} className="flex flex-wrap items-center gap-3 px-5 py-3.5">
                    <div className="min-w-0 flex-1">
                      <p className="text-sm font-medium text-slate-800 dark:text-slate-100">{item.assetName ?? item.assetTag}</p>
                      <p className="font-mono text-xs text-brand-700 dark:text-brand-300">{item.assetTag}</p>
                      {item.notes && <p className="mt-0.5 text-xs text-slate-500 dark:text-slate-400">{item.notes}</p>}
                    </div>
                    <span className="rounded-full bg-slate-100 dark:bg-slate-700 px-2.5 py-0.5 text-xs font-medium text-slate-600 dark:bg-slate-700 dark:text-slate-200">{item.status}</span>
                  </li>
                ))}
              </ul>
              <Pagination pageNumber={page} totalPages={totalPages} onChange={setPage} totalCount={items.length} pageSize={10} />
            </>
          )}
        </div>
      </div>
    </div>
  )
}
