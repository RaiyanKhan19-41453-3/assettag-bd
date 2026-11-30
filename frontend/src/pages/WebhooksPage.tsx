import { useState } from 'react'
import type { FormEvent } from 'react'
import { Copy, Plus, Trash2, Webhook as WebhookIcon } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { EmptyState } from '../components/common/EmptyState'
import { ErrorState } from '../components/common/ErrorState'
import { LoadingSpinner } from '../components/common/LoadingSpinner'
import { Modal } from '../components/common/Modal'
import { useCreateWebhook, useDeleteWebhook, useWebhookDeliveries, useWebhooks } from '../hooks/useWebhooks'
import type { Webhook } from '../types'
import { formatDateTime } from '../utils/format'

export function WebhooksPage() {
  const { t } = useTranslation()
  const { data, isLoading, isError, refetch } = useWebhooks()
  const create = useCreateWebhook()
  const remove = useDeleteWebhook()
  const [open, setOpen] = useState(false)
  const [name, setName] = useState('')
  const [url, setUrl] = useState('')
  const [eventsCsv, setEventsCsv] = useState('AssetCreated,AssetAssigned')
  const [created, setCreated] = useState<Webhook | null>(null)
  const [deliveriesFor, setDeliveriesFor] = useState<string | null>(null)
  const { data: deliveries, isLoading: deliveriesLoading } = useWebhookDeliveries(deliveriesFor)

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    const result = await create.mutateAsync({ name: name.trim(), url: url.trim(), eventsCsv: eventsCsv.trim() })
    setCreated(result)
    setOpen(false); setName(''); setUrl('')
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t('pages.webhooks.title')}</h1>
          <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('pages.webhooks.subtitle')}</p>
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
            {data.map((hook) => (
              <li key={hook.id} className="flex flex-wrap items-center gap-3 px-5 py-4">
                <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-brand-50 dark:bg-brand-900/40 text-brand-600 dark:bg-brand-900/40 dark:text-brand-200"><WebhookIcon className="h-4 w-4" /></div>
                <div className="min-w-0 flex-1">
                  <p className="text-sm font-semibold text-slate-800 dark:text-slate-100">{hook.name}</p>
                  <p className="mt-0.5 truncate text-xs text-slate-500 dark:text-slate-400">{hook.url} · {hook.eventsCsv}</p>
                </div>
                <button type="button" className="text-xs font-semibold text-brand-600 dark:text-brand-300 hover:underline" onClick={() => setDeliveriesFor(hook.id)}>Deliveries</button>
                <button type="button" className="rounded-lg p-2 text-slate-500 dark:text-slate-400 hover:bg-red-50 dark:bg-red-900/20 hover:text-red-600 dark:hover:bg-red-900/30" onClick={() => void remove.mutateAsync(hook.id)} aria-label={`${t('common.delete')} ${hook.name}`}>
                  <Trash2 className="h-4 w-4" />
                </button>
              </li>
            ))}
          </ul>
        )}
      </div>

      <Modal open={open} onClose={() => setOpen(false)} title={`${t('common.create')} ${t('pages.webhooks.title')}`}>
        <form onSubmit={(event) => void submit(event)} className="space-y-4">
          <div>
            <label className="label-field" htmlFor="hook-name">{t('common.name')} *</label>
            <input id="hook-name" className="input-field" value={name} onChange={(event) => setName(event.target.value)} required autoFocus />
          </div>
          <div>
            <label className="label-field" htmlFor="hook-url">Endpoint URL *</label>
            <input id="hook-url" type="url" className="input-field" value={url} onChange={(event) => setUrl(event.target.value)} placeholder="https://example.com/hooks/assets" required />
          </div>
          <div>
            <label className="label-field" htmlFor="hook-events">Events (comma separated)</label>
            <input id="hook-events" className="input-field" value={eventsCsv} onChange={(event) => setEventsCsv(event.target.value)} />
          </div>
          <div className="flex flex-col-reverse gap-3 pt-2 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => setOpen(false)} disabled={create.isPending}>{t('common.cancel')}</button>
            <button type="submit" className="btn-primary" disabled={create.isPending || !name.trim() || !url.trim()}>{t('common.create')}</button>
          </div>
        </form>
      </Modal>

      <Modal open={Boolean(created)} onClose={() => setCreated(null)} title="Webhook created">
        <p className="text-sm text-slate-600 dark:text-slate-300">Copy the signing secret now — it will not be shown again.</p>
        {created?.secret && (
          <div className="mt-4 flex items-center gap-2 rounded-lg border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-slate-900 p-3 dark:border-slate-700 dark:bg-slate-800">
            <code className="min-w-0 flex-1 break-all font-mono text-xs text-brand-700 dark:text-brand-300">{created.secret}</code>
            <button type="button" className="btn-secondary px-2 py-1.5 text-xs" onClick={() => { void navigator.clipboard?.writeText(created.secret ?? ''); }}>
              <Copy className="h-3.5 w-3.5" /> Copy
            </button>
          </div>
        )}
        <div className="mt-6 flex justify-end"><button type="button" className="btn-primary" onClick={() => setCreated(null)}>{t('common.close')}</button></div>
      </Modal>

      <Modal open={Boolean(deliveriesFor)} onClose={() => setDeliveriesFor(null)} title="Recent deliveries" size="lg">
        {deliveriesLoading ? (
          <div className="py-8"><LoadingSpinner label={t('common.loading')} /></div>
        ) : !deliveries?.length ? (
          <EmptyState title={t('common.noData')} />
        ) : (
          <ul className="divide-y divide-slate-100 dark:divide-slate-700">
            {deliveries.map((delivery) => (
              <li key={delivery.id} className="py-3">
                <div className="flex flex-wrap items-center gap-2">
                  <p className="text-sm font-medium text-slate-800 dark:text-slate-100">{delivery.eventType}</p>
                  <span className={`rounded-full px-2 py-0.5 text-xs ${delivery.success ? 'bg-emerald-50 dark:bg-emerald-900/20 text-emerald-700 dark:bg-emerald-900/30 dark:text-emerald-300' : 'bg-red-50 dark:bg-red-900/20 text-red-700 dark:bg-red-900/30 dark:text-red-300'}`}>
                    {delivery.statusCode ?? (delivery.success ? 'OK' : 'Failed')}
                  </span>
                  <span className="ml-auto text-xs text-slate-500 dark:text-slate-400">{formatDateTime(delivery.attemptedAt)}</span>
                </div>
                {delivery.payloadJson && <pre className="mt-2 max-h-32 overflow-auto rounded bg-slate-50 dark:bg-slate-900 p-2 text-[11px] dark:bg-slate-800">{delivery.payloadJson}</pre>}
              </li>
            ))}
          </ul>
        )}
      </Modal>
    </div>
  )
}
