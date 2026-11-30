import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { Play, Plus, CheckCircle2 } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { EmptyState } from '../components/common/EmptyState'
import { ErrorState } from '../components/common/ErrorState'
import { LoadingSpinner } from '../components/common/LoadingSpinner'
import { Modal } from '../components/common/Modal'
import { Pagination } from '../components/common/Pagination'
import {
  useAuditCampaigns,
  useCompleteAuditCampaign,
  useCreateAuditCampaign,
  useStartAuditCampaign
} from '../hooks/useAuditCampaigns'
import { formatDate } from '../utils/format'

export function AuditCampaignsPage() {
  const { t } = useTranslation()
  const { data, isLoading, isError, refetch } = useAuditCampaigns()
  const create = useCreateAuditCampaign()
  const start = useStartAuditCampaign()
  const complete = useCompleteAuditCampaign()
  const [open, setOpen] = useState(false)
  const [name, setName] = useState('')
  const [notes, setNotes] = useState('')
  const [page, setPage] = useState(1)

  const all = data ?? []
  const totalPages = Math.max(1, Math.ceil(all.length / 10))
  const visible = all.slice((page - 1) * 10, page * 10)

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    await create.mutateAsync({ name: name.trim(), notes: notes.trim() || null })
    setOpen(false); setName(''); setNotes('')
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t('pages.campaigns.title')}</h1>
          <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('pages.campaigns.subtitle')}</p>
        </div>
        <button type="button" className="btn-primary self-start" onClick={() => setOpen(true)}>
          <Plus className="h-4 w-4" /> {t('common.create')}
        </button>
      </div>

      <div className="card overflow-hidden">
        {isLoading ? (
          <div className="flex min-h-48 items-center justify-center"><LoadingSpinner label={t('common.loading')} /></div>
        ) : isError ? (
          <div className="p-4"><ErrorState onRetry={() => void refetch()} /></div>
        ) : all.length === 0 ? (
          <EmptyState title={t('common.noData')} />
        ) : (
          <>
            <ul className="divide-y divide-slate-100 dark:divide-slate-700">
              {visible.map((campaign) => (
                <li key={campaign.id} className="flex flex-wrap items-center gap-3 px-5 py-4">
                  <div className="min-w-0 flex-1">
                    <Link to={`/audit-campaigns/${campaign.id}`} className="text-sm font-semibold text-brand-700 dark:text-brand-300 hover:underline dark:text-brand-300">
                      {campaign.name}
                    </Link>
                    <p className="mt-0.5 text-xs text-slate-500 dark:text-slate-400">
                      {campaign.status} · {formatDate(campaign.startedAt ?? campaign.createdAt)}
                      {campaign.totalItems !== undefined && ` · ${campaign.countedItems ?? 0}/${campaign.totalItems} counted`}
                    </p>
                  </div>
                  {campaign.status === 'Draft' && (
                    <button type="button" className="btn-secondary px-3 py-1.5 text-xs" onClick={() => void start.mutateAsync(campaign.id)}>
                      <Play className="h-3.5 w-3.5" /> Start
                    </button>
                  )}
                  {campaign.status === 'InProgress' && (
                    <button type="button" className="btn-secondary px-3 py-1.5 text-xs" onClick={() => void complete.mutateAsync(campaign.id)}>
                      <CheckCircle2 className="h-3.5 w-3.5" /> Complete
                    </button>
                  )}
                </li>
              ))}
            </ul>
            <Pagination pageNumber={page} totalPages={totalPages} onChange={setPage} totalCount={all.length} pageSize={10} />
          </>
        )}
      </div>

      <Modal open={open} onClose={() => setOpen(false)} title={`${t('common.create')} ${t('pages.campaigns.title')}`}>
        <form onSubmit={(event) => void submit(event)} className="space-y-4">
          <div>
            <label className="label-field" htmlFor="campaign-name">{t('common.name')} *</label>
            <input id="campaign-name" className="input-field" value={name} onChange={(event) => setName(event.target.value)} required autoFocus />
          </div>
          <div>
            <label className="label-field" htmlFor="campaign-notes">{t('common.notes')}</label>
            <textarea id="campaign-notes" className="input-field min-h-24 resize-y" value={notes} onChange={(event) => setNotes(event.target.value)} />
          </div>
          <div className="flex flex-col-reverse gap-3 pt-2 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => setOpen(false)} disabled={create.isPending}>{t('common.cancel')}</button>
            <button type="submit" className="btn-primary" disabled={create.isPending}>{t('common.create')}</button>
          </div>
        </form>
      </Modal>
    </div>
  )
}
