import { useState } from 'react'
import type { FormEvent } from 'react'
import { Plus, Trash2 } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { EmptyState } from '../components/common/EmptyState'
import { ErrorState } from '../components/common/ErrorState'
import { LoadingSpinner } from '../components/common/LoadingSpinner'
import { Modal } from '../components/common/Modal'
import { Pagination } from '../components/common/Pagination'
import { CUSTOM_FIELD_TYPES } from '../constants'
import { useCreateCustomField, useCustomFields, useDeleteCustomField } from '../hooks/useCustomFields'
import type { CustomFieldType } from '../types'

export function CustomFieldsPage() {
  const { t } = useTranslation()
  const { data, isLoading, isError, refetch } = useCustomFields()
  const create = useCreateCustomField()
  const remove = useDeleteCustomField()
  const [formOpen, setFormOpen] = useState(false)
  const [name, setName] = useState('')
  const [key, setKey] = useState('')
  const [fieldType, setFieldType] = useState<CustomFieldType>('Text')
  const [optionsJson, setOptionsJson] = useState('')
  const [isRequired, setIsRequired] = useState(false)
  const [page, setPage] = useState(1)

  const all = data ?? []
  const totalPages = Math.max(1, Math.ceil(all.length / 10))
  const visible = all.slice((page - 1) * 10, page * 10)

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    await create.mutateAsync({
      name: name.trim(),
      key: key.trim(),
      fieldType,
      optionsJson: optionsJson.trim() || null,
      isRequired
    })
    setFormOpen(false)
    setName(''); setKey(''); setFieldType('Text'); setOptionsJson(''); setIsRequired(false)
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t('pages.customFields.title')}</h1>
          <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('pages.customFields.subtitle')}</p>
        </div>
        <button type="button" className="btn-primary self-start" onClick={() => setFormOpen(true)}>
          <Plus className="h-4 w-4" /> {t('common.add')}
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
              {visible.map((field) => (
                <li key={field.id} className="flex items-center gap-3 px-5 py-4">
                  <div className="min-w-0 flex-1">
                    <p className="text-sm font-semibold text-slate-800 dark:text-slate-100">{field.name}</p>
                    <p className="mt-0.5 font-mono text-xs text-brand-700 dark:text-brand-300">{field.key} · {field.fieldType}{field.isRequired ? ' · required' : ''}</p>
                  </div>
                  <button type="button" className="rounded-lg p-2 text-slate-500 dark:text-slate-400 hover:bg-red-50 dark:bg-red-900/20 hover:text-red-600 dark:hover:bg-red-900/30" onClick={() => void remove.mutateAsync(field.id)} aria-label={`${t('common.delete')} ${field.name}`}>
                    <Trash2 className="h-4 w-4" />
                  </button>
                </li>
              ))}
            </ul>
            <Pagination pageNumber={page} totalPages={totalPages} onChange={setPage} totalCount={all.length} pageSize={10} />
          </>
        )}
      </div>

      <Modal open={formOpen} onClose={() => setFormOpen(false)} title={`${t('common.add')} ${t('pages.customFields.title')}`}>
        <form onSubmit={(event) => void submit(event)} className="space-y-4">
          <div>
            <label className="label-field" htmlFor="cf-name">{t('common.name')} *</label>
            <input id="cf-name" className="input-field" value={name} onChange={(event) => setName(event.target.value)} required autoFocus />
          </div>
          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label className="label-field" htmlFor="cf-key">Key *</label>
              <input id="cf-key" className="input-field font-mono" value={key} onChange={(event) => setKey(event.target.value)} required />
            </div>
            <div>
              <label className="label-field" htmlFor="cf-type">Type</label>
              <select id="cf-type" className="input-field" value={fieldType} onChange={(event) => setFieldType(event.target.value as CustomFieldType)}>
                {CUSTOM_FIELD_TYPES.map((item) => <option key={item} value={item}>{item}</option>)}
              </select>
            </div>
          </div>
          {fieldType === 'Select' && (
            <div>
              <label className="label-field" htmlFor="cf-options">Options (JSON array)</label>
              <input id="cf-options" className="input-field" placeholder='["Red","Blue"]' value={optionsJson} onChange={(event) => setOptionsJson(event.target.value)} />
            </div>
          )}
          <label className="flex items-center gap-2 text-sm text-slate-700 dark:text-slate-200">
            <input type="checkbox" checked={isRequired} onChange={(event) => setIsRequired(event.target.checked)} /> Required
          </label>
          <div className="flex flex-col-reverse gap-3 pt-2 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => setFormOpen(false)} disabled={create.isPending}>{t('common.cancel')}</button>
            <button type="submit" className="btn-primary" disabled={create.isPending}>{t('common.save')}</button>
          </div>
        </form>
      </Modal>
    </div>
  )
}
