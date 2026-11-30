import { useState } from 'react'
import type { FormEvent } from 'react'
import { Plus, Trash2 } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { EmptyState } from '../components/common/EmptyState'
import { ErrorState } from '../components/common/ErrorState'
import { LoadingSpinner } from '../components/common/LoadingSpinner'
import { Modal } from '../components/common/Modal'
import { useCreateSavedView, useDeleteSavedView, useSavedViews } from '../hooks/useSavedViews'

export function SavedViewsPage() {
  const { t } = useTranslation()
  const { data, isLoading, isError, refetch } = useSavedViews()
  const create = useCreateSavedView()
  const remove = useDeleteSavedView()
  const [open, setOpen] = useState(false)
  const [name, setName] = useState('')
  const [filtersJson, setFiltersJson] = useState('{}')
  const [isShared, setIsShared] = useState(false)

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    await create.mutateAsync({ name: name.trim(), filtersJson: filtersJson.trim() || '{}', isShared })
    setOpen(false); setName(''); setFiltersJson('{}'); setIsShared(false)
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t('pages.savedViews.title')}</h1>
          <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('pages.savedViews.subtitle')}</p>
        </div>
        <button type="button" className="btn-primary self-start" onClick={() => setOpen(true)}><Plus className="h-4 w-4" /> {t('common.create')}</button>
      </div>

      <div className="card overflow-hidden">
        {isLoading ? (
          <div className="flex min-h-48 items-center justify-center"><LoadingSpinner label={t('common.loading')} /></div>
        ) : isError ? (
          <div className="p-4"><ErrorState onRetry={() => void refetch()} /></div>
        ) : !data?.length ? (
          <EmptyState title={t('common.noData')} />
        ) : (
          <ul className="divide-y divide-slate-100 dark:divide-slate-700">
            {data.map((view) => (
              <li key={view.id} className="flex flex-wrap items-center gap-3 px-5 py-4">
                <div className="min-w-0 flex-1">
                  <p className="text-sm font-semibold text-slate-800 dark:text-slate-100">{view.name}</p>
                  <p className="mt-0.5 truncate font-mono text-xs text-slate-500 dark:text-slate-400">{view.filtersJson}{view.isShared ? ' · shared' : ''}</p>
                </div>
                <button type="button" className="rounded-lg p-2 text-slate-500 dark:text-slate-400 hover:bg-red-50 dark:bg-red-900/20 hover:text-red-600 dark:hover:bg-red-900/30" onClick={() => void remove.mutateAsync(view.id)} aria-label={`${t('common.delete')} ${view.name}`}>
                  <Trash2 className="h-4 w-4" />
                </button>
              </li>
            ))}
          </ul>
        )}
      </div>

      <Modal open={open} onClose={() => setOpen(false)} title={`${t('common.create')} ${t('pages.savedViews.title')}`}>
        <form onSubmit={(event) => void submit(event)} className="space-y-4">
          <div>
            <label className="label-field" htmlFor="view-name">{t('common.name')} *</label>
            <input id="view-name" className="input-field" value={name} onChange={(event) => setName(event.target.value)} required autoFocus />
          </div>
          <div>
            <label className="label-field" htmlFor="view-filters">Filters (JSON)</label>
            <textarea id="view-filters" className="input-field min-h-24 resize-y font-mono text-xs" value={filtersJson} onChange={(event) => setFiltersJson(event.target.value)} />
          </div>
          <label className="flex items-center gap-2 text-sm text-slate-700 dark:text-slate-200">
            <input type="checkbox" checked={isShared} onChange={(event) => setIsShared(event.target.checked)} /> Share with your team
          </label>
          <div className="flex flex-col-reverse gap-3 pt-2 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => setOpen(false)} disabled={create.isPending}>{t('common.cancel')}</button>
            <button type="submit" className="btn-primary" disabled={create.isPending || !name.trim()}>{t('common.save')}</button>
          </div>
        </form>
      </Modal>
    </div>
  )
}
