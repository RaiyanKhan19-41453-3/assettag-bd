import { useState } from 'react'
import type { FormEvent } from 'react'
import { Pencil, Plus, Trash2, Wrench } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { ConfirmDialog } from '../common/ConfirmDialog'
import { EmptyState } from '../common/EmptyState'
import { ErrorState } from '../common/ErrorState'
import { LoadingSpinner } from '../common/LoadingSpinner'
import { Modal } from '../common/Modal'
import { toDateInputValue } from '../../constants'
import {
  useCreateRepair,
  useDeleteRepair,
  useRepairs,
  useUpdateRepair
} from '../../hooks/useRepairs'
import type { RepairRecord, RepairStatus, Vendor } from '../../types'
import { formatDate, formatMoney } from '../../utils/format'

interface RepairRecordsSectionProps {
  assetId: string
  vendors?: Vendor[] | null
  canManage: boolean
}

interface FormState {
  description: string
  sentDate: string
  returnedDate: string
  vendorId: string
  status: RepairStatus
  cost: string
}

const STATUSES: RepairStatus[] = ['InRepair', 'Returned', 'Unrepairable']

const statusStyles: Record<RepairStatus, string> = {
  InRepair: 'bg-amber-50 text-amber-700 dark:bg-amber-900/30 dark:text-amber-300',
  Returned: 'bg-emerald-50 text-emerald-700 dark:bg-emerald-900/30 dark:text-emerald-300',
  Unrepairable: 'bg-red-50 text-red-700 dark:bg-red-900/30 dark:text-red-300'
}

function today(): string {
  return new Date().toISOString().slice(0, 10)
}

function emptyForm(): FormState {
  return {
    description: '',
    sentDate: today(),
    returnedDate: '',
    vendorId: '',
    status: 'InRepair',
    cost: ''
  }
}

function formFromRepair(repair: RepairRecord): FormState {
  return {
    description: repair.description,
    sentDate: toDateInputValue(repair.sentDate) || repair.sentDate,
    returnedDate: toDateInputValue(repair.returnedDate),
    vendorId: repair.vendorId ?? '',
    status: STATUSES.includes(repair.status as RepairStatus) ? repair.status as RepairStatus : 'InRepair',
    cost: repair.cost != null ? String(repair.cost) : ''
  }
}

