import { useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { useSearchParams } from 'react-router-dom'
import {
  Camera,
  CameraOff,
  ClipboardCheck,
  Keyboard,
  PackageSearch,
  RotateCcw,
  Search,
  UserPlus,
  WifiOff
} from 'lucide-react'
import { Html5Qrcode, Html5QrcodeSupportedFormats } from 'html5-qrcode'
import { useTranslation } from 'react-i18next'
import { AssignAssetModal } from '../components/assets/AssignAssetModal'
import { Modal } from '../components/common/Modal'
import { QRCodeImage } from '../components/common/QRCodeImage'
import { AssetStatusBadge } from '../components/common/StatusBadge'
import { AUDIT_ITEM_STATUSES } from '../constants'
import { ApiError } from '../services/api'
import { enqueueCount, readOfflineCounts, removeCount } from '../services/offlineQueue'
import { useAssetByTag } from '../hooks/useAssets'
import { useAssignAsset, useReturnAsset } from '../hooks/useAssignments'
import { useAuditCampaign, useCountAuditAssetAny } from '../hooks/useAuditCampaigns'
import type { AuditItemStatus } from '../types'
import { formatDate } from '../utils/format'

const READER_ID = 'qr-reader'

interface CameraDevice {
  id: string
  label: string
}

export function ScannerPage() {
  const { t } = useTranslation()
  const [searchParams] = useSearchParams()
  const campaignId = searchParams.get('campaignId')

  const [tag, setTag] = useState<string | null>(null)
  const [manualTag, setManualTag] = useState('')
  const [scanning, setScanning] = useState(false)
  const [cameraError, setCameraError] = useState('')
  const [assignOpen, setAssignOpen] = useState(false)
  const [returnNotes, setReturnNotes] = useState('')
  const [returnOpen, setReturnOpen] = useState(false)
  const [cameras, setCameras] = useState<CameraDevice[]>([])
  const [cameraId, setCameraId] = useState('')
  const [countStatus, setCountStatus] = useState<AuditItemStatus>('Found')
  const [countNotes, setCountNotes] = useState('')
  const [queuedCount, setQueuedCount] = useState(() => readOfflineCounts().length)

  const scannerRef = useRef<Html5Qrcode | null>(null)
  const lastScannedRef = useRef<string | null>(null)
  const mountedRef = useRef(true)
  const replayingRef = useRef(false)

  const { data: asset, isLoading, isError, error, refetch } = useAssetByTag(tag)
  const { data: campaign } = useAuditCampaign(campaignId ?? undefined)
  const assignMutation = useAssignAsset()
  const returnMutation = useReturnAsset()
  const countMutation = useCountAuditAssetAny()

  useEffect(() => {
    mountedRef.current = true
    let active = true
    Html5Qrcode.getCameras()
      .then((devices) => {
        if (!active) return
        setCameras(devices.map((device) => ({ id: device.id, label: device.label || `Camera ${device.id}` })))
      })
      .catch(() => undefined)
    return () => {
      active = false
      mountedRef.current = false
      const scanner = scannerRef.current
      if (scanner) {
        void scanner.stop().then(() => scanner.clear()).catch(() => undefined)
        scannerRef.current = null
      }
    }
  }, [])

  // Replay queued audit counts whenever connectivity returns.
  useEffect(() => {
    const replay = async () => {
      if (!navigator.onLine || replayingRef.current) return
      const queue = readOfflineCounts()
      if (queue.length === 0) return
      replayingRef.current = true
      for (const item of queue) {
        try {
          await countMutation.mutateAsync({
            campaignId: item.campaignId,
            data: { assetTag: item.assetTag, status: item.status, notes: item.notes }
          })
          removeCount(item.id)
          setQueuedCount((current) => Math.max(0, current - 1))
        } catch (error) {
          // A permanent 4xx will never succeed on retry: drop it so the queue
          // does not stall. Network/5xx failures keep the item for later.
          const status = (error as { status?: number })?.status
          if (status !== undefined && status >= 400 && status < 500) {
            removeCount(item.id)
            setQueuedCount((current) => Math.max(0, current - 1))
            continue
          }
          break
        }
      }
      replayingRef.current = false
    }

    void replay()
    const onOnline = () => { void replay() }
    window.addEventListener('online', onOnline)
    return () => window.removeEventListener('online', onOnline)
  }, [countMutation])

  const stopScanner = async () => {
    const scanner = scannerRef.current
    scannerRef.current = null
    if (scanner) {
      try {
        await scanner.stop()
        scanner.clear()
      } catch {
        // Camera may already be released (e.g. browser revoked permission).
      }
    }
    if (mountedRef.current) setScanning(false)
  }

  const startScanner = async () => {
    if (scannerRef.current) return
    setCameraError('')
    lastScannedRef.current = null

    try {
      const scanner = new Html5Qrcode(READER_ID, {
        verbose: false,
        formatsToSupport: [
          Html5QrcodeSupportedFormats.QR_CODE,
          Html5QrcodeSupportedFormats.CODE_128,
          Html5QrcodeSupportedFormats.EAN_13,
          Html5QrcodeSupportedFormats.CODE_39,
          Html5QrcodeSupportedFormats.UPC_A
        ]
      })
      scannerRef.current = scanner

      await scanner.start(
        cameraId ? { deviceId: { exact: cameraId } } : { facingMode: 'environment' },
        { fps: 10, qrbox: { width: 260, height: 260 }, aspectRatio: 1.2 },
        (decodedText) => {
          if (lastScannedRef.current === decodedText) return
          lastScannedRef.current = decodedText
          setManualTag('')
          setTag(decodedText.trim().toUpperCase())
          void stopScanner()
        },
        () => undefined
      )

      // If the user navigated away while start() was pending, release the camera.
      if (!mountedRef.current) {
        await scanner.stop().catch(() => undefined)
        scanner.clear()
        scannerRef.current = null
        return
      }

      setScanning(true)
    } catch (err) {
      scannerRef.current = null
      if (mountedRef.current) {
        setScanning(false)
        setCameraError(
          err instanceof Error
            ? `Could not start the camera: ${err.message}. Check camera permission, or enter the asset tag manually.`
            : 'Could not start the camera. Please enter the asset tag manually.'
        )
      }
    }
  }

  const handleManualLookup = (event: FormEvent) => {
    event.preventDefault()
    const value = manualTag.trim()
    if (!value) return
    lastScannedRef.current = value.toUpperCase()
    setTag(value.toUpperCase())
    void stopScanner()
  }

  const reset = () => {
    setTag(null)
    setManualTag('')
    setCountNotes('')
    setCountStatus('Found')
    setCameraError('')
    lastScannedRef.current = null
  }

  const submitCount = async (event: FormEvent) => {
    event.preventDefault()
    if (!tag || !campaignId) return
    if (!navigator.onLine) {
      enqueueCount({ campaignId, assetTag: tag, status: countStatus, notes: countNotes.trim() || null })
      setQueuedCount((current) => current + 1)
      reset()
      return
    }
    await countMutation.mutateAsync({
      campaignId,
      data: { assetTag: tag, status: countStatus, notes: countNotes.trim() || null }
    })
    reset()
  }

  const notFound = isError && error instanceof ApiError && error.status === 404

  return (
    <div className="space-y-6">
      <div>
        <div className="flex flex-wrap items-center gap-3">
          <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">
            {campaignId ? `${t('nav.campaigns')} · ${t('scanner.count')}` : t('pages.scan.title')}
          </h1>
          {campaign && (
            <span className="rounded-full bg-brand-50 dark:bg-brand-900/40 px-2.5 py-0.5 text-xs font-medium text-brand-700 dark:bg-brand-900/40 dark:text-brand-200">{campaign.name}</span>
          )}
        </div>
        <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">
          {campaignId ? 'Scan or enter a tag to record it in this audit campaign.' : t('pages.scan.subtitle')}
        </p>
      </div>

      {queuedCount > 0 && (
        <div className="flex items-center gap-2 rounded-lg border border-amber-200 bg-amber-50 dark:bg-amber-900/20 px-4 py-3 text-sm text-amber-800 dark:border-amber-900/40 dark:bg-amber-900/20 dark:text-amber-300">
          <WifiOff className="h-4 w-4" />
          {queuedCount} count{queuedCount === 1 ? '' : 's'} {t('scanner.offlineQueued')} — they will sync when you reconnect.
        </div>
      )}

      <div className="grid gap-5 lg:grid-cols-2">
        <div className="space-y-4">
          <div className="card overflow-hidden">
            <div className="relative min-h-[300px] bg-slate-900 sm:min-h-[360px]">
              <div id={READER_ID} className="h-full w-full min-h-[300px] sm:min-h-[360px]" />

              {!scanning && (
                <div className="absolute inset-0 flex flex-col items-center justify-center gap-4 px-6 text-center text-white">
                  <div className="flex h-16 w-16 items-center justify-center rounded-2xl bg-white/10">
                    <Camera className="h-8 w-8" />
                  </div>
                  <div>
                    <p className="font-semibold">{t('scanner.ready')}</p>
                    <p className="mt-1 text-sm text-slate-300">QR, Code 128, EAN-13, Code 39 and UPC-A are supported.</p>
                  </div>
                  <button type="button" className="btn-primary" onClick={() => void startScanner()}>
                    <Camera className="h-4 w-4" /> {t('scanner.start')}
                  </button>
                </div>
              )}
            </div>

            {cameras.length > 1 && (
              <div className="border-t border-slate-200 dark:border-slate-700 px-4 py-3 dark:border-slate-700">
                <label className="label-field" htmlFor="camera-select">Camera</label>
                <select id="camera-select" className="input-field text-xs" value={cameraId} onChange={(event) => setCameraId(event.target.value)} disabled={scanning}>
                  <option value="">Default (rear camera)</option>
                  {cameras.map((camera) => <option key={camera.id} value={camera.id}>{camera.label}</option>)}
                </select>
              </div>
            )}

            {scanning && (
              <div className="flex items-center justify-between gap-3 border-t border-slate-200 dark:border-slate-700 px-4 py-3 dark:border-slate-700">
                <p className="flex items-center gap-2 text-sm font-medium text-emerald-600 dark:text-emerald-400">
                  <span className="h-2 w-2 animate-pulse rounded-full bg-emerald-500" />
                  Camera active — scanning…
                </p>
                <button type="button" className="btn-secondary py-2 text-xs" onClick={() => void stopScanner()}>
                  <CameraOff className="h-3.5 w-3.5" /> {t('scanner.stop')}
                </button>
              </div>
            )}
          </div>

          {cameraError && (
            <div className="rounded-lg border border-amber-200 bg-amber-50 dark:bg-amber-900/20 px-4 py-3 text-sm text-amber-800 dark:border-amber-900/40 dark:bg-amber-900/20 dark:text-amber-300" role="alert">
              {cameraError}
            </div>
          )}

          <div className="card p-4">
            <form onSubmit={handleManualLookup} className="space-y-3">
              <label className="label-field flex items-center gap-2" htmlFor="manual-tag">
                <Keyboard className="h-4 w-4 text-slate-400" />
                {t('scanner.manualTag')}
              </label>
              <div className="flex gap-2">
                <input
                  id="manual-tag"
                  className="input-field font-mono uppercase"
                  placeholder="ATBD-LAP-2026-000001"
                  value={manualTag}
                  onChange={(event) => setManualTag(event.target.value)}
                />
                <button type="submit" className="btn-primary shrink-0" disabled={!manualTag.trim()}>
                  <Search className="h-4 w-4" />
                  <span className="hidden sm:inline">{t('scanner.lookUp')}</span>
                </button>
              </div>
            </form>
          </div>
        </div>

        <div>
          {!tag && (
            <div className="card flex min-h-[300px] flex-col items-center justify-center gap-3 p-6 text-center">
              <PackageSearch className="h-12 w-12 text-slate-300" />
              <p className="font-semibold text-slate-700 dark:text-slate-200">No asset scanned yet</p>
              <p className="max-w-xs text-sm text-slate-500 dark:text-slate-400">
                Scanned asset details and quick actions will appear here.
              </p>
            </div>
          )}

          {tag && isLoading && (
            <div className="card flex min-h-[300px] items-center justify-center">
              <div className="text-center">
                <div className="mx-auto h-9 w-9 animate-spin rounded-full border-4 border-brand-100 border-t-brand-600" />
                <p className="mt-3 text-sm text-slate-500 dark:text-slate-400">Looking up {tag}…</p>
              </div>
            </div>
          )}

          {tag && notFound && (
            <div className="card flex min-h-[300px] flex-col items-center justify-center gap-3 p-6 text-center">
              <PackageSearch className="h-12 w-12 text-red-300" />
              <p className="font-semibold text-slate-800 dark:text-slate-100">{t('scanner.notFound')}</p>
              <p className="max-w-xs text-sm text-slate-500 dark:text-slate-400">
                No asset matches tag <span className="font-mono text-brand-700 dark:text-brand-300">{tag}</span>.
              </p>
              <button type="button" className="btn-secondary mt-2" onClick={reset}>
                <RotateCcw className="h-4 w-4" /> Try another tag
              </button>
            </div>
          )}

          {tag && isError && !notFound && (
            <div className="card flex min-h-[300px] flex-col items-center justify-center gap-3 p-6 text-center">
              <p className="font-semibold text-slate-800 dark:text-slate-100">Lookup failed</p>
              <button type="button" className="btn-secondary" onClick={() => void refetch()}>{t('common.retry')}</button>
            </div>
          )}

          {asset && (
            <div className="card overflow-hidden">
              <div className="flex items-start justify-between gap-3 border-b border-slate-200 dark:border-slate-700 p-5 dark:border-slate-700">
                <div>
                  <div className="flex flex-wrap items-center gap-2">
                    <h2 className="text-lg font-bold text-slate-900 dark:text-slate-100">{asset.name}</h2>
                    <AssetStatusBadge status={asset.status} />
                  </div>
                  <p className="mt-1 font-mono text-sm text-brand-700 dark:text-brand-300">{asset.assetTag}</p>
                </div>
                {asset.qrCodeBase64 && (
                  <QRCodeImage base64={asset.qrCodeBase64} tag={asset.assetTag} className="h-20 w-20" />
                )}
              </div>

              <dl className="grid grid-cols-2 gap-4 p-5 text-sm">
                <div>
                  <dt className="text-xs text-slate-500 dark:text-slate-400">Category</dt>
                  <dd className="mt-0.5 font-medium text-slate-800 dark:text-slate-100">{asset.category}</dd>
                </div>
                <div>
                  <dt className="text-xs text-slate-500 dark:text-slate-400">Serial number</dt>
                  <dd className="mt-0.5 font-medium text-slate-800 dark:text-slate-100">{asset.serialNumber ?? '—'}</dd>
                </div>
                <div>
                  <dt className="text-xs text-slate-500 dark:text-slate-400">Assigned to</dt>
                  <dd className="mt-0.5 font-medium text-slate-800 dark:text-slate-100">{asset.currentAssigneeName ?? '—'}</dd>
                </div>
                <div>
                  <dt className="text-xs text-slate-500 dark:text-slate-400">Warranty</dt>
                  <dd className="mt-0.5 font-medium text-slate-800 dark:text-slate-100">{formatDate(asset.warrantyExpiryDate)}</dd>
                </div>
              </dl>

              {campaignId ? (
                <form onSubmit={(event) => void submitCount(event)} className="space-y-4 border-t border-slate-200 dark:border-slate-700 p-5 dark:border-slate-700">
                  <div>
                    <label className="label-field" htmlFor="scan-count-status">Audit status</label>
                    <select id="scan-count-status" className="input-field" value={countStatus} onChange={(event) => setCountStatus(event.target.value as AuditItemStatus)}>
                      {AUDIT_ITEM_STATUSES.map((item) => <option key={item} value={item}>{item}</option>)}
                    </select>
                  </div>
                  <div>
                    <label className="label-field" htmlFor="scan-count-notes">{t('common.notes')}</label>
                    <textarea id="scan-count-notes" className="input-field min-h-20 resize-y" value={countNotes} onChange={(event) => setCountNotes(event.target.value)} />
                  </div>
                  <div className="flex flex-wrap gap-2">
                    <button type="submit" className="btn-primary flex-1" disabled={countMutation.isPending}>
                      <ClipboardCheck className="h-4 w-4" /> {t('scanner.count')}
                    </button>
                    <button type="button" className="btn-secondary" onClick={reset}>Scan another</button>
                  </div>
                </form>
              ) : (
                <div className="flex flex-col gap-2 border-t border-slate-200 dark:border-slate-700 p-5 dark:border-slate-700 sm:flex-row">
                  {asset.status === 'Available' && (
                    <button type="button" className="btn-primary flex-1" onClick={() => setAssignOpen(true)}>
                      <UserPlus className="h-4 w-4" /> {t('asset.assign')}
                    </button>
                  )}
                  {asset.status === 'Assigned' && (
                    <button type="button" className="btn-primary flex-1" onClick={() => setReturnOpen(true)}>
                      <RotateCcw className="h-4 w-4" /> {t('asset.return')}
                    </button>
                  )}
                  {(asset.status === 'UnderMaintenance' || asset.status === 'Retired' || asset.status === 'Disposed') && (
                    <p className="flex-1 rounded-lg bg-slate-100 dark:bg-slate-700 px-3 py-2.5 text-sm text-slate-600 dark:bg-slate-800 dark:text-slate-300">
                      Asset is {asset.status.toLowerCase()}.
                    </p>
                  )}
                  <button type="button" className="btn-secondary" onClick={reset}>Scan another</button>
                </div>
              )}
            </div>
          )}
        </div>
      </div>

      <AssignAssetModal
        open={assignOpen}
        onClose={() => setAssignOpen(false)}
        asset={asset ?? undefined}
        tag={tag}
        loading={assignMutation.isPending}
        onSubmit={async (employeeId, conditionNotes, dueDate, signatureDataUrl) => {
          if (!asset) return
          await assignMutation.mutateAsync({
            assetId: asset.id,
            assignedToUserId: employeeId,
            conditionNotes: conditionNotes || null,
            dueDate: dueDate || null,
            signatureDataUrl: signatureDataUrl || null
          })
          setAssignOpen(false)
        }}
      />

      <Modal
        open={returnOpen}
        onClose={() => setReturnOpen(false)}
        title="Return asset"
        description={asset ? `${asset.name} · ${asset.assetTag}` : undefined}
      >
        <form
          onSubmit={async (event) => {
            event.preventDefault()
            if (!asset) return
            await returnMutation.mutateAsync({
              assetId: asset.id,
              conditionNotes: returnNotes.trim() || null
            })
            setReturnOpen(false)
            setReturnNotes('')
          }}
          className="space-y-4"
        >
          <div>
            <label className="label-field" htmlFor="return-notes">Condition notes (optional)</label>
            <textarea
              id="return-notes"
              className="input-field min-h-24 resize-y"
              value={returnNotes}
              onChange={(event) => setReturnNotes(event.target.value)}
              placeholder="e.g. Minor scratch on lid"
              maxLength={1000}
            />
          </div>
          <div className="flex flex-col-reverse gap-3 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => setReturnOpen(false)} disabled={returnMutation.isPending}>
              {t('common.cancel')}
            </button>
            <button type="submit" className="btn-primary" disabled={returnMutation.isPending}>
              {returnMutation.isPending ? 'Returning…' : 'Confirm return'}
            </button>
          </div>
        </form>
      </Modal>
    </div>
  )
}
