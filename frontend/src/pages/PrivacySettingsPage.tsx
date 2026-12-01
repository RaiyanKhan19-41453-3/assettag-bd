import { useState } from 'react'
import type { FormEvent } from 'react'
import { Database, Download, Plus, ShieldOff, Trash2, UserRoundX } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { ConfirmDialog } from '../components/common/ConfirmDialog'
import { EmptyState } from '../components/common/EmptyState'
import { ErrorState } from '../components/common/ErrorState'
import { LoadingSpinner } from '../components/common/LoadingSpinner'
import { Modal } from '../components/common/Modal'
import {
  useAnonymizeUser,
  useCreateRetentionPolicy,
  useDeleteRetentionPolicy,
  usePrivacyExport,
  useRetentionPolicies,
  useUpdateRetentionPolicy
} from '../hooks/usePrivacy'
import { USER_SEARCH_MAX_USERS, useUserSearch } from '../hooks/useUsers'
import type { RetentionPolicy } from '../types'

const ENTITY_TYPES = ['Notification', 'Outbox', 'WebhookDelivery', 'Audit']

const thClass = 'px-5 py-3 text-left text-xs font-semibold uppercase tracking-wide text-slate-500 dark:text-slate-400'
const tdClass = 'px-5 py-3 text-sm text-slate-700 dark:text-slate-200'

interface PolicyForm {
  entityType: string
  retentionDays: number
  isActive: boolean
}

const emptyForm: PolicyForm = { entityType: 'Notification', retentionDays: 365, isActive: true }

