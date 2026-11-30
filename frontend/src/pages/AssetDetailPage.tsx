import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import {
  ArrowLeft,
  CalendarDays,
  CheckCircle2,
  Download,
  Pencil,
  Printer,
  QrCode,
  RotateCcw,
  Trash2,
  UserPlus,
  Wrench
} from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { AssetFilesGallery } from '../components/assets/AssetFilesGallery'
import { AssetFormModal } from '../components/assets/AssetFormModal'
import { AssignAssetModal } from '../components/assets/AssignAssetModal'
import { DisposeAssetModal } from '../components/assets/DisposeAssetModal'
import { TransferAssetModal } from '../components/assets/TransferAssetModal'
import { ConfirmDialog } from '../components/common/ConfirmDialog'
import { EmptyState } from '../components/common/EmptyState'
import { ErrorState } from '../components/common/ErrorState'
import { LoadingSpinner } from '../components/common/LoadingSpinner'
import { Modal } from '../components/common/Modal'
import { QRCodeImage } from '../components/common/QRCodeImage'
import {
  AssetStatusBadge,
  MaintenanceStatusBadge
} from '../components/common/StatusBadge'
import { RepairRecordsSection } from '../components/assets/RepairRecordsSection'
import { WarrantyClaimsSection } from '../components/assets/WarrantyClaimsSection'
import { categoryKey, statusKey } from '../constants'
import { useAuth } from '../context/AuthContext'
import {
  useAsset,
  useDeleteAsset,
  useDisposeAsset,
  useTransferAsset,
  useUpdateAsset
} from '../hooks/useAssets'
import { useAssignmentHistory as useAssetHistory, useAssignAsset, useReturnAsset } from '../hooks/useAssignments'
import { useDepartments } from '../hooks/useDepartments'
import {
  useMaintenanceLogs,
  useReportMaintenance,
  useResolveMaintenance
} from '../hooks/useMaintenance'
import { useLocations } from '../hooks/useLocations'
import { useVendors } from '../hooks/useVendors'
import type { CustomFieldValues, TransferAssetRequest, UpdateAssetRequest } from '../types'
import { formatDate, formatDateTime, formatMoney } from '../utils/format'

function money(value?: number | null): string {
  return formatMoney(value)
}

function customFieldEntries(values?: CustomFieldValues | null): Array<{ label: string; value: string }> {
  if (!values) return []
  if (Array.isArray(values)) {
    return values.map((item) => ({
      label: item.name ?? item.key ?? item.definitionId ?? 'Field',
      value: item.value ?? '—'
    }))
  }
  if (typeof values === 'object') {
    return Object.entries(values).map(([key, value]) => ({ label: key, value: value ?? '—' }))
  }
  return []
}

