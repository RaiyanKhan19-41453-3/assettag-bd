import { useState } from 'react'
import type { FormEvent } from 'react'
import { Pencil, Plus, ShieldCheck, Trash2 } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { ConfirmDialog } from '../common/ConfirmDialog'
import { EmptyState } from '../common/EmptyState'
import { ErrorState } from '../common/ErrorState'
import { LoadingSpinner } from '../common/LoadingSpinner'
import { Modal } from '../common/Modal'
import { toDateInputValue } from '../../constants'
import {
  useCreateWarrantyClaim,
  useDeleteWarrantyClaim,
  useUpdateWarrantyClaim,
  useWarrantyClaims
} from '../../hooks/useWarrantyClaims'
import type { Vendor, WarrantyClaim, WarrantyClaimStatus } from '../../types'
import { formatDate, formatMoney } from '../../utils/format'

interface WarrantyClaimsSectionProps {
  assetId: string
  vendors?: Vendor[] | null
  canManage: boolean
}

interface FormState {
  claimNumber: string
  claimDate: string
  vendorId: string
  status: WarrantyClaimStatus
  claimAmount: string
  description: string
  resolution: string
  resolvedAt: string
}

const STATUSES: WarrantyClaimStatus[] = ['Open', 'Approved', 'Rejected', 'Resolved']

const statusStyles: Record<WarrantyClaimStatus, string> = {
  Open: 'bg-amber-50 text-amber-700 dark:bg-amber-900/30 dark:text-amber-300',
  Approved: 'bg-blue-50 text-blue-700 dark:bg-blue-900/30 dark:text-blue-300',
  Rejected: 'bg-red-50 text-red-700 dark:bg-red-900/30 dark:text-red-300',
  Resolved: 'bg-emerald-50 text-emerald-700 dark:bg-emerald-900/30 dark:text-emerald-300'
}

function today(): string {
  return new Date().toISOString().slice(0, 10)
}

function emptyForm(): FormState {
  return {
    claimNumber: '',
    claimDate: today(),
    vendorId: '',
    status: 'Open',
    claimAmount: '',
    description: '',
    resolution: '',
    resolvedAt: ''
  }
}

function formFromClaim(claim: WarrantyClaim): FormState {
  return {
    claimNumber: claim.claimNumber,
    claimDate: toDateInputValue(claim.claimDate) || claim.claimDate,
    vendorId: claim.vendorId ?? '',
    status: STATUSES.includes(claim.status as WarrantyClaimStatus)
      ? claim.status as WarrantyClaimStatus
      : 'Open',
    claimAmount: claim.claimAmount != null ? String(claim.claimAmount) : '',
    description: claim.description,
    resolution: claim.resolution ?? '',
    resolvedAt: toDateInputValue(claim.resolvedAt)
  }
}

