import { useState } from 'react'
import type { FormEvent } from 'react'
import { CalendarClock, Plus, Trash2, Wrench } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { EmptyState } from '../components/common/EmptyState'
import { ErrorState } from '../components/common/ErrorState'
import { LoadingSpinner } from '../components/common/LoadingSpinner'
import { Modal } from '../components/common/Modal'
import { Pagination } from '../components/common/Pagination'
import { useAssets } from '../hooks/useAssets'
import {
  useCreateMaintenanceSchedule,
  useDeleteMaintenanceSchedule,
  useGenerateMaintenanceTicket,
  useMaintenanceSchedules,
  useUpdateMaintenanceSchedule
} from '../hooks/useMaintenanceSchedules'
import { toDateInputValue } from '../constants'
import { formatDate } from '../utils/format'

export function MaintenanceSchedulesPage() {
  const { t } = useTranslation()
  const { data, isLoading, isError, refetch } = useMaintenanceSchedules()
  const { data: assets } = useAssets({ pageNumber: 1, pageSize: 100 })
  const create = useCreateMaintenanceSchedule()
  const update = useUpdateMaintenanceSchedule()
  const remove = useDeleteMaintenanceSchedule()
  const generate = useGenerateMaintenanceTicket()

  const [open, setOpen] = useState(false)
  const [assetId, setAssetId] = useState('')
  const [title, setTitle] = useState('')
  const [intervalDays, setIntervalDays] = useState(90)
  const [nextDueDate, setNextDueDate] = useState('')
  const [page, setPage] = useState(1)

  const all = data ?? []
  const totalPages = Math.max(1, Math.ceil(all.length / 10))
  const visible = all.slice((page - 1) * 10, page * 10)

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    await create.mutateAsync({
      assetId,
      title: title.trim(),
      intervalDays: Number(intervalDays),
      nextDueDate,
      isActive: true
    })
    setOpen(false)
    setAssetId(''); setTitle(''); setIntervalDays(90); setNextDueDate('')
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t('pages.maintenance.title')}</h1>
          <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('pages.maintenance.subtitle')}</p>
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
              {visible.map((schedule) => (
                <li key={schedule.id} className="flex flex-wrap items-center gap-3 px-5 py-4">
                  <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-amber-50 dark:bg-amber-900/20 text-amber-600 dark:bg-amber-900/30">
                    <CalendarClock className="h-4 w-4" />
                  </div>
                  <div className="min-w-0 flex-1">
                    <p className="text-sm font-semibold text-slate-800 dark:text-slate-100">{schedule.title}</p>
                    <p className="mt-0.5 text-xs text-slate-500 dark:text-slate-400">
                      {schedule.assetTag ?? schedule.assetName ?? schedule.assetId} · every {schedule.intervalDays} days · due {formatDate(schedule.nextDueDate)}
                      {schedule.isActive === false ? ' · paused' : ''}
                    </p>
                  </div>
                  <button type="button" className="btn-secondary px-3 py-1.5 text-xs" onClick={() => void generate.mutateAsync(schedule.id)}>
                    <Wrench className="h-3.5 w-3.5" /> Generate
                  </button>
                  <button type="button" className="text-xs font-semibold text-brand-600 dark:text-brand-300 hover:underline" onClick={() => void update.mutateAsync({ id: schedule.id, data: { isActive: schedule.isActive === false } })}>
                    {schedule.isActive === false ? 'Resume' : 'Pause'}
                  </button>
                  <button type="button" className="rounded-lg p-2 text-slate-500 dark:text-slate-400 hover:bg-red-50 dark:bg-red-900/20 hover:text-red-600 dark:hover:bg-red-900/30" onClick={() => void remove.mutateAsync(schedule.id)} aria-label={`${t('common.delete')} ${schedule.title}`}>
                    <Trash2 className="h-4 w-4" />
                  </button>
                </li>
              ))}
            </ul>
            <Pagination pageNumber={page} totalPages={totalPages} onChange={setPage} totalCount={all.length} pageSize={10} />
          </>
        )}
      </div>

      <Modal open={open} onClose={() => setOpen(false)} title={`${t('common.create')} ${t('pages.maintenance.title')}`}>
        <form onSubmit={(event) => void submit(event)} className="space-y-4">
          <div>
            <label className="label-field" htmlFor="schedule-asset">Asset *</label>
            <select id="schedule-asset" className="input-field" value={assetId} onChange={(event) => setAssetId(event.target.value)} required>
              <option value="">Select an asset…</option>
              {(assets?.items ?? []).map((asset) => <option key={asset.id} value={asset.id}>{asset.assetTag} · {asset.name}</option>)}
            </select>
          </div>
          <div>
            <label className="label-field" htmlFor="schedule-title">{t('common.name')} *</label>
            <input id="schedule-title" className="input-field" value={title} onChange={(event) => setTitle(event.target.value)} placeholder="e.g. Quarterly inspection" required />
          </div>
          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label className="label-field" htmlFor="schedule-interval">Interval (days)</label>
              <input id="schedule-interval" type="number" min={1} className="input-field" value={intervalDays} onChange={(event) => setIntervalDays(Number(event.target.value))} required />
            </div>
            <div>
              <label className="label-field" htmlFor="schedule-due">Next due date *</label>
              <input id="schedule-due" type="date" className="input-field" value={toDateInputValue(nextDueDate) || nextDueDate} onChange={(event) => setNextDueDate(event.target.value)} required />
            </div>
          </div>
          <div className="flex flex-col-reverse gap-3 pt-2 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => setOpen(false)} disabled={create.isPending}>{t('common.cancel')}</button>
            <button type="submit" className="btn-primary" disabled={create.isPending || !assetId}>{t('common.create')}</button>
          </div>
        </form>
      </Modal>
    </div>
  )
}
