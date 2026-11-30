import { useTranslation } from 'react-i18next'
import type { AssetStatus, MaintenanceStatus } from '../../types'

const assetStyles: Record<AssetStatus, string> = {
  Available: 'bg-emerald-50 dark:bg-emerald-900/20 text-emerald-700 ring-emerald-600/20 dark:bg-emerald-900/30 dark:text-emerald-300',
  Assigned: 'bg-blue-50 text-blue-700 ring-blue-600/20 dark:bg-blue-900/30 dark:text-blue-300',
  UnderMaintenance: 'bg-amber-50 dark:bg-amber-900/20 text-amber-700 ring-amber-600/20 dark:bg-amber-900/30 dark:text-amber-300',
  Retired: 'bg-slate-100 dark:bg-slate-700 text-slate-600 dark:text-slate-300 ring-slate-500/20 dark:bg-slate-700 dark:text-slate-300',
  Disposed: 'bg-red-50 dark:bg-red-900/20 text-red-700 ring-red-600/20 dark:bg-red-900/30 dark:text-red-300'
}

const maintenanceStyles: Record<MaintenanceStatus, string> = {
  Reported: 'bg-amber-50 dark:bg-amber-900/20 text-amber-700 ring-amber-600/20 dark:bg-amber-900/30 dark:text-amber-300',
  InProgress: 'bg-blue-50 text-blue-700 ring-blue-600/20 dark:bg-blue-900/30 dark:text-blue-300',
  Resolved: 'bg-emerald-50 dark:bg-emerald-900/20 text-emerald-700 ring-emerald-600/20 dark:bg-emerald-900/30 dark:text-emerald-300'
}

const base = 'inline-flex items-center rounded-full px-2.5 py-0.5 text-xs font-medium ring-1 ring-inset'

export function AssetStatusBadge({ status }: { status: AssetStatus }) {
  const { t } = useTranslation()
  return <span className={`${base} ${assetStyles[status] ?? assetStyles.Retired}`}>{t(`status.${status}`)}</span>
}

export function MaintenanceStatusBadge({ status }: { status: MaintenanceStatus }) {
  const { t } = useTranslation()
  return <span className={`${base} ${maintenanceStyles[status]}`}>{t(`maintenance.${status}`)}</span>
}
