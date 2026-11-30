import { useState } from 'react'
import type { FormEvent } from 'react'
import { Pencil, Plus, Trash2 } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { EmptyState } from './EmptyState'
import { ErrorState } from './ErrorState'
import { LoadingSpinner } from './LoadingSpinner'
import { Modal } from './Modal'
import { Pagination } from './Pagination'
import type { NamedEntityRequest } from '../../types'

export interface MasterDataItem {
  id: string
  name: string
  code?: string | null
  address?: string | null
  parentId?: string | null
  contactEmail?: string | null
  phone?: string | null
  isActive?: boolean
}

export type MasterDataKind = 'location' | 'department' | 'vendor'

interface MasterDataPageProps {
  titleKey: string
  subtitleKey: string
  kind: MasterDataKind
  items?: MasterDataItem[]
  parents?: MasterDataItem[]
  isLoading: boolean
  isError: boolean
  onRetry: () => void
  canManage: boolean
  onCreate: (data: NamedEntityRequest) => Promise<unknown>
  onUpdate: (id: string, data: NamedEntityRequest) => Promise<unknown>
  onDelete: (id: string) => Promise<unknown>
  busy?: boolean
}

interface FormState {
  name: string
  code: string
  address: string
  parentId: string
  contactEmail: string
  phone: string
}

const emptyForm: FormState = {
  name: '', code: '', address: '', parentId: '', contactEmail: '', phone: ''
}

function toForm(item?: MasterDataItem): FormState {
  if (!item) return emptyForm
  return {
    name: item.name ?? '',
    code: item.code ?? '',
    address: item.address ?? '',
    parentId: item.parentId ?? '',
    contactEmail: item.contactEmail ?? '',
    phone: item.phone ?? ''
  }
}

function toRequest(form: FormState): NamedEntityRequest {
  return {
    name: form.name.trim(),
    code: form.code.trim() || null,
    address: form.address.trim() || null,
    parentId: form.parentId || null,
    contactEmail: form.contactEmail.trim() || null,
    phone: form.phone.trim() || null
  }
}