export function PrivacySettingsPage() {
  const { t } = useTranslation()
  const {
    users: pickerUsers,
    allUsers,
    searchTerm: userSearch,
    setSearchTerm: setUserSearch,
    truncated: usersTruncated
  } = useUserSearch(undefined, true)
  const { data: policies, isLoading, isError, refetch } = useRetentionPolicies()
  const exportData = usePrivacyExport()
  const anonymize = useAnonymizeUser()
  const createPolicy = useCreateRetentionPolicy()
  const updatePolicy = useUpdateRetentionPolicy()
  const deletePolicy = useDeleteRetentionPolicy()

  const [email, setEmail] = useState('')
  const [userId, setUserId] = useState('')
  const [anonymizeTarget, setAnonymizeTarget] = useState<string | null>(null)
  const [policyOpen, setPolicyOpen] = useState(false)
  const [editingPolicy, setEditingPolicy] = useState<RetentionPolicy | null>(null)
  const [policyForm, setPolicyForm] = useState<PolicyForm>(emptyForm)
  const [deleteTarget, setDeleteTarget] = useState<RetentionPolicy | null>(null)

  const openPolicyForm = (policy?: RetentionPolicy) => {
    setEditingPolicy(policy ?? null)
    setPolicyForm(policy
      ? { entityType: policy.entityType, retentionDays: policy.retentionDays, isActive: policy.isActive }
      : emptyForm)
    setPolicyOpen(true)
  }

  const submitPolicy = async (event: FormEvent) => {
    event.preventDefault()
    if (!policyForm.entityType.trim() || policyForm.retentionDays < 1) return
    try {
      if (editingPolicy) {
        await updatePolicy.mutateAsync({ id: editingPolicy.id, data: policyForm })
      } else {
        await createPolicy.mutateAsync(policyForm)
      }
      setPolicyOpen(false)
      setEditingPolicy(null)
    } catch {
      // The mutation hook surfaces API errors as a toast.
    }
  }

  const confirmAnonymize = async () => {
    if (!anonymizeTarget) return
    try {
      await anonymize.mutateAsync(anonymizeTarget)
      setAnonymizeTarget(null)
      setUserId('')
    } catch {
      // The mutation hook surfaces API errors as a toast.
    }
  }

  const confirmDelete = async () => {
    if (!deleteTarget) return
    try {
      await deletePolicy.mutateAsync(deleteTarget.id)
      setDeleteTarget(null)
    } catch {
      // The mutation hook surfaces API errors as a toast.
    }
  }

  const activeUsers = pickerUsers.filter((user) => user.isActive !== false)
  const userPool = activeUsers.length > 0 ? activeUsers : pickerUsers
  // Look up the confirmation label in the full set: the search may hide a
  // user that was selected before the filter changed.
  const targetUser = allUsers.find((user) => user.id === userId)

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t('pages.privacySettings.title')}</h1>
        <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('pages.privacySettings.subtitle')}</p>
      </div>

      <div className="grid gap-6 lg:grid-cols-2">
        <section className="card p-5 sm:p-6">
          <div className="flex items-center gap-2">
            <Download className="h-5 w-5 text-brand-600 dark:text-brand-300" />
            <h2 className="text-lg font-bold text-slate-900 dark:text-slate-100">{t('privacy.exportTitle')}</h2>
          </div>
          <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('privacy.exportDescription')}</p>
          <form
            className="mt-4 space-y-4"
            onSubmit={(event) => {
              event.preventDefault()
              if (email.trim()) void exportData.mutateAsync(email.trim()).catch(() => undefined)
            }}
          >
            <div>
              <label className="label-field" htmlFor="privacy-email">{t('privacy.emailLabel')}</label>
              <input
                id="privacy-email"
                type="email"
                className="input-field"
                placeholder={t('privacy.emailPlaceholder')}
                value={email}
                onChange={(event) => setEmail(event.target.value)}
                required
              />
            </div>
            <button type="submit" className="btn-primary" disabled={exportData.isPending || !email.trim()}>
              <Download className="h-4 w-4" /> {exportData.isPending ? t('privacy.downloading') : t('privacy.download')}
            </button>
          </form>
        </section>

        <section className="card p-5 sm:p-6">
          <div className="flex items-center gap-2">
            <UserRoundX className="h-5 w-5 text-red-500" />
            <h2 className="text-lg font-bold text-slate-900 dark:text-slate-100">{t('privacy.anonymizeTitle')}</h2>
          </div>
          <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('privacy.anonymizeDescription')}</p>
          <div className="mt-4 space-y-4">
            <div>
              <label className="label-field" htmlFor="privacy-user-search">{t('common.search')}</label>
              <input
                id="privacy-user-search"
                className="input-field"
                placeholder={t('userPicker.search')}
                value={userSearch}
                onChange={(event) => { setUserSearch(event.target.value); setUserId('') }}
              />
              <label className="label-field mt-2" htmlFor="privacy-user">{t('privacy.userLabel')}</label>
              <select
                id="privacy-user"
                className="input-field"
                value={userId}
                onChange={(event) => setUserId(event.target.value)}
              >
                <option value="">{t('privacy.selectUser')}</option>
                {userPool.map((user) => (
                  <option key={user.id} value={user.id}>{user.fullName} · {user.email}</option>
                ))}
              </select>
              {usersTruncated && (
                <p className="mt-1 text-xs text-amber-600 dark:text-amber-400">
                  {t('userPicker.capHint', { count: USER_SEARCH_MAX_USERS })}
                </p>
              )}
            </div>
            <button
              type="button"
              className="btn-danger"
              disabled={!userId || anonymize.isPending}
              onClick={() => setAnonymizeTarget(userId)}
            >
              <ShieldOff className="h-4 w-4" /> {t('privacy.anonymize')}
            </button>
          </div>
        </section>
      </div>

      <section className="card overflow-hidden">
        <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-200 px-5 py-4 dark:border-slate-700">
          <div className="flex items-center gap-2">
            <Database className="h-4 w-4 text-slate-400" />
            <h2 className="text-base font-bold text-slate-900 dark:text-slate-100">{t('privacy.policies')}</h2>
          </div>
          <button type="button" className="btn-primary" onClick={() => openPolicyForm()}>
            <Plus className="h-4 w-4" /> {t('privacy.newPolicy')}
          </button>
        </div>
        {isLoading ? (
          <div className="flex min-h-40 items-center justify-center"><LoadingSpinner label={t('common.loading')} /></div>
        ) : isError ? (
          <div className="p-4"><ErrorState onRetry={() => void refetch()} /></div>
        ) : !policies?.length ? (
          <EmptyState title={t('privacy.noPolicies')} />
        ) : (
          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-100 dark:divide-slate-700">
              <thead className="bg-slate-50 dark:bg-slate-800/60">
                <tr>
                  <th className={thClass}>{t('privacy.entityType')}</th>
                  <th className={thClass}>{t('privacy.retentionDays')}</th>
                  <th className={thClass}>{t('common.status')}</th>
                  <th className={thClass}>{t('common.actions')}</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100 dark:divide-slate-700">
                {policies.map((policy) => (
                  <tr key={policy.id}>
                    <td className={`${tdClass} font-medium`}>{policy.entityType}</td>
                    <td className={tdClass}>{policy.retentionDays}</td>
                    <td className={tdClass}>
                      <span className={`rounded-full px-2.5 py-0.5 text-xs font-medium ${
                        policy.isActive
                          ? 'bg-emerald-50 text-emerald-700 dark:bg-emerald-900/30 dark:text-emerald-300'
                          : 'bg-slate-100 text-slate-600 dark:bg-slate-700 dark:text-slate-300'
                      }`}>
                        {policy.isActive ? t('privacy.active') : t('privacy.paused')}
                      </span>
                    </td>
                    <td className={tdClass}>
                      <div className="flex gap-1">
                        <button
                          type="button"
                          className="rounded-lg px-2.5 py-1.5 text-xs font-semibold text-brand-600 hover:bg-brand-50 dark:text-brand-300 dark:hover:bg-slate-800"
                          onClick={() => openPolicyForm(policy)}
                        >
                          {t('common.edit')}
                        </button>
                        <button
                          type="button"
                          className="rounded-lg p-2 text-slate-500 hover:bg-red-50 hover:text-red-600 dark:text-slate-400 dark:hover:bg-red-900/20 dark:hover:text-red-300"
                          aria-label={`${t('common.delete')} ${policy.entityType}`}
                          onClick={() => setDeleteTarget(policy)}
                        >
                          <Trash2 className="h-4 w-4" />
                        </button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      <Modal
        open={policyOpen}
        onClose={() => { setPolicyOpen(false); setEditingPolicy(null) }}
        title={editingPolicy ? t('privacy.editPolicy') : t('privacy.newPolicy')}
      >
        <form onSubmit={(event) => void submitPolicy(event)} className="space-y-4">
          <div>
            <label className="label-field" htmlFor="policy-entity-type">{t('privacy.entityType')}</label>
            <select
              id="policy-entity-type"
              className="input-field"
              value={policyForm.entityType}
              onChange={(event) => setPolicyForm({ ...policyForm, entityType: event.target.value })}
              required
            >
              {ENTITY_TYPES.map((item) => <option key={item} value={item}>{item}</option>)}
              {!ENTITY_TYPES.includes(policyForm.entityType) && <option value={policyForm.entityType}>{policyForm.entityType}</option>}
            </select>
          </div>
          <div>
            <label className="label-field" htmlFor="policy-days">{t('privacy.retentionDays')}</label>
            <input
              id="policy-days"
              type="number"
              min={1}
              className="input-field"
              value={policyForm.retentionDays}
              onChange={(event) => setPolicyForm({ ...policyForm, retentionDays: Number(event.target.value) })}
              required
            />
          </div>
          <label className="flex items-center gap-2 text-sm text-slate-700 dark:text-slate-200">
            <input
              type="checkbox"
              className="h-4 w-4 rounded border-slate-300 text-brand-600 focus:ring-brand-500"
              checked={policyForm.isActive}
              onChange={(event) => setPolicyForm({ ...policyForm, isActive: event.target.checked })}
            />
            {t('privacy.active')}
          </label>
          <div className="flex flex-col-reverse gap-3 pt-2 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => { setPolicyOpen(false); setEditingPolicy(null) }} disabled={createPolicy.isPending || updatePolicy.isPending}>
              {t('common.cancel')}
            </button>
            <button type="submit" className="btn-primary" disabled={createPolicy.isPending || updatePolicy.isPending}>
              {createPolicy.isPending || updatePolicy.isPending ? t('privacy.saving') : t('common.save')}
            </button>
          </div>
        </form>
      </Modal>

      <ConfirmDialog
        open={Boolean(anonymizeTarget)}
        title={t('privacy.anonymizeConfirmTitle')}
        message={`${targetUser?.fullName ?? ''} · ${t('privacy.anonymizeConfirm')}`}
        confirmLabel={t('privacy.anonymize')}
        loading={anonymize.isPending}
        onConfirm={() => void confirmAnonymize()}
        onClose={() => setAnonymizeTarget(null)}
      />

      <ConfirmDialog
        open={Boolean(deleteTarget)}
        title={t('privacy.deletePolicy')}
        message={`${deleteTarget?.entityType ?? ''} · ${t('common.deleteConfirm')}`}
        confirmLabel={t('common.delete')}
        loading={deletePolicy.isPending}
        onConfirm={() => void confirmDelete()}
        onClose={() => setDeleteTarget(null)}
      />
    </div>
  )
}
