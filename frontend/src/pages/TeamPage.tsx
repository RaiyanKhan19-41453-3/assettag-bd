import { useState } from 'react'
import type { FormEvent } from 'react'
import { ShieldAlert, ShieldCheck, ShieldOff, UserPlus, Users } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { ConfirmDialog } from '../components/common/ConfirmDialog'
import { ErrorState } from '../components/common/ErrorState'
import { LoadingSpinner } from '../components/common/LoadingSpinner'
import { Modal } from '../components/common/Modal'
import { USER_ROLES } from '../constants'
import { useAuth } from '../context/AuthContext'
import { useDepartments } from '../hooks/useDepartments'
import { useInviteUser } from '../hooks/useTeam'
import {
  useAssignUserDepartment,
  useChangeUserRole,
  useDeactivateUser,
  useReactivateUser,
  useUsers
} from '../hooks/useUsers'
import type { UserRole } from '../types'

export function TeamPage() {
  const { t } = useTranslation()
  const { user: currentUser } = useAuth()
  const { data: users, isLoading, isError, refetch } = useUsers(undefined, true)
  const { data: departments } = useDepartments()
  const inviteMutation = useInviteUser()
  const deactivate = useDeactivateUser()
  const reactivate = useReactivateUser()
  const changeRole = useChangeUserRole()
  const assignDepartment = useAssignUserDepartment()

  const [open, setOpen] = useState(false)
  const [fullName, setFullName] = useState('')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [role, setRole] = useState<UserRole>('Employee')
  const [department, setDepartment] = useState('')
  const [confirmId, setConfirmId] = useState<string | null>(null)

  const isSelf = (id: string) => currentUser?.id === id
  const busy = deactivate.isPending || reactivate.isPending || changeRole.isPending || assignDepartment.isPending
  const target = users?.find((member) => member.id === confirmId)

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault()
    await inviteMutation.mutateAsync({
      fullName: fullName.trim(),
      email: email.trim().toLowerCase(),
      password,
      role,
      department: department.trim() || null
    })
    setOpen(false)
    setFullName('')
    setEmail('')
    setPassword('')
    setDepartment('')
  }

  const handleDeactivate = async () => {
    if (!confirmId) return
    try {
      await deactivate.mutateAsync(confirmId)
      setConfirmId(null)
    } catch {
      // The mutation already surfaces the API error as a toast.
    }
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t('pages.team.title')}</h1>
          <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('pages.team.subtitle')}</p>
        </div>
        <button type="button" className="btn-primary self-start" onClick={() => setOpen(true)}>
          <UserPlus className="h-4 w-4" /> {t('team.invite')}
        </button>
      </div>

      <div className="flex items-start gap-2 rounded-lg border border-amber-200 bg-amber-50 px-4 py-3 text-xs text-amber-800 dark:border-amber-900/40 dark:bg-amber-900/20 dark:text-amber-200">
        <ShieldAlert className="mt-0.5 h-4 w-4 shrink-0" />
        <p>{t('team.selfGuard')}</p>
      </div>

      <div className="card overflow-hidden">
        {isLoading ? (
          <div className="flex min-h-48 items-center justify-center"><LoadingSpinner label={t('common.loading')} /></div>
        ) : isError ? (
          <div className="p-4"><ErrorState message={t('team.loadError')} onRetry={() => void refetch()} /></div>
        ) : (
          <div className="divide-y divide-slate-100 dark:divide-slate-700">
            {users?.map((member) => {
              const self = isSelf(member.id)
              const active = member.isActive !== false
              const verified = member.emailVerified === true

              return (
                <div key={member.id} className="flex flex-wrap items-center gap-3 px-5 py-4">
                  <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-brand-100 text-sm font-bold text-brand-700 dark:bg-brand-900/40 dark:text-brand-300">
                    {member.fullName.charAt(0).toUpperCase()}
                  </div>
                  <div className="min-w-0 flex-1">
                    <p className="truncate text-sm font-semibold text-slate-800 dark:text-slate-100">
                      {member.fullName}
                      {self && <span className="ml-2 text-xs font-normal text-slate-400">({t('team.you')})</span>}
                    </p>
                    <p className="truncate text-xs text-slate-500 dark:text-slate-400">{member.email}</p>
                  </div>

                  <div className="flex flex-wrap items-center gap-1.5">
                    <span className={`rounded-full px-2.5 py-1 text-xs font-medium ${
                      active
                        ? 'bg-emerald-50 text-emerald-700 dark:bg-emerald-900/30 dark:text-emerald-300'
                        : 'bg-red-50 text-red-700 dark:bg-red-900/30 dark:text-red-300'
                    }`}>
                      {active ? t('team.active') : t('team.deactivated')}
                    </span>
                    <span className={`rounded-full px-2.5 py-1 text-xs font-medium ${
                      verified
                        ? 'bg-blue-50 text-blue-700 dark:bg-blue-900/30 dark:text-blue-300'
                        : 'bg-slate-100 text-slate-600 dark:bg-slate-700 dark:text-slate-300'
                    }`}>
                      {verified ? t('team.verified') : t('team.unverified')}
                    </span>
                    <span className="rounded-full bg-slate-100 dark:bg-slate-700 px-2.5 py-1 text-xs font-medium text-slate-600 dark:text-slate-300">
                      {t(`role.${member.role}`)}
                    </span>
                    {member.department && (
                      <span className="hidden rounded-full bg-slate-50 dark:bg-slate-900 px-2.5 py-1 text-xs text-slate-500 dark:text-slate-400 sm:inline">
                        {member.department}
                      </span>
                    )}
                  </div>

                  <div className={`flex flex-wrap items-center gap-2 ${self ? 'opacity-60' : ''}`}>
                    <select
                      className="input-field w-auto py-1.5 text-xs"
                      aria-label={t('team.changeRole')}
                      title={self ? t('team.selfGuard') : t('team.changeRole')}
                      value={member.role}
                      disabled={self || busy}
                      onChange={(event) => {
                        const nextRole = event.target.value as UserRole
                        if (nextRole !== member.role) {
                          void changeRole.mutateAsync({ id: member.id, role: nextRole }).catch(() => undefined)
                        }
                      }}
                    >
                      {USER_ROLES.map((item) => (
                        <option key={item} value={item}>{t(`role.${item}`)}</option>
                      ))}
                    </select>

                    <select
                      className="input-field w-auto py-1.5 text-xs"
                      aria-label={t('team.assignDepartment')}
                      title={self ? t('team.selfGuard') : t('team.assignDepartment')}
                      value={member.departmentId ?? ''}
                      disabled={self || busy}
                      onChange={(event) => {
                        const departmentId = event.target.value || null
                        void assignDepartment.mutateAsync({ id: member.id, departmentId }).catch(() => undefined)
                      }}
                    >
                      <option value="">{t('team.noDepartment')}</option>
                      {(departments ?? []).map((item) => (
                        <option key={item.id} value={item.id}>{item.name}</option>
                      ))}
                    </select>

                    {active ? (
                      <button
                        type="button"
                        className="btn-secondary px-2.5 py-1.5 text-xs"
                        disabled={self || busy}
                        title={self ? t('team.selfGuard') : t('team.deactivate')}
                        onClick={() => setConfirmId(member.id)}
                      >
                        <ShieldOff className="h-3.5 w-3.5" /> {t('team.deactivate')}
                      </button>
                    ) : (
                      <button
                        type="button"
                        className="btn-secondary px-2.5 py-1.5 text-xs"
                        disabled={self || busy}
                        title={self ? t('team.selfGuard') : t('team.reactivate')}
                        onClick={() => void reactivate.mutateAsync(member.id).catch(() => undefined)}
                      >
                        <ShieldCheck className="h-3.5 w-3.5" /> {t('team.reactivate')}
                      </button>
                    )}
                  </div>
                </div>
              )
            })}
            {users?.length === 0 && (
              <p className="px-5 py-10 text-center text-sm text-slate-500 dark:text-slate-400">{t('team.noMembers')}</p>
            )}
          </div>
        )}
      </div>

      <ConfirmDialog
        open={confirmId !== null}
        title={t('team.deactivate')}
        message={t('team.deactivateConfirm', { name: target?.fullName ?? '' })}
        confirmLabel={t('team.deactivate')}
        loading={deactivate.isPending}
        onConfirm={() => void handleDeactivate()}
        onClose={() => setConfirmId(null)}
      />

      <Modal open={open} onClose={() => setOpen(false)} title={t('team.invite')}>
        <form onSubmit={(event) => void handleSubmit(event)} className="space-y-4">
          <div>
            <label className="label-field" htmlFor="invite-name">{t('team.fullName')}</label>
            <input id="invite-name" className="input-field" value={fullName}
              onChange={(event) => setFullName(event.target.value)} required autoFocus />
          </div>
          <div>
            <label className="label-field" htmlFor="invite-email">Email</label>
            <input id="invite-email" type="email" className="input-field" value={email}
              onChange={(event) => setEmail(event.target.value)} required />
          </div>
          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label className="label-field" htmlFor="invite-role">{t('team.changeRole')}</label>
              <select id="invite-role" className="input-field" value={role}
                onChange={(event) => setRole(event.target.value as UserRole)}>
                {USER_ROLES.map((item) => <option key={item} value={item}>{t(`role.${item}`)}</option>)}
              </select>
            </div>
            <div>
              <label className="label-field" htmlFor="invite-department">{t('team.assignDepartment')}</label>
              <input id="invite-department" className="input-field" value={department}
                onChange={(event) => setDepartment(event.target.value)} placeholder={t('common.optional')} />
            </div>
          </div>
          <div>
            <label className="label-field" htmlFor="invite-password">{t('team.temporaryPassword')}</label>
            <input id="invite-password" type="password" className="input-field" value={password}
              onChange={(event) => setPassword(event.target.value)} minLength={8} required />
            <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">{t('team.passwordHint')}</p>
          </div>
          <div className="flex flex-col-reverse gap-3 pt-2 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => setOpen(false)} disabled={inviteMutation.isPending}>
              {t('common.cancel')}
            </button>
            <button type="submit" className="btn-primary" disabled={inviteMutation.isPending}>
              <Users className="h-4 w-4" /> {inviteMutation.isPending ? t('common.loading') : t('team.invite')}
            </button>
          </div>
        </form>
      </Modal>
    </div>
  )
}
