import { useState } from 'react'
import type { FormEvent } from 'react'
import { Check, Plus, X } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { EmptyState } from '../components/common/EmptyState'
import { ErrorState } from '../components/common/ErrorState'
import { LoadingSpinner } from '../components/common/LoadingSpinner'
import { Modal } from '../components/common/Modal'
import { Pagination } from '../components/common/Pagination'
import { SignaturePad } from '../components/common/SignaturePad'
import { ASSET_CATEGORIES } from '../constants'
import { useAuth } from '../context/AuthContext'
import {
  useApproveAssetRequest,
  useAssetRequests,
  useCreateAssetRequest,
  useFulfillAssetRequest,
  useRejectAssetRequest
} from '../hooks/useAssetRequests'
import type { AssetCategory, AssetRequest } from '../types'
import { formatDate } from '../utils/format'

type Decision = 'approve' | 'reject' | 'fulfill'

export function AssetRequestsPage() {
  const { t } = useTranslation()
  const { hasRole } = useAuth()
  const canDecide = hasRole('ITManager', 'SuperAdmin')
  const { data, isLoading, isError, refetch } = useAssetRequests()
  const create = useCreateAssetRequest()
  const approve = useApproveAssetRequest()
  const reject = useRejectAssetRequest()
  const fulfill = useFulfillAssetRequest()

  const [formOpen, setFormOpen] = useState(false)
  const [description, setDescription] = useState('')
  const [category, setCategory] = useState<AssetCategory | ''>('')
  const [neededBy, setNeededBy] = useState('')
  const [signature, setSignature] = useState<string | null>(null)
  const [decision, setDecision] = useState<{ request: AssetRequest; action: Decision } | null>(null)
  const [decisionNotes, setDecisionNotes] = useState('')
  const [page, setPage] = useState(1)

  const all = data ?? []
  const totalPages = Math.max(1, Math.ceil(all.length / 10))
  const visible = all.slice((page - 1) * 10, page * 10)

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    await create.mutateAsync({
      description: description.trim(),
      category: category || null,
      neededBy: neededBy || null,
      signatureDataUrl: signature
    })
    setFormOpen(false)
    setDescription(''); setCategory(''); setNeededBy(''); setSignature(null)
  }

  const decide = async () => {
    if (!decision) return
    const payload = { id: decision.request.id, data: { decisionNotes: decisionNotes.trim() || null } }
    const mutation = decision.action === 'approve' ? approve : decision.action === 'reject' ? reject : fulfill
    await mutation.mutateAsync(payload)
    setDecision(null); setDecisionNotes('')
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t('pages.requests.title')}</h1>
          <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('pages.requests.subtitle')}</p>
        </div>
        <button type="button" className="btn-primary self-start" onClick={() => setFormOpen(true)}>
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
              {visible.map((request) => (
                <li key={request.id} className="px-5 py-4">
                  <div className="flex flex-wrap items-start gap-3">
                    <div className="min-w-0 flex-1">
                      <p className="text-sm font-semibold text-slate-800 dark:text-slate-100">{request.description}</p>
                      <p className="mt-0.5 text-xs text-slate-500 dark:text-slate-400">
                        {request.requestedByName ?? 'You'} · {request.category ?? '—'} · Needed by {formatDate(request.neededBy)}
                      </p>
                      {request.decisionNotes && <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">“{request.decisionNotes}”</p>}
                    </div>
                    <span className="rounded-full bg-slate-100 dark:bg-slate-700 px-2.5 py-0.5 text-xs font-medium text-slate-600 dark:bg-slate-700 dark:text-slate-200">{request.status}</span>
                  </div>
                  {canDecide && request.status === 'Pending' && (
                    <div className="mt-3 flex flex-wrap gap-2">
                      <button type="button" className="btn-secondary px-3 py-1.5 text-xs" onClick={() => setDecision({ request, action: 'approve' })}><Check className="h-3.5 w-3.5" /> Approve</button>
                      <button type="button" className="btn-secondary px-3 py-1.5 text-xs" onClick={() => setDecision({ request, action: 'reject' })}><X className="h-3.5 w-3.5" /> Reject</button>
                    </div>
                  )}
                  {canDecide && request.status === 'Approved' && (
                    <button type="button" className="mt-3 text-xs font-semibold text-brand-600 dark:text-brand-300 hover:underline" onClick={() => setDecision({ request, action: 'fulfill' })}>Mark fulfilled</button>
                  )}
                </li>
              ))}
            </ul>
            <Pagination pageNumber={page} totalPages={totalPages} onChange={setPage} totalCount={all.length} pageSize={10} />
          </>
        )}
      </div>

      <Modal open={formOpen} onClose={() => setFormOpen(false)} title={`${t('common.create')} ${t('pages.requests.title')}`} size="lg">
        <form onSubmit={(event) => void submit(event)} className="space-y-4">
          <div>
            <label className="label-field" htmlFor="request-description">Description *</label>
            <textarea id="request-description" className="input-field min-h-24 resize-y" value={description} onChange={(event) => setDescription(event.target.value)} placeholder="What do you need and why?" required autoFocus />
          </div>
          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label className="label-field" htmlFor="request-category">Category</label>
              <select id="request-category" className="input-field" value={category} onChange={(event) => setCategory(event.target.value as AssetCategory | '')}>
                <option value="">—</option>
                {ASSET_CATEGORIES.map((item) => <option key={item} value={item}>{t(`category.${item}`)}</option>)}
              </select>
            </div>
            <div>
              <label className="label-field" htmlFor="request-needed">Needed by</label>
              <input id="request-needed" type="date" className="input-field" value={neededBy} onChange={(event) => setNeededBy(event.target.value)} />
            </div>
          </div>
          <SignaturePad value={signature} onChange={setSignature} label="Your signature (optional)" />
          <div className="flex flex-col-reverse gap-3 pt-2 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => setFormOpen(false)} disabled={create.isPending}>{t('common.cancel')}</button>
            <button type="submit" className="btn-primary" disabled={create.isPending}>Submit request</button>
          </div>
        </form>
      </Modal>

      <Modal open={Boolean(decision)} onClose={() => setDecision(null)} title={`${decision?.action ?? ''} request`}>
        <div className="space-y-4">
          <p className="text-sm text-slate-600 dark:text-slate-300">{decision?.request.description}</p>
          <div>
            <label className="label-field" htmlFor="decision-notes">{t('common.notes')}</label>
            <textarea id="decision-notes" className="input-field min-h-24 resize-y" value={decisionNotes} onChange={(event) => setDecisionNotes(event.target.value)} />
          </div>
          <div className="flex flex-col-reverse gap-3 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => setDecision(null)}>{t('common.cancel')}</button>
            <button type="button" className="btn-primary" onClick={() => void decide()} disabled={approve.isPending || reject.isPending || fulfill.isPending}>Confirm</button>
          </div>
        </div>
      </Modal>
    </div>
  )
}