export function AssetDetailPage() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const { t } = useTranslation()
  const { hasRole } = useAuth()

  const { data: asset, isLoading, isError, refetch } = useAsset(id)
  const { data: history } = useAssetHistory(id)
  const { data: logs } = useMaintenanceLogs(id)
  const { data: locations } = useLocations()
  const { data: departments } = useDepartments()
  const { data: vendors } = useVendors()

  const [assignOpen, setAssignOpen] = useState(false)
  const [transferOpen, setTransferOpen] = useState(false)
  const [disposeOpen, setDisposeOpen] = useState(false)
  const [editOpen, setEditOpen] = useState(false)
  const [deleteOpen, setDeleteOpen] = useState(false)
  const [reportOpen, setReportOpen] = useState(false)
  const [issue, setIssue] = useState('')

  const assignMutation = useAssignAsset()
  const transferMutation = useTransferAsset()
  const disposeMutation = useDisposeAsset()
  const returnMutation = useReturnAsset()
  const reportMutation = useReportMaintenance()
  const resolveMutation = useResolveMaintenance()
  const updateMutation = useUpdateAsset()
  const deleteMutation = useDeleteAsset()

  if (isLoading) {
    return <div className="card flex min-h-64 items-center justify-center"><LoadingSpinner label={t('common.loading')} /></div>
  }

  if (isError || !asset) {
    return (
      <div className="space-y-4">
        <Link to="/assets" className="inline-flex items-center gap-1.5 text-sm text-brand-600 dark:text-brand-300 hover:underline dark:text-brand-300">
          <ArrowLeft className="h-4 w-4" /> Back to assets
        </Link>
        <ErrorState message="This asset could not be loaded." onRetry={() => void refetch()} />
      </div>
    )
  }

  const canManage = hasRole('ITManager', 'SuperAdmin')
  const canDispose = hasRole('SuperAdmin')

  const locationName = asset.locationName ?? locations?.find((item) => item.id === asset.locationId)?.name
  const departmentName = asset.departmentName ?? departments?.find((item) => item.id === asset.departmentId)?.name
  const vendorName = asset.vendorName ?? vendors?.find((item) => item.id === asset.vendorId)?.name

  const monthlyDepreciation = asset.purchaseCost != null && asset.usefulLifeMonths
    ? asset.purchaseCost / asset.usefulLifeMonths
    : null
  const elapsedMonths = asset.purchaseDate
    ? Math.max(0, (Date.now() - new Date(asset.purchaseDate).getTime()) / (1000 * 60 * 60 * 24 * 30.44))
    : 0
  const bookValue = monthlyDepreciation != null && asset.purchaseCost != null
    ? Math.max(0, asset.purchaseCost - monthlyDepreciation * elapsedMonths)
    : null
  const fields = customFieldEntries(asset.customFieldValues)

  const downloadQr = () => {
    if (!asset.qrCodeBase64) return
    const link = document.createElement('a')
    link.href = `data:image/png;base64,${asset.qrCodeBase64}`
    link.download = `${asset.assetTag}.png`
    link.click()
  }

  const handleReport = async (event: FormEvent) => {
    event.preventDefault()
    if (!issue.trim()) return
    await reportMutation.mutateAsync({ assetId: asset.id, issueDescription: issue.trim() })
    setIssue('')
    setReportOpen(false)
  }

  return (
    <div className="space-y-6">
      <Link to="/assets" className="inline-flex items-center gap-1.5 text-sm text-brand-600 dark:text-brand-300 hover:underline dark:text-brand-300">
        <ArrowLeft className="h-4 w-4" /> Back to assets
      </Link>

      <div className="flex flex-col gap-3 sm:flex-row sm:items-start sm:justify-between">
        <div>
          <div className="flex flex-wrap items-center gap-3">
            <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{asset.name}</h1>
            <AssetStatusBadge status={asset.status} />
          </div>
          <p className="mt-1 font-mono text-sm text-brand-700 dark:text-brand-300">{asset.assetTag}</p>
        </div>
        <div className="flex flex-wrap gap-2">
          {asset.status === 'Available' && canManage && (
            <button type="button" className="btn-primary" onClick={() => setAssignOpen(true)}>
              <UserPlus className="h-4 w-4" /> {t('asset.assign')}
            </button>
          )}
          {(asset.status === 'Assigned' || asset.status === 'UnderMaintenance') && canManage && (
            <>
              <button
                type="button"
                className="btn-primary"
                disabled={returnMutation.isPending}
                onClick={() => void returnMutation.mutateAsync({ assetId: asset.id, conditionNotes: null })}
              >
                <RotateCcw className="h-4 w-4" /> {t('asset.return')}
              </button>
              <button type="button" className="btn-secondary" onClick={() => setTransferOpen(true)}>
                <UserPlus className="h-4 w-4" /> {t('asset.transfer')}
              </button>
            </>
          )}
          {asset.status !== 'Retired' && asset.status !== 'Disposed' && (
            <button type="button" className="btn-secondary" onClick={() => setReportOpen(true)}>
              <Wrench className="h-4 w-4" /> {t('asset.reportIssue')}
            </button>
          )}
          {canManage && (
            <button type="button" className="btn-secondary" onClick={() => setEditOpen(true)}>
              <Pencil className="h-4 w-4" /> {t('asset.edit')}
            </button>
          )}
          <Link to={`/labels?tag=${encodeURIComponent(asset.assetTag)}`} className="btn-secondary">
            <Printer className="h-4 w-4" /> {t('asset.printLabel')}
          </Link>
          {canDispose && asset.status !== 'Disposed' && (
            <button type="button" className="btn-secondary" onClick={() => setDisposeOpen(true)}>
              <Trash2 className="h-4 w-4" /> {t('asset.dispose')}
            </button>
          )}
          {canDispose && (
            <button type="button" className="btn-danger" onClick={() => setDeleteOpen(true)}>
              <Trash2 className="h-4 w-4" /> {t('common.delete')}
            </button>
          )}
        </div>
      </div>

      {asset.status === 'Disposed' && (
        <div className="rounded-lg border border-red-200 bg-red-50 dark:bg-red-900/20 px-4 py-3 text-sm text-red-700 dark:border-red-900/40 dark:bg-red-900/20 dark:text-red-300">
          Disposed on {formatDate(asset.disposedAt)}{asset.disposalReason ? ` · ${asset.disposalReason}` : ''}
        </div>
      )}

      {(asset.dueDate || asset.currentAssignmentDueDate) && asset.status === 'Assigned' && (
        <div className="rounded-lg border border-amber-200 bg-amber-50 dark:bg-amber-900/20 px-4 py-3 text-sm text-amber-800 dark:border-amber-900/40 dark:bg-amber-900/20 dark:text-amber-300">
          <CalendarDays className="mr-1.5 inline h-4 w-4" /> Handover due on {formatDate(asset.dueDate ?? asset.currentAssignmentDueDate)}
        </div>
      )}

      <div className="grid gap-4 lg:grid-cols-3">
        <div className="card p-5 lg:col-span-2">
          <h2 className="text-base font-bold text-slate-900 dark:text-slate-100">{t('asset.details')}</h2>
          <dl className="mt-4 grid gap-x-6 gap-y-4 sm:grid-cols-2">
            {[
              { label: 'Category', value: t(categoryKey(asset.category)) },
              { label: t('common.status'), value: t(statusKey(asset.status)) },
              { label: 'Serial number', value: asset.serialNumber ?? '—' },
              { label: 'Barcode', value: asset.barcode ?? '—' },
              { label: 'Current assignee', value: asset.currentAssigneeName ?? '—' },
              { label: t('asset.purchaseCost'), value: money(asset.purchaseCost) },
              { label: t('asset.vendor'), value: vendorName ?? '—' },
              { label: t('asset.location'), value: locationName ?? '—' },
              { label: t('asset.department'), value: departmentName ?? '—' },
              { label: t('asset.usefulLife'), value: asset.usefulLifeMonths ? `${asset.usefulLifeMonths} months` : '—' },
              { label: t('asset.depreciation'), value: monthlyDepreciation != null ? `${money(monthlyDepreciation)} / month · book value ${money(bookValue)}` : '—' },
              { label: 'Purchase date', value: formatDate(asset.purchaseDate) },
              { label: 'Warranty expiry', value: formatDate(asset.warrantyExpiryDate) },
              { label: 'Assigned on', value: formatDate(asset.assignedDate) },
              { label: 'Added on', value: formatDate(asset.createdAt) }
            ].map((item) => (
              <div key={item.label}>
                <dt className="text-xs font-medium uppercase tracking-wide text-slate-500 dark:text-slate-400">{item.label}</dt>
                <dd className="mt-1 text-sm text-slate-800 dark:text-slate-100">{item.value}</dd>
              </div>
            ))}
          </dl>

          {fields.length > 0 && (
            <div className="mt-6 border-t border-slate-200 dark:border-slate-700 pt-5 dark:border-slate-700">
              <h3 className="text-sm font-bold text-slate-900 dark:text-slate-100">{t('asset.customFields')}</h3>
              <dl className="mt-3 grid gap-x-6 gap-y-3 sm:grid-cols-2">
                {fields.map((field, index) => (
                  <div key={`${field.label}-${index}`}>
                    <dt className="text-xs uppercase tracking-wide text-slate-500 dark:text-slate-400">{field.label}</dt>
                    <dd className="mt-0.5 text-sm text-slate-800 dark:text-slate-100">{field.value}</dd>
                  </div>
                ))}
              </dl>
            </div>
          )}
        </div>

        <div className="card flex flex-col items-center justify-center gap-3 p-5">
          <h2 className="self-start text-base font-bold text-slate-900 dark:text-slate-100">QR tag</h2>
          {asset.qrCodeBase64 ? (
            <>
              <QRCodeImage base64={asset.qrCodeBase64} tag={asset.assetTag} className="h-44 w-44" />
              <button type="button" className="btn-secondary w-full text-xs" onClick={downloadQr}>
                <Download className="h-3.5 w-3.5" /> Download QR
              </button>
            </>
          ) : (
            <QrCode className="h-12 w-12 text-slate-300" />
          )}
          <p className="text-center text-xs text-slate-500 dark:text-slate-400">Scan to open this asset instantly.</p>
        </div>
      </div>

      <AssetFilesGallery assetId={asset.id} canManage={canManage} />

      <div className="grid gap-4 lg:grid-cols-2">
        <div className="card overflow-hidden">
          <div className="flex items-center gap-2 border-b border-slate-200 dark:border-slate-700 px-5 py-4 dark:border-slate-700">
            <CalendarDays className="h-4 w-4 text-slate-400" />
            <h2 className="text-base font-bold text-slate-900 dark:text-slate-100">{t('asset.history')}</h2>
          </div>
          {!history?.length ? (
            <EmptyState title="No assignments yet" description="Assignments will appear here once this asset is handed out." />
          ) : (
            <ul className="divide-y divide-slate-100 dark:divide-slate-700">
              {history.map((item) => (
                <li key={item.id} className="px-5 py-3.5">
                  <div className="flex items-start justify-between gap-3">
                    <p className="text-sm font-medium text-slate-800 dark:text-slate-100">{item.assignedToUserName}</p>
                    <span className={`text-xs ${item.returnedDate ? 'text-slate-400' : 'font-semibold text-blue-600'}`}>
                      {item.returnedDate ? 'Returned' : 'Active'}
                    </span>
                  </div>
                  <p className="mt-0.5 text-xs text-slate-500 dark:text-slate-400">
                    {formatDateTime(item.assignedDate)} · issued by {item.assignedByUserName}
                  </p>
                  {item.dueDate && (
                    <p className="mt-0.5 text-xs text-amber-600 dark:text-amber-400">Due {formatDate(item.dueDate)}</p>
                  )}
                  {item.handoverSignatureDataUrl && (
                    <img src={item.handoverSignatureDataUrl} alt="Handover signature" className="mt-2 h-12 rounded border border-slate-200 dark:border-slate-700 bg-white dark:bg-slate-800 object-contain dark:border-slate-700" />
                  )}
                  {item.returnedDate && (
                    <p className="mt-0.5 text-xs text-slate-500 dark:text-slate-400">Returned {formatDateTime(item.returnedDate)}</p>
                  )}
                  {item.conditionNotes && <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">“{item.conditionNotes}”</p>}
                </li>
              ))}
            </ul>
          )}
        </div>

        <div className="card overflow-hidden">
          <div className="flex items-center gap-2 border-b border-slate-200 dark:border-slate-700 px-5 py-4 dark:border-slate-700">
            <Wrench className="h-4 w-4 text-slate-400" />
            <h2 className="text-base font-bold text-slate-900 dark:text-slate-100">{t('asset.maintenanceLogs')}</h2>
          </div>
          {!logs?.length ? (
            <EmptyState title="No maintenance logs" description="Issues reported for this asset will appear here." />
          ) : (
            <ul className="divide-y divide-slate-100 dark:divide-slate-700">
              {logs.map((log) => (
                <li key={log.id} className="px-5 py-3.5">
                  <div className="flex items-start justify-between gap-3">
                    <p className="text-sm text-slate-800 dark:text-slate-100">{log.issueDescription}</p>
                    <MaintenanceStatusBadge status={log.status} />
                  </div>
                  <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">
                    Reported by {log.reportedByName} · {formatDateTime(log.createdAt)}
                  </p>
                  {log.dueDate && <p className="mt-0.5 text-xs text-amber-600 dark:text-amber-400">Due {formatDate(log.dueDate)}</p>}
                  {log.status !== 'Resolved' && canManage && (
                    <button
                      type="button"
                      className="mt-2 inline-flex items-center gap-1 text-xs font-semibold text-emerald-600 hover:underline"
                      disabled={resolveMutation.isPending}
                      onClick={() => void resolveMutation.mutateAsync(log.id)}
                    >
                      <CheckCircle2 className="h-3.5 w-3.5" /> Mark as resolved
                    </button>
                  )}
                  {log.resolvedAt && (
                    <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">Resolved {formatDateTime(log.resolvedAt)}</p>
                  )}
                </li>
              ))}
            </ul>
          )}
        </div>
      </div>

      <WarrantyClaimsSection assetId={asset.id} vendors={vendors} canManage={canManage} />
      <RepairRecordsSection assetId={asset.id} vendors={vendors} canManage={canManage} />

      <AssetFormModal
        open={editOpen}
        onClose={() => setEditOpen(false)}
        asset={asset}
        loading={updateMutation.isPending}
        onSubmit={async (form) => {
          await updateMutation.mutateAsync({ id: asset.id, data: form as UpdateAssetRequest })
          setEditOpen(false)
        }}
      />

      {canManage && (
        <AssignAssetModal
          open={assignOpen}
          onClose={() => setAssignOpen(false)}
          asset={asset}
          loading={assignMutation.isPending}
          onSubmit={async (employeeId, conditionNotes, dueDate, signatureDataUrl) => {
            await assignMutation.mutateAsync({
              assetId: asset.id,
              assignedToUserId: employeeId,
              conditionNotes: conditionNotes || null,
              dueDate: dueDate || null,
              signatureDataUrl: signatureDataUrl || null
            }).catch(() => undefined)
            setAssignOpen(false)
          }}
        />
      )}

      {canManage && (
        <TransferAssetModal
          open={transferOpen}
          onClose={() => setTransferOpen(false)}
          assetName={asset.name}
          assetTag={asset.assetTag}
          loading={transferMutation.isPending}
          onSubmit={async (form: TransferAssetRequest) => {
            await transferMutation.mutateAsync({ id: asset.id, data: form })
            setTransferOpen(false)
          }}
        />
      )}

      {canDispose && (
        <DisposeAssetModal
          open={disposeOpen}
          onClose={() => setDisposeOpen(false)}
          assetName={asset.name}
          loading={disposeMutation.isPending}
          onSubmit={async (reason, disposedAt) => {
            await disposeMutation.mutateAsync({ id: asset.id, data: { reason, disposedAt } })
            setDisposeOpen(false)
          }}
        />
      )}

      <ConfirmDialog
        open={deleteOpen}
        title="Delete asset?"
        message={`This will permanently delete "${asset.name}" and its history.`}
        confirmLabel="Delete asset"
        loading={deleteMutation.isPending}
        onConfirm={async () => {
          await deleteMutation.mutateAsync(asset.id)
          navigate('/assets')
        }}
        onClose={() => setDeleteOpen(false)}
      />

      <Modal open={reportOpen} onClose={() => setReportOpen(false)} title="Report maintenance issue">
        <form onSubmit={handleReport} className="space-y-4">
          <div>
            <label className="label-field" htmlFor="issue">Issue description *</label>
            <textarea
              id="issue"
              className="input-field min-h-28 resize-y"
              value={issue}
              onChange={(event) => setIssue(event.target.value)}
              placeholder="e.g. Battery drains within two hours"
              maxLength={2000}
              required
              autoFocus
            />
          </div>
          <div className="flex flex-col-reverse gap-3 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => setReportOpen(false)} disabled={reportMutation.isPending}>
              Cancel
            </button>
            <button type="submit" className="btn-primary" disabled={reportMutation.isPending}>
              {reportMutation.isPending ? 'Submitting…' : 'Submit report'}
            </button>
          </div>
        </form>
      </Modal>
    </div>
  )
}
