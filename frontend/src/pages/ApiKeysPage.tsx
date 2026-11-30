import { useState } from 'react'
import type { FormEvent } from 'react'
import { Copy, Plus, Trash2 } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { EmptyState } from '../components/common/EmptyState'
import { ErrorState } from '../components/common/ErrorState'
import { LoadingSpinner } from '../components/common/LoadingSpinner'
import { Modal } from '../components/common/Modal'
import { useApiKeys, useCreateApiKey, useDeleteApiKey } from '../hooks/useApiKeys'
import type { ApiKeyResult } from '../types'
import { formatDate } from '../utils/format'

export function ApiKeysPage() {
  const { t } = useTranslation()
  const { data, isLoading, isError, refetch } = useApiKeys()
  const create = useCreateApiKey()
  const remove = useDeleteApiKey()
  const [open, setOpen] = useState(false)
  const [name, setName] = useState('')
  const [created, setCreated] = useState<ApiKeyResult | null>(null)

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    const result = await create.mutateAsync(name.trim())
    setCreated(result)
    setOpen(false)
    setName('')
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t('pages.apiKeys.title')}</h1>
          <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('pages.apiKeys.subtitle')}</p>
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
            {data.map((key) => (
              <li key={key.id} className="flex flex-wrap items-center gap-3 px-5 py-4">
                <div className="min-w-0 flex-1">
                  <p className="text-sm font-semibold text-slate-800 dark:text-slate-100">{key.name}</p>
                  <p className="mt-0.5 font-mono text-xs text-brand-700 dark:text-brand-300">{key.prefix ?? '••••'} · created {formatDate(key.createdAt)}</p>
                </div>
                {key.revokedAt ? (
                  <span className="text-xs text-slate-400">Revoked</span>
                ) : (
                  <button type="button" className="rounded-lg p-2 text-slate-500 dark:text-slate-400 hover:bg-red-50 dark:bg-red-900/20 hover:text-red-600 dark:hover:bg-red-900/30" onClick={() => void remove.mutateAsync(key.id)} aria-label={`Revoke ${key.name}`}>
                    <Trash2 className="h-4 w-4" />
                  </button>
                )}
              </li>
            ))}
          </ul>
        )}
      </div>

      <Modal open={open} onClose={() => setOpen(false)} title={`${t('common.create')} ${t('pages.apiKeys.title')}`}>
        <form onSubmit={(event) => void submit(event)} className="space-y-4">
          <div>
            <label className="label-field" htmlFor="key-name">{t('common.name')} *</label>
            <input id="key-name" className="input-field" value={name} onChange={(event) => setName(event.target.value)} required autoFocus />
          </div>
          <div className="flex flex-col-reverse gap-3 pt-2 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => setOpen(false)} disabled={create.isPending}>{t('common.cancel')}</button>
            <button type="submit" className="btn-primary" disabled={create.isPending || !name.trim()}>{t('common.create')}</button>
          </div>
        </form>
      </Modal>

      <Modal open={Boolean(created)} onClose={() => setCreated(null)} title="API key created">
        <p className="text-sm text-slate-600 dark:text-slate-300">Copy this key now — it will not be shown again.</p>
        {created?.key && (
          <div className="mt-4 flex items-center gap-2 rounded-lg border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-slate-900 p-3 dark:border-slate-700 dark:bg-slate-800">
            <code className="min-w-0 flex-1 break-all font-mono text-xs text-brand-700 dark:text-brand-300">{created.key}</code>
            <button type="button" className="btn-secondary px-2 py-1.5 text-xs" onClick={() => { void navigator.clipboard?.writeText(created.key ?? ''); }}>
              <Copy className="h-3.5 w-3.5" /> Copy
            </button>
          </div>
        )}
        <div className="mt-6 flex justify-end">
          <button type="button" className="btn-primary" onClick={() => setCreated(null)}>{t('common.close')}</button>
        </div>
      </Modal>
    </div>
  )
}
