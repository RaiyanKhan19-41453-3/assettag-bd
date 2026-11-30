import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { ArrowUpRight, CalendarDays, Laptop, ShieldCheck, Wrench } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { EmptyState } from '../components/common/EmptyState'
import { ErrorState } from '../components/common/ErrorState'
import { LoadingSpinner } from '../components/common/LoadingSpinner'
import { Modal } from '../components/common/Modal'
import { QRCodeImage } from '../components/common/QRCodeImage'
import { categoryKey } from '../constants'
import { useAuth } from '../context/AuthContext'
import { useMyAssets } from '../hooks/useMyAssets'
import { useReportMaintenance } from '../hooks/useMaintenance'
import type { Asset } from '../types'
import { formatDate } from '../utils/format'

function dueInfo(asset: Asset): { overdue: boolean; days: number } | null {
  const raw = asset.dueDate ?? asset.currentAssignmentDueDate
  if (!raw) return null
  const due = new Date(raw).getTime()
  if (Number.isNaN(due)) return null
  const days = Math.ceil((due - Date.now()) / (1000 * 60 * 60 * 24))
  return { overdue: days < 0, days }
}

export function MyAssetsPage() {
  const { t } = useTranslation()
  const { user } = useAuth()
  const { data: assets, isLoading, isError, refetch } = useMyAssets()
  const report = useReportMaintenance()
  const [reporting, setReporting] = useState<Asset | null>(null)
  const [issue, setIssue] = useState('')

  if (isLoading) {
    return <div className="card flex min-h-64 items-center justify-center"><LoadingSpinner label={t('common.loading')} /></div>
  }

  if (isError) {
    return <ErrorState onRetry={() => void refetch()} />
  }

  const submitReport = async (event: FormEvent) => {
    event.preventDefault()
    if (!reporting || !issue.trim()) return
    await report.mutateAsync({ assetId: reporting.id, issueDescription: issue.trim() })
    setReporting(null)
    setIssue('')
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t('pages.myAssets.title')}</h1>
        <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">
          {t('pages.myAssets.subtitle')}{user ? ` ${user.fullName}, please look after them.` : ''}
        </p>
      </div>

      {!assets?.length ? (
        <div className="card">
          <EmptyState
            title="No assets assigned to you"
            description="When the IT team assigns you a laptop, phone or other equipment, it will appear here."
          />
        </div>
      ) : (
        <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
          {assets.map((asset) => {
            const due = dueInfo(asset)
            return (
              <div key={asset.id} className="card overflow-hidden">
                {due && (
                  <div className={`flex items-center gap-2 px-5 py-2.5 text-xs font-medium ${due.overdue ? 'bg-red-50 dark:bg-red-900/20 text-red-700 dark:bg-red-900/20 dark:text-red-300' : 'bg-amber-50 dark:bg-amber-900/20 text-amber-700 dark:bg-amber-900/20 dark:text-amber-300'}`}>
                    <CalendarDays className="h-3.5 w-3.5" />
                    {due.overdue
                      ? `Handover overdue by ${Math.abs(due.days)} day${Math.abs(due.days) === 1 ? '' : 's'}`
                      : due.days === 0 ? 'Handover due today' : `Handover due in ${due.days} day${due.days === 1 ? '' : 's'}`}
                  </div>
                )}
                <div className="flex items-start gap-4 p-5">
                  {asset.qrCodeBase64 ? (
                    <QRCodeImage base64={asset.qrCodeBase64} tag={asset.assetTag} className="h-20 w-20" />
                  ) : (
                    <div className="flex h-20 w-20 items-center justify-center rounded-lg bg-slate-100 dark:bg-slate-700 text-slate-400 dark:bg-slate-800">
                      <Laptop className="h-8 w-8" />
                    </div>
                  )}
                  <div className="min-w-0 flex-1">
                    <p className="truncate font-semibold text-slate-900 dark:text-slate-100">{asset.name}</p>
                    <p className="mt-1 font-mono text-xs text-brand-700 dark:text-brand-300">{asset.assetTag}</p>
                    <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">{t(categoryKey(asset.category))}</p>
                  </div>
                </div>

                <dl className="grid grid-cols-2 gap-3 border-t border-slate-100 dark:border-slate-700 bg-slate-50 dark:bg-slate-900/60 px-5 py-3 text-xs dark:border-slate-700 dark:bg-slate-800/40">
                  <div>
                    <dt className="flex items-center gap-1 text-slate-500 dark:text-slate-400"><CalendarDays className="h-3 w-3" /> Assigned</dt>
                    <dd className="mt-0.5 font-medium text-slate-800 dark:text-slate-100">{formatDate(asset.assignedDate)}</dd>
                  </div>
                  <div>
                    <dt className="flex items-center gap-1 text-slate-500 dark:text-slate-400"><ShieldCheck className="h-3 w-3" /> Warranty</dt>
                    <dd className="mt-0.5 font-medium text-slate-800 dark:text-slate-100">{formatDate(asset.warrantyExpiryDate)}</dd>
                  </div>
                </dl>

                <div className="flex items-center justify-between px-5 py-3">
                  <Link to={`/assets/${asset.id}`} className="inline-flex items-center gap-1 text-xs font-semibold text-brand-600 dark:text-brand-300 hover:underline dark:text-brand-300">
                    View details <ArrowUpRight className="h-3.5 w-3.5" />
                  </Link>
                  <button type="button" className="inline-flex items-center gap-1 text-xs font-semibold text-amber-600 hover:underline" onClick={() => { setReporting(asset); setIssue('') }}>
                    <Wrench className="h-3.5 w-3.5" /> {t('asset.reportIssue')}
                  </button>
                </div>
              </div>
            )
          })}
        </div>
      )}

      <Modal open={Boolean(reporting)} onClose={() => setReporting(null)} title={`${t('asset.reportIssue')}${reporting ? ` · ${reporting.name}` : ''}`}>
        <form onSubmit={(event) => void submitReport(event)} className="space-y-4">
          <div>
            <label className="label-field" htmlFor="my-issue">Issue description *</label>
            <textarea id="my-issue" className="input-field min-h-28 resize-y" value={issue} onChange={(event) => setIssue(event.target.value)} placeholder="Describe the problem" maxLength={2000} required autoFocus />
          </div>
          <div className="flex flex-col-reverse gap-3 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => setReporting(null)} disabled={report.isPending}>{t('common.cancel')}</button>
            <button type="submit" className="btn-primary" disabled={report.isPending || !issue.trim()}>{t('asset.reportIssue')}</button>
          </div>
        </form>
      </Modal>
    </div>
  )
}