export function MasterDataPage({
  titleKey,
  subtitleKey,
  kind,
  items,
  parents,
  isLoading,
  isError,
  onRetry,
  canManage,
  onCreate,
  onUpdate,
  onDelete,
  busy = false
}: MasterDataPageProps) {
  const { t } = useTranslation()
  const [form, setForm] = useState<FormState>(emptyForm)
  const [editing, setEditing] = useState<MasterDataItem | null>(null)
  const [formOpen, setFormOpen] = useState(false)
  const [deleting, setDeleting] = useState<MasterDataItem | null>(null)
  const [page, setPage] = useState(1)

  const pageSize = 10
  const allItems = items ?? []
  const totalPages = Math.max(1, Math.ceil(allItems.length / pageSize))
  const visible = allItems.slice((page - 1) * pageSize, page * pageSize)

  const openCreate = () => {
    setEditing(null)
    setForm(emptyForm)
    setFormOpen(true)
  }

  const openEdit = (item: MasterDataItem) => {
    setEditing(item)
    setForm(toForm(item))
    setFormOpen(true)
  }

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    if (!form.name.trim()) return
    if (editing) await onUpdate(editing.id, toRequest(form))
    else await onCreate(toRequest(form))
    setFormOpen(false)
  }

  const confirmDelete = async () => {
    if (!deleting) return
    await onDelete(deleting.id)
    setDeleting(null)
  }

  const showCode = kind !== 'vendor'
  const showAddress = kind !== 'department'
  const showParent = kind === 'location'
  const showContact = kind === 'vendor'

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t(titleKey)}</h1>
          <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t(subtitleKey)}</p>
        </div>
        {canManage && (
          <button type="button" className="btn-primary self-start" onClick={openCreate}>
            <Plus className="h-4 w-4" /> {t('common.add')}
          </button>
        )}
      </div>

      <div className="card overflow-hidden">
        {isLoading ? (
          <div className="flex min-h-48 items-center justify-center"><LoadingSpinner label={t('common.loading')} /></div>
        ) : isError ? (
          <div className="p-4"><ErrorState onRetry={onRetry} /></div>
        ) : allItems.length === 0 ? (
          <EmptyState title={t('common.noData')} />
        ) : (
          <>
            <ul className="divide-y divide-slate-100 dark:divide-slate-700">
              {visible.map((item) => (
                <li key={item.id} className="flex flex-wrap items-center gap-3 px-5 py-4">
                  <div className="min-w-0 flex-1">
                    <p className="truncate text-sm font-semibold text-slate-800 dark:text-slate-100">{item.name}</p>
                    <p className="mt-0.5 truncate text-xs text-slate-500 dark:text-slate-400">
                      {[item.code, item.address, item.contactEmail, item.phone]
                        .filter(Boolean)
                        .join(' · ') || '—'}
                      {item.isActive === false ? ' · Inactive' : ''}
                    </p>
                  </div>
                  {canManage && (
                    <div className="flex gap-1">
                      <button type="button" className="rounded-lg p-2 text-slate-500 dark:text-slate-400 hover:bg-slate-100 dark:bg-slate-700 hover:text-brand-600 dark:hover:bg-slate-700" onClick={() => openEdit(item)} aria-label={`${t('common.edit')} ${item.name}`}>
                        <Pencil className="h-4 w-4" />
                      </button>
                      <button type="button" className="rounded-lg p-2 text-slate-500 dark:text-slate-400 hover:bg-red-50 dark:bg-red-900/20 hover:text-red-600 dark:hover:bg-red-900/30" onClick={() => setDeleting(item)} aria-label={`${t('common.delete')} ${item.name}`}>
                        <Trash2 className="h-4 w-4" />
                      </button>
                    </div>
                  )}
                </li>
              ))}
            </ul>
            <Pagination pageNumber={page} totalPages={totalPages} onChange={setPage} totalCount={allItems.length} pageSize={pageSize} />
          </>
        )}
      </div>

      <Modal open={formOpen} onClose={() => setFormOpen(false)} title={`${editing ? t('common.edit') : t('common.add')} ${t(titleKey)}`}>
        <form onSubmit={(event) => void submit(event)} className="space-y-4">
          <div>
            <label className="label-field" htmlFor="master-name">{t('common.name')} *</label>
            <input id="master-name" className="input-field" value={form.name} onChange={(event) => setForm({ ...form, name: event.target.value })} required autoFocus />
          </div>
          {showCode && (
            <div>
              <label className="label-field" htmlFor="master-code">Code</label>
              <input id="master-code" className="input-field" value={form.code} onChange={(event) => setForm({ ...form, code: event.target.value })} />
            </div>
          )}
          {showParent && parents && parents.length > 0 && (
            <div>
              <label className="label-field" htmlFor="master-parent">Parent location</label>
              <select id="master-parent" className="input-field" value={form.parentId} onChange={(event) => setForm({ ...form, parentId: event.target.value })}>
                <option value="">—</option>
                {parents.filter((parent) => parent.id !== editing?.id).map((parent) => (
                  <option key={parent.id} value={parent.id}>{parent.name}</option>
                ))}
              </select>
            </div>
          )}
          {showAddress && (
            <div>
              <label className="label-field" htmlFor="master-address">Address</label>
              <input id="master-address" className="input-field" value={form.address} onChange={(event) => setForm({ ...form, address: event.target.value })} />
            </div>
          )}
          {showContact && (
            <div className="grid gap-4 sm:grid-cols-2">
              <div>
                <label className="label-field" htmlFor="master-email">Contact email</label>
                <input id="master-email" type="email" className="input-field" value={form.contactEmail} onChange={(event) => setForm({ ...form, contactEmail: event.target.value })} />
              </div>
              <div>
                <label className="label-field" htmlFor="master-phone">Phone</label>
                <input id="master-phone" className="input-field" value={form.phone} onChange={(event) => setForm({ ...form, phone: event.target.value })} />
              </div>
            </div>
          )}
          <div className="flex flex-col-reverse gap-3 pt-2 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => setFormOpen(false)} disabled={busy}>{t('common.cancel')}</button>
            <button type="submit" className="btn-primary" disabled={busy}>{t('common.save')}</button>
          </div>
        </form>
      </Modal>

      <Modal open={Boolean(deleting)} onClose={() => setDeleting(null)} title={`${t('common.delete')} ${t(titleKey)}`}>
        <p className="text-sm text-slate-600 dark:text-slate-300">“{deleting?.name}” · {t('common.deleteConfirm')}</p>
        <div className="mt-6 flex flex-col-reverse gap-3 sm:flex-row sm:justify-end">
          <button type="button" className="btn-secondary" onClick={() => setDeleting(null)} disabled={busy}>{t('common.cancel')}</button>
          <button type="button" className="btn-danger" onClick={() => void confirmDelete()} disabled={busy}>{t('common.delete')}</button>
        </div>
      </Modal>
    </div>
  )
}
