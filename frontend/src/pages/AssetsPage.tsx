import { useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { Copy, Download, FileSpreadsheet, Layers3, Plus, Printer, Search, SlidersHorizontal, Trash2, UserPlus } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { AssetFormModal } from '../components/assets/AssetFormModal'
import { AssignAssetModal } from '../components/assets/AssignAssetModal'
import { AssetTable } from '../components/assets/AssetTable'
import { ConfirmDialog } from '../components/common/ConfirmDialog'
import { EmptyState } from '../components/common/EmptyState'
import { ErrorState } from '../components/common/ErrorState'
import { LoadingSpinner } from '../components/common/LoadingSpinner'
import { Modal } from '../components/common/Modal'
import { Pagination } from '../components/common/Pagination'
import { QRCodeImage } from '../components/common/QRCodeImage'
import { ASSET_CATEGORIES, ASSET_STATUSES, categoryKey, statusKey } from '../constants'
import { useAuth } from '../context/AuthContext'
import {
  useAdvancedAssets,
  useAssets,
  useCreateAsset,
  useDeleteAsset,
  useImportAssets
} from '../hooks/useAssets'
import { useAssignAsset } from '../hooks/useAssignments'
import { useBulkAssignAssets, useBulkDeleteAssets, useBulkUpdateAssets } from '../hooks/useBulkAssets'
import { useDebounce } from '../hooks/useDebounce'
import { storeLabelTags } from '../hooks/useAssetsByTags'
import { useDepartments } from '../hooks/useDepartments'
import { useLocations } from '../hooks/useLocations'
import { useDownloadReport } from '../hooks/useReports'
import { USER_SEARCH_MAX_USERS, useUserSearch } from '../hooks/useUsers'
import { useVendors } from '../hooks/useVendors'
import type {
  Asset,
  AssetCategory,
  AssetFilters,
  AssetStatus,
  CreateAssetRequest,
  ImportAssetsResult,
  UpdateAssetRequest
} from '../types'

export function AssetsPage() {
  const { t } = useTranslation()
  const [search, setSearch] = useState('')
  const [category, setCategory] = useState<AssetCategory | ''>('')
  const [status, setStatus] = useState<AssetStatus | ''>('')
  const [locationId, setLocationId] = useState('')
  const [departmentId, setDepartmentId] = useState('')
  const [vendorId, setVendorId] = useState('')
  const [minCost, setMinCost] = useState('')
  const [maxCost, setMaxCost] = useState('')
  const [advancedMode, setAdvancedMode] = useState(false)
  const [formOpen, setFormOpen] = useState(false)
  const [assignAsset, setAssignAsset] = useState<Asset | null>(null)
  const [deleteTarget, setDeleteTarget] = useState<Asset | null>(null)
  const [createdAsset, setCreatedAsset] = useState<Asset | null>(null)
  const [importResult, setImportResult] = useState<ImportAssetsResult | null>(null)
  const [pageNumber, setPageNumber] = useState(1)
  const [sortBy, setSortBy] = useState('created')
  const [descending, setDescending] = useState(true)
  const [selectedIds, setSelectedIds] = useState<Set<string>>(new Set())
  const [bulkMode, setBulkMode] = useState<'update' | 'assign' | 'delete' | null>(null)
  const [bulkStatus, setBulkStatus] = useState<AssetStatus | ''>('')
  const [bulkLocationId, setBulkLocationId] = useState('')
  const [bulkDepartmentId, setBulkDepartmentId] = useState('')
  const [bulkVendorId, setBulkVendorId] = useState('')
  const [bulkUserId, setBulkUserId] = useState('')
  const [bulkDueDate, setBulkDueDate] = useState('')
  const fileInputRef = useRef<HTMLInputElement>(null)

  const debouncedSearch = useDebounce(search, 300)
  const navigate = useNavigate()
  const { hasRole } = useAuth()

  const filters: AssetFilters = {
    search: debouncedSearch || undefined,
    category: category || undefined,
    status: status || undefined,
    locationId: advancedMode ? locationId || undefined : undefined,
    departmentId: advancedMode ? departmentId || undefined : undefined,
    vendorId: advancedMode ? vendorId || undefined : undefined,
    minCost: advancedMode && minCost ? Number(minCost) : undefined,
    maxCost: advancedMode && maxCost ? Number(maxCost) : undefined,
    pageNumber,
    pageSize: 12,
    sortBy,
    descending
  }

  const basic = useAssets(filters, !advancedMode)
  const advanced = useAdvancedAssets(filters, advancedMode)
  const assets = advancedMode ? advanced : basic
  const { data, isLoading, isError, refetch } = assets

  const { data: locations } = useLocations()
  const { data: departments } = useDepartments()
  const { data: vendors } = useVendors()
  const {
    users: assignableUsers,
    searchTerm: userSearch,
    setSearchTerm: setUserSearch,
    truncated: usersTruncated
  } = useUserSearch('Employee', true)

  const createMutation = useCreateAsset()
  const assignMutation = useAssignAsset()
  const deleteMutation = useDeleteAsset()
  const importMutation = useImportAssets()
  const exportReport = useDownloadReport()
  const bulkUpdate = useBulkUpdateAssets()
  const bulkAssign = useBulkAssignAssets()
  const bulkDelete = useBulkDeleteAssets()

  // Deleting the last row on the final page would otherwise leave an empty page.
  useEffect(() => {
    if (data && data.totalPages > 0 && pageNumber > data.totalPages) setPageNumber(data.totalPages)
  }, [data, pageNumber])

  useEffect(() => setSelectedIds(new Set()), [pageNumber, debouncedSearch, category, status, advancedMode])

  const canManage = hasRole('ITManager', 'SuperAdmin')
  const canDelete = hasRole('SuperAdmin')

  const handleCreate = async (form: CreateAssetRequest | UpdateAssetRequest) => {
    const asset = await createMutation.mutateAsync(form as CreateAssetRequest)
    setFormOpen(false)
    setCreatedAsset(asset)
  }

  const handleAssign = async (
    employeeId: string,
    conditionNotes: string,
    dueDate?: string | null,
    signatureDataUrl?: string | null
  ) => {
    if (!assignAsset) return
    await assignMutation.mutateAsync({
      assetId: assignAsset.id,
      assignedToUserId: employeeId,
      conditionNotes: conditionNotes || null,
      dueDate: dueDate || null,
      signatureDataUrl: signatureDataUrl || null
    }).catch(() => undefined)
    setAssignAsset(null)
  }

  const handleImport = async (file: File) => {
    const result = await importMutation.mutateAsync(file)
    setImportResult(result)
    if (fileInputRef.current) fileInputRef.current.value = ''
  }

  const handleDelete = async () => {
    if (!deleteTarget) return
    await deleteMutation.mutateAsync(deleteTarget.id).catch(() => undefined)
    setDeleteTarget(null)
  }

  const openBulk = (mode: 'update' | 'assign' | 'delete') => {
    setBulkStatus('')
    setBulkLocationId('')
    setBulkDepartmentId('')
    setBulkVendorId('')
    setBulkUserId('')
    setBulkDueDate('')
    setBulkMode(mode)
  }

  const selectedAssetIds = () => [...selectedIds]

  const handleBulkUpdate = async () => {
    try {
      await bulkUpdate.mutateAsync({
        ids: selectedAssetIds(),
        status: bulkStatus || undefined,
        locationId: bulkLocationId || undefined,
        departmentId: bulkDepartmentId || undefined,
        vendorId: bulkVendorId || undefined
      })
      setBulkMode(null)
      setSelectedIds(new Set())
    } catch {
      // The mutation hook surfaces API errors as a toast.
    }
  }

  const handleBulkAssign = async () => {
    if (!bulkUserId) return
    try {
      await bulkAssign.mutateAsync({
        ids: selectedAssetIds(),
        assignedToUserId: bulkUserId,
        // Send the date-only value; the API normalises date-only strings.
        dueDate: bulkDueDate || null
      })
      setBulkMode(null)
      setSelectedIds(new Set())
    } catch {
      // The mutation hook surfaces API errors as a toast.
    }
  }

  const handleBulkDelete = async () => {
    try {
      await bulkDelete.mutateAsync(selectedAssetIds())
      setBulkMode(null)
      setSelectedIds(new Set())
    } catch {
      // The mutation hook surfaces API errors as a toast.
    }
  }

  const hasFilters = Boolean(search || category || status || locationId || departmentId || vendorId || minCost || maxCost)

  const clearFilters = () => {
    setSearch(''); setCategory(''); setStatus('')
    setLocationId(''); setDepartmentId(''); setVendorId('')
    setMinCost(''); setMaxCost('')
    setPageNumber(1)
  }

  const downloadQr = () => {
    if (!createdAsset?.qrCodeBase64) return
    const link = document.createElement('a')
    link.href = `data:image/png;base64,${createdAsset.qrCodeBase64}`
    link.download = `${createdAsset.assetTag}.png`
    link.click()
  }

  const toggleAll = () => {
    const items = data?.items ?? []
    const allSelected = items.length > 0 && items.every((asset) => selectedIds.has(asset.id))
    setSelectedIds(allSelected ? new Set() : new Set(items.map((asset) => asset.id)))
  }

  const toggleOne = (id: string) => {
    setSelectedIds((current) => {
      const next = new Set(current)
      if (next.has(id)) next.delete(id)
      else next.add(id)
      return next
    })
  }

  const printSelectedLabels = () => {
    const tags = (data?.items ?? []).filter((asset) => selectedIds.has(asset.id)).map((asset) => asset.assetTag)
    if (tags.length === 0) return
    storeLabelTags(tags.slice(0, 500))
    navigate('/labels')
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t('pages.assets.title')}</h1>
          <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('pages.assets.subtitle')}</p>
        </div>
        {canManage && (
          <div className="flex flex-wrap gap-2">
            <button type="button" className="btn-secondary" onClick={() => navigate('/duplicates')} title={t('pages.duplicates.title')}>
              <Copy className="h-4 w-4" /> {t('duplicates.link')}
            </button>
            <button type="button" className="btn-secondary" onClick={() => fileInputRef.current?.click()}>
              <FileSpreadsheet className="h-4 w-4" /> {t('common.import')} Excel
            </button>
            <input
              ref={fileInputRef}
              type="file"
              accept=".xlsx,.xlsm"
              className="hidden"
              onChange={(event) => {
                const file = event.target.files?.[0]
                if (file) void handleImport(file)
              }}
              aria-label="Import assets from Excel"
            />
            <button type="button" className="btn-secondary" onClick={() => void exportReport.mutateAsync({ kind: 'assets', format: 'csv' })}>
              <Download className="h-4 w-4" /> {t('common.export')}
            </button>
            <button type="button" className="btn-primary self-start" onClick={() => setFormOpen(true)}>
              <Plus className="h-4 w-4" /> {t('common.add')} asset
            </button>
          </div>
        )}
      </div>

      <div className="card overflow-hidden">
        <div className="flex flex-col gap-3 border-b border-slate-200 dark:border-slate-700 p-4 dark:border-slate-700 sm:flex-row sm:items-center">
          <div className="relative flex-1">
            <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
            <input
              className="input-field pl-9"
              placeholder="Search name, tag or serial number…"
              value={search}
              onChange={(event) => { setSearch(event.target.value); setPageNumber(1) }}
              aria-label="Search assets"
            />
          </div>
          <div className="flex flex-wrap gap-2">
            <select
              className="input-field sm:w-40"
              value={category}
              onChange={(event) => { setCategory(event.target.value as AssetCategory | ''); setPageNumber(1) }}
              aria-label="Filter by category"
            >
              <option value="">{t('common.all')} categories</option>
              {ASSET_CATEGORIES.map((item) => <option key={item} value={item}>{t(categoryKey(item))}</option>)}
            </select>
            <select
              className="input-field sm:w-44"
              value={status}
              onChange={(event) => { setStatus(event.target.value as AssetStatus | ''); setPageNumber(1) }}
              aria-label="Filter by status"
            >
              <option value="">{t('common.all')} statuses</option>
              {ASSET_STATUSES.map((item) => <option key={item} value={item}>{t(statusKey(item))}</option>)}
            </select>
            <button
              type="button"
              className={`btn-secondary px-3 py-2 text-xs ${advancedMode ? 'ring-2 ring-brand-500' : ''}`}
              onClick={() => setAdvancedMode((value) => !value)}
            >
              <SlidersHorizontal className="h-3.5 w-3.5" /> Advanced
            </button>
            <select
              className="input-field sm:w-40"
              value={`${sortBy}:${descending ? 'desc' : 'asc'}`}
              onChange={(event) => {
                const [field, direction] = event.target.value.split(':')
                setSortBy(field)
                setDescending(direction === 'desc')
                setPageNumber(1)
              }}
              aria-label="Sort assets"
            >
              <option value="created:desc">Newest first</option>
              <option value="created:asc">Oldest first</option>
              <option value="name:asc">Name A–Z</option>
              <option value="name:desc">Name Z–A</option>
              <option value="purchase:desc">Recently purchased</option>
            </select>
          </div>
        </div>

        {advancedMode && (
          <div className="grid gap-3 border-b border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-slate-900/60 p-4 dark:border-slate-700 dark:bg-slate-800/40 sm:grid-cols-2 lg:grid-cols-3">
            <select className="input-field" value={locationId} onChange={(event) => { setLocationId(event.target.value); setPageNumber(1) }} aria-label="Filter by location">
              <option value="">{t('asset.location')}: {t('common.all')}</option>
              {(locations ?? []).map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}
            </select>
            <select className="input-field" value={departmentId} onChange={(event) => { setDepartmentId(event.target.value); setPageNumber(1) }} aria-label="Filter by department">
              <option value="">{t('asset.department')}: {t('common.all')}</option>
              {(departments ?? []).map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}
            </select>
            <select className="input-field" value={vendorId} onChange={(event) => { setVendorId(event.target.value); setPageNumber(1) }} aria-label="Filter by vendor">
              <option value="">{t('asset.vendor')}: {t('common.all')}</option>
              {(vendors ?? []).map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}
            </select>
            <input className="input-field" type="number" min={0} placeholder="Min cost" value={minCost} onChange={(event) => { setMinCost(event.target.value); setPageNumber(1) }} aria-label="Minimum purchase cost" />
            <input className="input-field" type="number" min={0} placeholder="Max cost" value={maxCost} onChange={(event) => { setMaxCost(event.target.value); setPageNumber(1) }} aria-label="Maximum purchase cost" />
          </div>
        )}

        {isLoading || (data && pageNumber > data.totalPages && data.totalPages > 0) ? (
          <div className="flex min-h-64 items-center justify-center"><LoadingSpinner label={t('common.loading')} /></div>
        ) : isError ? (
          <div className="p-4"><ErrorState onRetry={() => void refetch()} /></div>
        ) : !data?.items.length ? (
          <EmptyState
            title={hasFilters ? 'No matching assets' : t('common.noData')}
            description={hasFilters ? 'Try changing or clearing your filters.' : 'Add your first asset to start tracking it with a QR code.'}
            action={hasFilters
              ? <button type="button" className="btn-secondary" onClick={clearFilters}>Clear filters</button>
              : canManage
                ? <button type="button" className="btn-primary" onClick={() => setFormOpen(true)}><Plus className="h-4 w-4" /> {t('common.add')} asset</button>
                : undefined}
          />
        ) : (
          <>
            <div className="flex flex-wrap items-center justify-between gap-2 border-b border-slate-100 dark:border-slate-700 bg-slate-50 dark:bg-slate-900/60 px-5 py-2.5 text-xs text-slate-500 dark:border-slate-700 dark:bg-slate-800/40 dark:text-slate-400">
              <span>{data.totalCount} asset{data.totalCount === 1 ? '' : 's'}</span>
              <div className="flex items-center gap-3">
                {selectedIds.size > 0 && (
                  <>
                    <span className="font-semibold text-brand-700 dark:text-brand-300">{selectedIds.size} selected</span>
                    <button type="button" className="font-semibold text-brand-600 dark:text-brand-300 hover:underline" onClick={printSelectedLabels}>
                      <Printer className="mr-1 inline h-3.5 w-3.5" /> {t('common.print')}
                    </button>
                    {canManage && (
                      <>
                        <button type="button" className="font-semibold text-brand-600 dark:text-brand-300 hover:underline" onClick={() => openBulk('update')}>
                          <Layers3 className="mr-1 inline h-3.5 w-3.5" /> {t('bulk.update')}
                        </button>
                        <button type="button" className="font-semibold text-brand-600 dark:text-brand-300 hover:underline" onClick={() => openBulk('assign')}>
                          <UserPlus className="mr-1 inline h-3.5 w-3.5" /> {t('bulk.assign')}
                        </button>
                      </>
                    )}
                    {canDelete && (
                      <button type="button" className="font-semibold text-red-600 hover:underline dark:text-red-300" onClick={() => openBulk('delete')}>
                        <Trash2 className="mr-1 inline h-3.5 w-3.5" /> {t('bulk.delete')}
                      </button>
                    )}
                  </>
                )}
                {hasFilters && <button type="button" className="font-medium text-brand-600 dark:text-brand-300 hover:underline" onClick={clearFilters}>Clear filters</button>}
              </div>
            </div>
            <AssetTable
              assets={data.items}
              canManage={canManage}
              canDelete={canDelete}
              onView={(id) => navigate(`/assets/${id}`)}
              onAssign={setAssignAsset}
              onDelete={setDeleteTarget}
              selectedIds={selectedIds}
              onToggle={toggleOne}
              onToggleAll={toggleAll}
            />
            <Pagination pageNumber={data.pageNumber} totalPages={data.totalPages} onChange={setPageNumber} totalCount={data.totalCount} pageSize={data.pageSize} />
          </>
        )}
      </div>

      <AssetFormModal
        open={formOpen}
        onClose={() => setFormOpen(false)}
        loading={createMutation.isPending}
        onSubmit={handleCreate}
      />

      <AssignAssetModal
        open={Boolean(assignAsset)}
        onClose={() => setAssignAsset(null)}
        asset={assignAsset}
        loading={assignMutation.isPending}
        onSubmit={handleAssign}
      />

      <ConfirmDialog
        open={Boolean(deleteTarget)}
        title="Delete asset?"
        message={`This will permanently delete "${deleteTarget?.name}" and its assignment/maintenance history. This action cannot be undone.`}
        confirmLabel="Delete asset"
        loading={deleteMutation.isPending}
        onConfirm={handleDelete}
        onClose={() => setDeleteTarget(null)}
      />

      <Modal
        open={Boolean(createdAsset)}
        onClose={() => setCreatedAsset(null)}
        title="Asset created"
        description="Print or save this QR code and attach it to the asset."
      >
        {createdAsset && (
          <div className="flex flex-col items-center gap-4 text-center">
            {createdAsset.qrCodeBase64 && (
              <QRCodeImage base64={createdAsset.qrCodeBase64} tag={createdAsset.assetTag} className="h-52 w-52" />
            )}
            <div>
              <p className="text-sm font-semibold text-slate-800 dark:text-slate-100">{createdAsset.name}</p>
              <p className="mt-1 font-mono text-sm text-brand-700 dark:text-brand-300">{createdAsset.assetTag}</p>
            </div>
            <button type="button" className="btn-primary w-full sm:w-auto" onClick={downloadQr}>
              <Download className="h-4 w-4" /> Download QR code
            </button>
          </div>
        )}
      </Modal>

      <Modal
        open={Boolean(importResult)}
        onClose={() => setImportResult(null)}
        title="Import complete"
        description="Review the results below. Invalid rows were skipped, nothing else was changed."
        size="lg"
      >
        {importResult && (
          <div className="space-y-4">
            <div className="grid grid-cols-2 gap-3">
              <div className="rounded-lg border border-emerald-100 bg-emerald-50 dark:bg-emerald-900/20 p-4 dark:border-emerald-900/40 dark:bg-emerald-900/20">
                <p className="text-2xl font-bold text-emerald-700 dark:text-emerald-300">{importResult.created}</p>
                <p className="text-xs font-medium text-emerald-700 dark:text-emerald-300">Assets created</p>
              </div>
              <div className="rounded-lg border border-amber-100 bg-amber-50 dark:bg-amber-900/20 p-4 dark:border-amber-900/40 dark:bg-amber-900/20">
                <p className="text-2xl font-bold text-amber-700 dark:text-amber-300">{importResult.skipped}</p>
                <p className="text-xs font-medium text-amber-700 dark:text-amber-300">Rows skipped</p>
              </div>
            </div>

            {importResult.created > 500 && (
              <p className="rounded-lg border border-amber-200 bg-amber-50 dark:bg-amber-900/20 px-3 py-2 text-xs text-amber-700 dark:border-amber-900/40 dark:bg-amber-900/20 dark:text-amber-300">
                Label sheets support up to 500 tags at a time — the first 500 will be printed.
              </p>
            )}

            {importResult.errors.length > 0 && (
              <div className="max-h-44 overflow-y-auto rounded-lg border border-red-100 bg-red-50 dark:bg-red-900/20 p-3 dark:border-red-900/40 dark:bg-red-900/20">
                <p className="mb-1.5 text-xs font-semibold text-red-700 dark:text-red-300">Row errors</p>
                <ul className="space-y-1 text-xs text-red-700 dark:text-red-300">
                  {importResult.errors.map((error) => <li key={error}>• {error}</li>)}
                </ul>
              </div>
            )}

            <div className="flex flex-col-reverse gap-3 sm:flex-row sm:justify-end">
              <button type="button" className="btn-secondary" onClick={() => setImportResult(null)}>Close</button>
              {importResult.created > 0 && (
                <button
                  type="button"
                  className="btn-primary"
                  onClick={() => {
                    storeLabelTags(importResult.assets.slice(0, 500).map((asset) => asset.assetTag))
                    setImportResult(null)
                    navigate('/labels')
                  }}
                >
                  <Download className="h-4 w-4" /> {t('common.print')} QR labels
                </button>
              )}
            </div>
          </div>
        )}
      </Modal>

      <Modal
        open={bulkMode === 'update' || bulkMode === 'assign'}
        onClose={() => setBulkMode(null)}
        title={bulkMode === 'assign' ? t('bulk.assignTitle') : t('bulk.updateTitle')}
        description={`${selectedIds.size} ${t('bulk.selected')}`}
      >
        {bulkMode === 'update' ? (
          <div className="space-y-4">
            <div>
              <label className="label-field" htmlFor="bulk-status">{t('common.status')}</label>
              <select
                id="bulk-status"
                className="input-field"
                value={bulkStatus}
                onChange={(event) => setBulkStatus(event.target.value as AssetStatus | '')}
              >
                <option value="">{t('bulk.keepStatus')}</option>
                {ASSET_STATUSES.map((item) => <option key={item} value={item}>{t(statusKey(item))}</option>)}
              </select>
            </div>
            <div className="grid gap-4 sm:grid-cols-2">
              <div>
                <label className="label-field" htmlFor="bulk-location">{t('asset.location')}</label>
                <select id="bulk-location" className="input-field" value={bulkLocationId} onChange={(event) => setBulkLocationId(event.target.value)}>
                  <option value="">{t('bulk.keepValue')}</option>
                  {(locations ?? []).map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}
                </select>
              </div>
              <div>
                <label className="label-field" htmlFor="bulk-department">{t('asset.department')}</label>
                <select id="bulk-department" className="input-field" value={bulkDepartmentId} onChange={(event) => setBulkDepartmentId(event.target.value)}>
                  <option value="">{t('bulk.keepValue')}</option>
                  {(departments ?? []).map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}
                </select>
              </div>
            </div>
            <div>
              <label className="label-field" htmlFor="bulk-vendor">{t('asset.vendor')}</label>
              <select id="bulk-vendor" className="input-field" value={bulkVendorId} onChange={(event) => setBulkVendorId(event.target.value)}>
                <option value="">{t('bulk.keepValue')}</option>
                {(vendors ?? []).map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}
              </select>
            </div>
          </div>
        ) : (
          <div className="space-y-4">
            <div>
              <label className="label-field" htmlFor="bulk-user-search">{t('common.search')}</label>
              <input
                id="bulk-user-search"
                className="input-field"
                placeholder={t('userPicker.search')}
                value={userSearch}
                onChange={(event) => { setUserSearch(event.target.value); setBulkUserId('') }}
              />
              <select id="bulk-user" className="input-field mt-2" value={bulkUserId} onChange={(event) => setBulkUserId(event.target.value)} required>
                <option value="">{t('bulk.selectUser')}</option>
                {assignableUsers.filter((user) => user.isActive !== false).map((user) => (
                  <option key={user.id} value={user.id}>{user.fullName} · {user.email}</option>
                ))}
              </select>
              {usersTruncated && (
                <p className="mt-1 text-xs text-amber-600 dark:text-amber-400">
                  {t('userPicker.capHint', { count: USER_SEARCH_MAX_USERS })}
                </p>
              )}
            </div>
            <div>
              <label className="label-field" htmlFor="bulk-due">{t('bulk.dueDate')} <span className="font-normal text-slate-400">({t('common.optional')})</span></label>
              <input id="bulk-due" type="date" className="input-field" value={bulkDueDate} onChange={(event) => setBulkDueDate(event.target.value)} />
            </div>
          </div>
        )}
        <div className="mt-6 flex flex-col-reverse gap-3 sm:flex-row sm:justify-end">
          <button type="button" className="btn-secondary" onClick={() => setBulkMode(null)} disabled={bulkUpdate.isPending || bulkAssign.isPending}>
            {t('common.cancel')}
          </button>
          <button
            type="button"
            className="btn-primary"
            disabled={bulkUpdate.isPending || bulkAssign.isPending ||
              (bulkMode === 'update'
                ? !bulkStatus && !bulkLocationId && !bulkDepartmentId && !bulkVendorId
                : !bulkUserId)}
            onClick={() => void (bulkMode === 'update' ? handleBulkUpdate() : handleBulkAssign())}
          >
            {bulkUpdate.isPending || bulkAssign.isPending ? t('common.loading') : t('common.save')}
          </button>
        </div>
      </Modal>

      <ConfirmDialog
        open={bulkMode === 'delete'}
        title={t('bulk.deleteTitle')}
        message={t('bulk.deleteConfirm', { count: selectedIds.size })}
        confirmLabel={t('bulk.delete')}
        loading={bulkDelete.isPending}
        onConfirm={() => void handleBulkDelete()}
        onClose={() => setBulkMode(null)}
      />
    </div>
  )
}