export function RepairRecordsSection({ assetId, vendors, canManage }: RepairRecordsSectionProps) {
  const { t } = useTranslation()
  const { data: repairs, isLoading, isError, refetch } = useRepairs(assetId)
  const create = useCreateRepair()
  const update = useUpdateRepair()
  const remove = useDeleteRepair()

  const [open, setOpen] = useState(false)
  const [editing, setEditing] = useState<RepairRecord | null>(null)
  const [form, setForm] = useState<FormState>(emptyForm)
  const [deleteId, setDeleteId] = useState<string | null>(null)

  const busy = create.isPending || update.isPending
  const vendorName = (id?: string | null) => vendors?.find((item) => item.id === id)?.name

  const openForm = (repair?: RepairRecord) => {
    setEditing(repair ?? null)
    setForm(repair ? formFromRepair(repair) : emptyForm())
    setOpen(true)
  }

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    const data = {
      description: form.description.trim(),
      sentDate: form.sentDate,
      returnedDate: form.returnedDate || null,
      vendorId: form.vendorId || null,
      status: form.status,
      cost: form.cost.trim() ? Number(form.cost) : null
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
          <Wrench className="h-4 w-4 text-slate-400" />
          <h2 className="text-base font-bold text-slate-900 dark:text-slate-100">{t('asset.repairRecords')}</h2>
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
      ) : !repairs?.length ? (
        <EmptyState title={t('asset.noRepairs')} />
      ) : (
        <ul className="divide-y divide-slate-100 dark:divide-slate-700">
          {repairs.map((repair) => (
            <li key={repair.id} className="px-5 py-4">
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div className="min-w-0 flex-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <p className="text-sm font-semibold text-slate-800 dark:text-slate-100">{repair.description}</p>
                    <span className={`rounded-full px-2.5 py-0.5 text-xs font-medium ${statusStyles[repair.status as RepairStatus] ?? statusStyles.InRepair}`}>
                      {t(`repairStatus.${repair.status}`, { defaultValue: repair.status })}
                    </span>
                  </div>
                  <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">
                    {t('asset.sentDate')}: {formatDate(repair.sentDate)} · {t('asset.returnedDate')}: {formatDate(repair.returnedDate)} · {t('asset.cost')}: {formatMoney(repair.cost)}
                  </p>
                  {repair.vendorId && (
                    <p className="mt-0.5 text-xs text-slate-500 dark:text-slate-400">
                      {t('asset.vendor')}: {vendorName(repair.vendorId) ?? repair.vendorId.slice(0, 8)}
                    </p>
                  )}
                </div>
                {canManage && (
                  <div className="flex items-center gap-1">
                    <button
                      type="button"
                      className="rounded-lg p-2 text-slate-500 hover:bg-slate-100 hover:text-brand-600 dark:text-slate-400 dark:hover:bg-slate-700 dark:hover:text-brand-300"
                      aria-label={`${t('common.edit')} ${repair.description}`}
                      onClick={() => openForm(repair)}
                    >
                      <Pencil className="h-4 w-4" />
                    </button>
                    <button
                      type="button"
                      className="rounded-lg p-2 text-slate-500 hover:bg-red-50 hover:text-red-600 dark:text-slate-400 dark:hover:bg-red-900/20 dark:hover:text-red-300"
                      aria-label={`${t('common.delete')} ${repair.description}`}
                      onClick={() => setDeleteId(repair.id)}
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
        title={editing ? t('asset.editRepair') : t('asset.newRepair')}
        size="lg"
      >
        <form onSubmit={(event) => void submit(event)} className="space-y-4">
          <div>
            <label className="label-field" htmlFor="repair-description">{t('asset.description')} *</label>
            <textarea
              id="repair-description"
              className="input-field min-h-24 resize-y"
              value={form.description}
              onChange={(event) => setForm({ ...form, description: event.target.value })}
              required
              autoFocus
            />
          </div>
          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label className="label-field" htmlFor="repair-sent">{t('asset.sentDate')} *</label>
              <input
                id="repair-sent"
                type="date"
                className="input-field"
                value={form.sentDate}
                onChange={(event) => setForm({ ...form, sentDate: event.target.value })}
                required
              />
            </div>
            <div>
              <label className="label-field" htmlFor="repair-returned">{t('asset.returnedDate')}</label>
              <input
                id="repair-returned"
                type="date"
                className="input-field"
                value={form.returnedDate}
                onChange={(event) => setForm({ ...form, returnedDate: event.target.value })}
              />
            </div>
          </div>
          <div className="grid gap-4 sm:grid-cols-3">
            <div>
              <label className="label-field" htmlFor="repair-vendor">{t('asset.vendor')}</label>
              <select
                id="repair-vendor"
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
              <label className="label-field" htmlFor="repair-status">{t('common.status')}</label>
              <select
                id="repair-status"
                className="input-field"
                value={form.status}
                onChange={(event) => setForm({ ...form, status: event.target.value as RepairStatus })}
              >
                {STATUSES.map((status) => (
                  <option key={status} value={status}>{t(`repairStatus.${status}`)}</option>
                ))}
              </select>
            </div>
            <div>
              <label className="label-field" htmlFor="repair-cost">{t('asset.cost')}</label>
              <input
                id="repair-cost"
                type="number"
                min={0}
                step="0.01"
                className="input-field"
                value={form.cost}
                onChange={(event) => setForm({ ...form, cost: event.target.value })}
              />
            </div>
          </div>
          <div className="flex flex-col-reverse gap-3 pt-2 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => setOpen(false)} disabled={busy}>
              {t('common.cancel')}
            </button>
            <button type="submit" className="btn-primary" disabled={busy || !form.description.trim() || !form.sentDate}>
              {busy ? t('common.loading') : editing ? t('common.save') : t('common.add')}
            </button>
          </div>
        </form>
      </Modal>

      <ConfirmDialog
        open={deleteId !== null}
        title={t('asset.deleteRepair')}
        message={t('common.deleteConfirm')}
        confirmLabel={t('common.delete')}
        loading={remove.isPending}
        onConfirm={() => void handleDelete()}
        onClose={() => setDeleteId(null)}
      />
    </section>
  )
}
