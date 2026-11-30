import { useState } from 'react'
import type { FormEvent } from 'react'
import { CalendarClock, History, Plus, Trash2, Users } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { ConfirmDialog } from '../components/common/ConfirmDialog'
import { EmptyState } from '../components/common/EmptyState'
import { ErrorState } from '../components/common/ErrorState'
import { LoadingSpinner } from '../components/common/LoadingSpinner'
import { Modal } from '../components/common/Modal'
import { useAuth } from '../context/AuthContext'
import {
  useCreateDelegation,
  useCreateEscalationPolicy,
  useDeleteDelegation,
  useDeleteEscalationPolicy,
  useDelegations,
  useEscalationHistory,
  useEscalationPolicies
} from '../hooks/useEscalations'
import { useUsers } from '../hooks/useUsers'
import type { CreateDelegationRequest, CreateEscalationPolicyRequest } from '../types'
import { formatDateTime } from '../utils/format'

interface DeleteTarget {
  kind: 'policy' | 'delegation'
  id: string
  label: string
}

function toLocalInputValue(iso?: string | null): string {
  if (!iso) return ''
  const date = new Date(iso)
  if (Number.isNaN(date.getTime())) return ''
  const pad = (value: number) => String(value).padStart(2, '0')
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`
}

function defaultStartsAt(): string {
  return toLocalInputValue(new Date().toISOString())
}

function defaultEndsAt(): string {
  return toLocalInputValue(new Date(Date.now() + 7 * 24 * 60 * 60 * 1000).toISOString())
}

const thClass = 'px-5 py-3 text-left text-xs font-semibold uppercase tracking-wide text-slate-500 dark:text-slate-400'
const tdClass = 'px-5 py-3 text-sm text-slate-700 dark:text-slate-200'

function isDelegationActive(startsAt: string, endsAt: string, isActive: boolean): boolean {
  if (!isActive) return false
  const now = Date.now()
  return new Date(startsAt).getTime() <= now && now <= new Date(endsAt).getTime()
}

export function EscalationsPage() {
  const { t } = useTranslation()
  const { user: currentUser } = useAuth()
  const { data: policies, isLoading: policiesLoading, isError: policiesError, refetch: refetchPolicies } = useEscalationPolicies()
  const { data: delegations, isLoading: delegationsLoading, isError: delegationsError, refetch: refetchDelegations } = useDelegations()
  const { data: history, isLoading: historyLoading, isError: historyError, refetch: refetchHistory } = useEscalationHistory()
  const { data: users } = useUsers(undefined, true)

  const createPolicy = useCreateEscalationPolicy()
  const deletePolicy = useDeleteEscalationPolicy()
  const createDelegation = useCreateDelegation()
  const deleteDelegation = useDeleteDelegation()

  const [policyOpen, setPolicyOpen] = useState(false)
  const [policyForm, setPolicyForm] = useState<CreateEscalationPolicyRequest>({
    name: '',
    entityType: 'Maintenance',
    warningHours: 24,
    breachHours: 72,
    escalateToUserId: '',
    isActive: true
  })
  const [delegationOpen, setDelegationOpen] = useState(false)
  const [delegationForm, setDelegationForm] = useState<CreateDelegationRequest>({
    fromUserId: currentUser?.id ?? '',
    toUserId: '',
    startsAt: defaultStartsAt(),
    endsAt: defaultEndsAt(),
    reason: '',
    isActive: true
  })
  const [deleteTarget, setDeleteTarget] = useState<DeleteTarget | null>(null)

  const userName = (id?: string | null) => {
    if (!id) return '—'
    return users?.find((item) => item.id === id)?.fullName ?? id.slice(0, 8)
  }

  const openDelegationForm = () => {
    setDelegationForm({
      fromUserId: currentUser?.id ?? '',
      toUserId: '',
      startsAt: defaultStartsAt(),
      endsAt: defaultEndsAt(),
      reason: '',
      isActive: true
    })
    setDelegationOpen(true)
  }

  const submitPolicy = async (event: FormEvent) => {
    event.preventDefault()
    if (!policyForm.name.trim() || !policyForm.escalateToUserId) return
    try {
      await createPolicy.mutateAsync({
        ...policyForm,
        name: policyForm.name.trim(),
        warningHours: Number(policyForm.warningHours),
        breachHours: Number(policyForm.breachHours)
      })
      setPolicyOpen(false)
      setPolicyForm({ name: '', entityType: 'Maintenance', warningHours: 24, breachHours: 72, escalateToUserId: '', isActive: true })
    } catch {
      // The mutation hook surfaces API errors as a toast.
    }
  }

  const submitDelegation = async (event: FormEvent) => {
    event.preventDefault()
    if (!delegationForm.toUserId || !delegationForm.startsAt || !delegationForm.endsAt) return
    try {
      await createDelegation.mutateAsync({
        ...delegationForm,
        fromUserId: delegationForm.fromUserId || undefined,
        startsAt: new Date(delegationForm.startsAt).toISOString(),
        endsAt: new Date(delegationForm.endsAt).toISOString(),
        reason: delegationForm.reason?.trim() || null
      })
      setDelegationOpen(false)
    } catch {
      // The mutation hook surfaces API errors as a toast.
    }
  }

  const confirmDelete = async () => {
    if (!deleteTarget) return
    try {
      if (deleteTarget.kind === 'policy') {
        await deletePolicy.mutateAsync(deleteTarget.id)
      } else {
        await deleteDelegation.mutateAsync(deleteTarget.id)
      }
      setDeleteTarget(null)
    } catch {
      // The mutation hook surfaces API errors as a toast.
    }
  }

  const activeUsers = (users ?? []).filter((item) => item.isActive !== false)
  const userOptions = activeUsers.length > 0 ? activeUsers : (users ?? [])
  const userPicker = (id: string, onChange: (value: string) => void, idPrefix: string) => (
    <select
      id={idPrefix}
      className="input-field"
      value={id}
      onChange={(event) => onChange(event.target.value)}
      required
    >
      <option value="">{t('escalation.selectUser')}</option>
      {userOptions.map((item) => (
        <option key={item.id} value={item.id}>{item.fullName} · {item.email}</option>
      ))}
    </select>
  )

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t('pages.escalations.title')}</h1>
        <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('pages.escalations.subtitle')}</p>
      </div>

      <section className="card overflow-hidden">
        <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-200 px-5 py-4 dark:border-slate-700">
          <div className="flex items-center gap-2">
            <CalendarClock className="h-4 w-4 text-slate-400" />
            <h2 className="text-base font-bold text-slate-900 dark:text-slate-100">{t('escalation.policies')}</h2>
          </div>
          <button type="button" className="btn-primary" onClick={() => setPolicyOpen(true)}>
            <Plus className="h-4 w-4" /> {t('common.create')}
          </button>
        </div>
        {policiesLoading ? (
          <div className="flex min-h-40 items-center justify-center"><LoadingSpinner label={t('common.loading')} /></div>
        ) : policiesError ? (
          <div className="p-4"><ErrorState onRetry={() => void refetchPolicies()} /></div>
        ) : !policies?.length ? (
          <EmptyState title={t('escalation.noPolicies')} />
        ) : (
          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-100 dark:divide-slate-700">
              <thead className="bg-slate-50 dark:bg-slate-800/60">
                <tr>
                  <th className={thClass}>{t('common.name')}</th>
                  <th className={thClass}>{t('escalation.entityType')}</th>
                  <th className={thClass}>SLA</th>
                  <th className={thClass}>{t('escalation.escalateTo')}</th>
                  <th className={thClass}>{t('common.status')}</th>
                  <th className={thClass}>{t('common.actions')}</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100 dark:divide-slate-700">
                {policies.map((policy) => (
                  <tr key={policy.id}>
                    <td className={`${tdClass} font-medium`}>{policy.name}</td>
                    <td className={tdClass}>{t(`escalation.types.${policy.entityType}`, { defaultValue: policy.entityType })}</td>
                    <td className={tdClass}>
                      {t('escalation.warningHours')}: {policy.warningHours} · {t('escalation.breachHours')}: {policy.breachHours}
                    </td>
                    <td className={tdClass}>{userName(policy.escalateToUserId)}</td>
                    <td className={tdClass}>
                      <span className={`rounded-full px-2.5 py-0.5 text-xs font-medium ${
                        policy.isActive
                          ? 'bg-emerald-50 text-emerald-700 dark:bg-emerald-900/30 dark:text-emerald-300'
                          : 'bg-slate-100 text-slate-600 dark:bg-slate-700 dark:text-slate-300'
                      }`}>
                        {policy.isActive ? t('escalation.active') : t('escalation.paused')}
                      </span>
                    </td>
                    <td className={tdClass}>
                      <button
                        type="button"
                        className="rounded-lg p-2 text-slate-500 hover:bg-red-50 hover:text-red-600 dark:text-slate-400 dark:hover:bg-red-900/20 dark:hover:text-red-300"
                        aria-label={`${t('common.delete')} ${policy.name}`}
                        onClick={() => setDeleteTarget({ kind: 'policy', id: policy.id, label: policy.name })}
                      >
                        <Trash2 className="h-4 w-4" />
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      <section className="card overflow-hidden">
        <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-200 px-5 py-4 dark:border-slate-700">
          <div className="flex items-center gap-2">
            <Users className="h-4 w-4 text-slate-400" />
            <h2 className="text-base font-bold text-slate-900 dark:text-slate-100">{t('escalation.delegations')}</h2>
          </div>
          <button type="button" className="btn-primary" onClick={openDelegationForm}>
            <Plus className="h-4 w-4" /> {t('common.create')}
          </button>
        </div>
        {delegationsLoading ? (
          <div className="flex min-h-40 items-center justify-center"><LoadingSpinner label={t('common.loading')} /></div>
        ) : delegationsError ? (
          <div className="p-4"><ErrorState onRetry={() => void refetchDelegations()} /></div>
        ) : !delegations?.length ? (
          <EmptyState title={t('escalation.noDelegations')} />
        ) : (
          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-100 dark:divide-slate-700">
              <thead className="bg-slate-50 dark:bg-slate-800/60">
                <tr>
                  <th className={thClass}>{t('escalation.fromUser')}</th>
                  <th className={thClass}>{t('escalation.toUser')}</th>
                  <th className={thClass}>{t('escalation.startsAt')}</th>
                  <th className={thClass}>{t('escalation.endsAt')}</th>
                  <th className={thClass}>{t('escalation.reason')}</th>
                  <th className={thClass}>{t('common.status')}</th>
                  <th className={thClass}>{t('common.actions')}</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100 dark:divide-slate-700">
                {delegations.map((delegation) => {
                  const active = isDelegationActive(delegation.startsAt, delegation.endsAt, delegation.isActive)
                  return (
                    <tr key={delegation.id}>
                      <td className={tdClass}>{userName(delegation.fromUserId)}</td>
                      <td className={tdClass}>{userName(delegation.toUserId)}</td>
                      <td className={tdClass}>{formatDateTime(delegation.startsAt)}</td>
                      <td className={tdClass}>{formatDateTime(delegation.endsAt)}</td>
                      <td className={tdClass}>{delegation.reason ?? '—'}</td>
                      <td className={tdClass}>
                        <span className={`rounded-full px-2.5 py-0.5 text-xs font-medium ${
                          active
                            ? 'bg-emerald-50 text-emerald-700 dark:bg-emerald-900/30 dark:text-emerald-300'
                            : 'bg-slate-100 text-slate-600 dark:bg-slate-700 dark:text-slate-300'
                        }`}>
                          {active ? t('escalation.active') : delegation.isActive ? t('escalation.expired') : t('escalation.paused')}
                        </span>
                      </td>
                      <td className={tdClass}>
                        <button
                          type="button"
                          className="rounded-lg p-2 text-slate-500 hover:bg-red-50 hover:text-red-600 dark:text-slate-400 dark:hover:bg-red-900/20 dark:hover:text-red-300"
                          aria-label={`${t('common.delete')} ${userName(delegation.toUserId)}`}
                          onClick={() => setDeleteTarget({ kind: 'delegation', id: delegation.id, label: userName(delegation.toUserId) })}
                        >
                          <Trash2 className="h-4 w-4" />
                        </button>
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
        )}
      </section>

      <section className="card overflow-hidden">
        <div className="flex items-center gap-2 border-b border-slate-200 px-5 py-4 dark:border-slate-700">
          <History className="h-4 w-4 text-slate-400" />
          <h2 className="text-base font-bold text-slate-900 dark:text-slate-100">{t('escalation.history')}</h2>
        </div>
        {historyLoading ? (
          <div className="flex min-h-40 items-center justify-center"><LoadingSpinner label={t('common.loading')} /></div>
        ) : historyError ? (
          <div className="p-4"><ErrorState onRetry={() => void refetchHistory()} /></div>
        ) : !history?.length ? (
          <EmptyState title={t('escalation.noHistory')} />
        ) : (
          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-100 dark:divide-slate-700">
              <thead className="bg-slate-50 dark:bg-slate-800/60">
                <tr>
                  <th className={thClass}>{t('escalation.time')}</th>
                  <th className={thClass}>{t('escalation.entity')}</th>
                  <th className={thClass}>{t('escalation.level')}</th>
                  <th className={thClass}>{t('escalation.notified')}</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100 dark:divide-slate-700">
                {history.map((record) => (
                  <tr key={record.id}>
                    <td className={tdClass}>{formatDateTime(record.createdAt)}</td>
                    <td className={tdClass}>
                      {t(`escalation.types.${record.entityType}`, { defaultValue: record.entityType })} · {record.entityId.slice(0, 8)}
                    </td>
                    <td className={tdClass}>
                      <span className={`rounded-full px-2.5 py-0.5 text-xs font-medium ${
                        record.level === 'Breach'
                          ? 'bg-red-50 text-red-700 dark:bg-red-900/30 dark:text-red-300'
                          : 'bg-amber-50 text-amber-700 dark:bg-amber-900/30 dark:text-amber-300'
                      }`}>
                        {t(`escalation.levels.${record.level}`, { defaultValue: record.level })}
                      </span>
                    </td>
                    <td className={tdClass}>{userName(record.notifiedUserId)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      <Modal open={policyOpen} onClose={() => setPolicyOpen(false)} title={t('escalation.newPolicy')}>
        <form onSubmit={(event) => void submitPolicy(event)} className="space-y-4">
          <div>
            <label className="label-field" htmlFor="policy-name">{t('common.name')} *</label>
            <input
              id="policy-name"
              className="input-field"
              value={policyForm.name}
              onChange={(event) => setPolicyForm({ ...policyForm, name: event.target.value })}
              required
              autoFocus
            />
          </div>
          <div>
            <label className="label-field" htmlFor="policy-entity">{t('escalation.entityType')}</label>
            <select
              id="policy-entity"
              className="input-field"
              value={policyForm.entityType}
              onChange={(event) => setPolicyForm({ ...policyForm, entityType: event.target.value as CreateEscalationPolicyRequest['entityType'] })}
            >
              <option value="Maintenance">{t('escalation.types.Maintenance')}</option>
              <option value="AssetRequest">{t('escalation.types.AssetRequest')}</option>
            </select>
          </div>
          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label className="label-field" htmlFor="policy-warning">{t('escalation.warningHours')}</label>
              <input
                id="policy-warning"
                type="number"
                min={1}
                className="input-field"
                value={policyForm.warningHours}
                onChange={(event) => setPolicyForm({ ...policyForm, warningHours: Number(event.target.value) })}
                required
              />
            </div>
            <div>
              <label className="label-field" htmlFor="policy-breach">{t('escalation.breachHours')}</label>
              <input
                id="policy-breach"
                type="number"
                min={1}
                className="input-field"
                value={policyForm.breachHours}
                onChange={(event) => setPolicyForm({ ...policyForm, breachHours: Number(event.target.value) })}
                required
              />
            </div>
          </div>
          <div>
            <label className="label-field" htmlFor="policy-user">{t('escalation.escalateTo')} *</label>
            {userPicker(policyForm.escalateToUserId, (value) => setPolicyForm({ ...policyForm, escalateToUserId: value }), 'policy-user')}
          </div>
          <label className="flex items-center gap-2 text-sm text-slate-700 dark:text-slate-200">
            <input
              type="checkbox"
              className="h-4 w-4 rounded border-slate-300 text-brand-600 focus:ring-brand-500"
              checked={policyForm.isActive ?? true}
              onChange={(event) => setPolicyForm({ ...policyForm, isActive: event.target.checked })}
            />
            {t('escalation.active')}
          </label>
          <div className="flex flex-col-reverse gap-3 pt-2 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => setPolicyOpen(false)} disabled={createPolicy.isPending}>
              {t('common.cancel')}
            </button>
            <button type="submit" className="btn-primary" disabled={createPolicy.isPending || !policyForm.name.trim() || !policyForm.escalateToUserId}>
              {t('common.create')}
            </button>
          </div>
        </form>
      </Modal>

      <Modal open={delegationOpen} onClose={() => setDelegationOpen(false)} title={t('escalation.newDelegation')}>
        <form onSubmit={(event) => void submitDelegation(event)} className="space-y-4">
          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label className="label-field" htmlFor="delegation-from">{t('escalation.fromUser')}</label>
              {userPicker(delegationForm.fromUserId ?? '', (value) => setDelegationForm({ ...delegationForm, fromUserId: value }), 'delegation-from')}
            </div>
            <div>
              <label className="label-field" htmlFor="delegation-to">{t('escalation.toUser')} *</label>
              {userPicker(delegationForm.toUserId, (value) => setDelegationForm({ ...delegationForm, toUserId: value }), 'delegation-to')}
            </div>
          </div>
          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label className="label-field" htmlFor="delegation-start">{t('escalation.startsAt')} *</label>
              <input
                id="delegation-start"
                type="datetime-local"
                className="input-field"
                value={delegationForm.startsAt ? toLocalInputValue(delegationForm.startsAt) : ''}
                onChange={(event) => setDelegationForm({ ...delegationForm, startsAt: event.target.value })}
                required
              />
            </div>
            <div>
              <label className="label-field" htmlFor="delegation-end">{t('escalation.endsAt')} *</label>
              <input
                id="delegation-end"
                type="datetime-local"
                className="input-field"
                value={delegationForm.endsAt ? toLocalInputValue(delegationForm.endsAt) : ''}
                onChange={(event) => setDelegationForm({ ...delegationForm, endsAt: event.target.value })}
                required
              />
            </div>
          </div>
          <div>
            <label className="label-field" htmlFor="delegation-reason">{t('escalation.reason')}</label>
            <input
              id="delegation-reason"
              className="input-field"
              value={delegationForm.reason ?? ''}
              onChange={(event) => setDelegationForm({ ...delegationForm, reason: event.target.value })}
              placeholder={t('common.optional')}
            />
          </div>
          <label className="flex items-center gap-2 text-sm text-slate-700 dark:text-slate-200">
            <input
              type="checkbox"
              className="h-4 w-4 rounded border-slate-300 text-brand-600 focus:ring-brand-500"
              checked={delegationForm.isActive ?? true}
              onChange={(event) => setDelegationForm({ ...delegationForm, isActive: event.target.checked })}
            />
            {t('escalation.active')}
          </label>
          <div className="flex flex-col-reverse gap-3 pt-2 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => setDelegationOpen(false)} disabled={createDelegation.isPending}>
              {t('common.cancel')}
            </button>
            <button
              type="submit"
              className="btn-primary"
              disabled={createDelegation.isPending || !delegationForm.toUserId || !delegationForm.startsAt || !delegationForm.endsAt}
            >
              {t('common.create')}
            </button>
          </div>
        </form>
      </Modal>

      <ConfirmDialog
        open={deleteTarget !== null}
        title={deleteTarget?.kind === 'policy' ? t('escalation.deletePolicy') : t('escalation.deleteDelegation')}
        message={deleteTarget ? `${deleteTarget.label} · ${t('common.deleteConfirm')}` : t('common.deleteConfirm')}
        confirmLabel={t('common.delete')}
        loading={deletePolicy.isPending || deleteDelegation.isPending}
        onConfirm={() => void confirmDelete()}
        onClose={() => setDeleteTarget(null)}
      />
    </div>
  )
}