export function WarrantyClaimsSection({ assetId, vendors, canManage }: WarrantyClaimsSectionProps) {
  const { t } = useTranslation()
  const { data: claims, isLoading, isError, refetch } = useWarrantyClaims(assetId)
  const create = useCreateWarrantyClaim()
  const update = useUpdateWarrantyClaim()
  const remove = useDeleteWarrantyClaim()

  const [open, setOpen] = useState(false)
  const [editing, setEditing] = useState<WarrantyClaim | null>(null)
  const [form, setForm] = useState<FormState>(emptyForm)
  const [deleteId, setDeleteId] = useState<string | null>(null)

  const busy = create.isPending || update.isPending
  const vendorName = (id?: string | null) => vendors?.find((item) => item.id === id)?.name

  const openForm = (claim?: WarrantyClaim) => {
    setEditing(claim ?? null)
    setForm(claim ? formFromClaim(claim) : emptyForm())
    setOpen(true)
  }

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    const data = {
      claimNumber: form.claimNumber.trim(),
      claimDate: form.claimDate,
      vendorId: form.vendorId || null,
      status: form.status,
      claimAmount: form.claimAmount.trim() ? Number(form.claimAmount) : null,
      description: form.description.trim(),
      resolution: form.resolution.trim() || null,
      resolvedAt: form.resolvedAt || null
    }
    try {
      if (editing) {
        await update.mutateAsync({ assetId, id: editing.id, data })
      } else {
        await create.mutateAsync({ assetId, data })
      }
      setOpen(false)
      setEditing(null)
    } catch {
      // Errors are surfaced by the mutation hooks as toasts.
    }
  }

  const handleDelete = async () => {
    if (!deleteId) return
    try {
      await remove.mutateAsync({ assetId, id: deleteId })
      setDeleteId(null)
    } catch {
      // Errors are surfaced by the mutation hooks as toasts.
    }
  }

  return (
    <section className="card overflow-hidden">
      <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-200 px-5 py-4 dark:border-slate-700">
        <div className="flex items-center gap-2">
          <ShieldCheck className="h-4 w-4 text-slate-400" />
          <h2 className="text-base font-bold text-slate-900 dark:text-slate-100">{t('asset.warrantyClaims')}</h2>
        </div>
        {canManage && (
          <button type="button" className="btn-secondary" onClick={() => openForm()}>
            <Plus className="h-4 w-4" /> {t('common.add')}
          </button>
        )}
      </div>
      {isLoading ? (
        <div className="flex min-h-32 items-center justify-center"><LoadingSpinner label={t('common.loading')} /></div>
      ) : isError ? (
        <div className="p-4"><ErrorState onRetry={() => void refetch()} /></div>
      ) : !claims?.length ? (
        <EmptyState title={t('asset.noClaims')} />
      ) : (
        <ul className="divide-y divide-slate-100 dark:divide-slate-700">
          {claims.map((claim) => (
            <li key={claim.id} className="px-5 py-4">
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div className="min-w-0 flex-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <p className="text-sm font-semibold text-slate-800 dark:text-slate-100">#{claim.claimNumber}</p>
                    <span className={`rounded-full px-2.5 py-0.5 text-xs font-medium ${statusStyles[claim.status as WarrantyClaimStatus] ?? statusStyles.Open}`}>
                      {t(`warrantyStatus.${claim.status}`, { defaultValue: claim.status })}
                    </span>
                  </div>
                  <p className="mt-1 text-sm text-slate-700 dark:text-slate-200">{claim.description}</p>
                  <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">
                    {t('asset.claimDate')}: {formatDate(claim.claimDate)} · {t('asset.claimAmount')}: {formatMoney(claim.claimAmount)}
                    {claim.vendorId && ` · ${t('asset.vendor')}: ${vendorName(claim.vendorId) ?? claim.vendorId.slice(0, 8)}`}
                  </p>
                  {claim.resolution && (
                    <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">
                      {t('asset.resolution')}: {claim.resolution}
                      {claim.resolvedAt && ` · ${t('asset.resolvedAt')}: ${formatDate(claim.resolvedAt)}`}
                    </p>
                  )}
                </div>
                {canManage && (
                  <div className="flex items-center gap-1">
                    <button
                      type="button"
                      className="rounded-lg p-2 text-slate-500 hover:bg-slate-100 hover:text-brand-600 dark:text-slate-400 dark:hover:bg-slate-700 dark:hover:text-brand-300"
                      aria-label={`${t('common.edit')} ${claim.claimNumber}`}
                      onClick={() => openForm(claim)}
                    >
                      <Pencil className="h-4 w-4" />
                    </button>
                    <button
                      type="button"
                      className="rounded-lg p-2 text-slate-500 hover:bg-red-50 hover:text-red-600 dark:text-slate-400 dark:hover:bg-red-900/20 dark:hover:text-red-300"
                      aria-label={`${t('common.delete')} ${claim.claimNumber}`}
                      onClick={() => setDeleteId(claim.id)}
                    >
                      <Trash2 className="h-4 w-4" />
                    </button>
                  </div>
                )}
              </div>
            </li>
          ))}
        </ul>
      )}

      <Modal
        open={open}
        onClose={() => setOpen(false)}
        title={editing ? t('asset.editClaim') : t('asset.newClaim')}
        size="lg"
      >
        <form onSubmit={(event) => void submit(event)} className="space-y-4">
          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label className="label-field" htmlFor="claim-number">{t('asset.claimNumber')} *</label>
              <input
                id="claim-number"
                className="input-field"
                value={form.claimNumber}
                onChange={(event) => setForm({ ...form, claimNumber: event.target.value })}
                required
                autoFocus
              />
            </div>
            <div>
              <label className="label-field" htmlFor="claim-date">{t('asset.claimDate')} *</label>
              <input
                id="claim-date"
                type="date"
                className="input-field"
                value={form.claimDate}
                onChange={(event) => setForm({ ...form, claimDate: event.target.value })}
                required
              />
            </div>
          </div>
          <div className="grid gap-4 sm:grid-cols-3">
            <div>
              <label className="label-field" htmlFor="claim-vendor">{t('asset.vendor')}</label>
              <select
                id="claim-vendor"
                className="input-field"
                value={form.vendorId}
                onChange={(event) => setForm({ ...form, vendorId: event.target.value })}
              >
                <option value="">—</option>
                {(vendors ?? []).map((vendor) => (
                  <option key={vendor.id} value={vendor.id}>{vendor.name}</option>
                ))}
              </select>
            </div>
            <div>
              <label className="label-field" htmlFor="claim-status">{t('common.status')}</label>
              <select
                id="claim-status"
                className="input-field"
                value={form.status}
                onChange={(event) => setForm({ ...form, status: event.target.value as WarrantyClaimStatus })}
              >
                {STATUSES.map((status) => (
                  <option key={status} value={status}>{t(`warrantyStatus.${status}`)}</option>
                ))}
              </select>
            </div>
            <div>
              <label className="label-field" htmlFor="claim-amount">{t('asset.claimAmount')}</label>
              <input
                id="claim-amount"
                type="number"
                min={0}
                step="0.01"
                className="input-field"
                value={form.claimAmount}
                onChange={(event) => setForm({ ...form, claimAmount: event.target.value })}
              />
            </div>
          </div>
          <div>
            <label className="label-field" htmlFor="claim-description">{t('asset.description')} *</label>
            <textarea
              id="claim-description"
              className="input-field min-h-24 resize-y"
              value={form.description}
              onChange={(event) => setForm({ ...form, description: event.target.value })}
              required
            />
          </div>
          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label className="label-field" htmlFor="claim-resolution">{t('asset.resolution')}</label>
              <textarea
                id="claim-resolution"
                className="input-field min-h-20 resize-y"
                value={form.resolution}
                onChange={(event) => setForm({ ...form, resolution: event.target.value })}
              />
            </div>
            <div>
              <label className="label-field" htmlFor="claim-resolved-at">{t('asset.resolvedAt')}</label>
              <input
                id="claim-resolved-at"
                type="date"
                className="input-field"
                value={form.resolvedAt}
                onChange={(event) => setForm({ ...form, resolvedAt: event.target.value })}
              />
            </div>
          </div>
          <div className="flex flex-col-reverse gap-3 pt-2 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => setOpen(false)} disabled={busy}>
              {t('common.cancel')}
            </button>
            <button type="submit" className="btn-primary" disabled={busy || !form.claimNumber.trim() || !form.description.trim()}>
              {busy ? t('common.loading') : editing ? t('common.save') : t('common.add')}
            </button>
          </div>
        </form>
      </Modal>

      <ConfirmDialog
        open={deleteId !== null}
        title={t('asset.deleteClaim')}
        message={t('common.deleteConfirm')}
        confirmLabel={t('common.delete')}
        loading={remove.isPending}
        onConfirm={() => void handleDelete()}
        onClose={() => setDeleteId(null)}
      />
    </section>
  )
}
