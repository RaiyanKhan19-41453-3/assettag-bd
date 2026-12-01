import { useMemo, useRef, useState } from 'react'
import type { ChangeEvent, FormEvent } from 'react'
import { Camera, CheckCircle2, ClipboardList, Printer, RotateCcw, ScanLine, X } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { ConfirmDialog } from '../components/common/ConfirmDialog'
import { EmptyState } from '../components/common/EmptyState'
import { ErrorState } from '../components/common/ErrorState'
import { LoadingSpinner } from '../components/common/LoadingSpinner'
import { Modal } from '../components/common/Modal'
import { useKioskCheckout, useKioskReturn, useKioskTransactions } from '../hooks/useKiosk'
import { useUsers } from '../hooks/useUsers'
import { formatDateTime } from '../utils/format'
import { sanitizePrintableHtml } from '../utils/sanitizeHtml'
import type { KioskCheckoutResult, KioskTransaction } from '../types'

// Keep photo proof well below the backend's 4M-character data-url column limit.
const MAX_PHOTO_BASE64_CHARS = Math.round(1.5 * 1024 * 1024)
const ALLOWED_PHOTO_TYPES = new Set([
  'image/png', 'image/jpeg', 'image/jpg', 'image/gif',
  'image/webp', 'image/bmp', 'image/avif'
])
const PHOTO_ACCEPT = [...ALLOWED_PHOTO_TYPES].join(',')

export function KioskPage() {
  const { t } = useTranslation()
  const { data: users } = useUsers('Employee', true)
  const { data: transactions, isLoading, isError, refetch } = useKioskTransactions()
  const checkout = useKioskCheckout()
  const returnMutation = useKioskReturn()
  const photoInputRef = useRef<HTMLInputElement>(null)

  const [assetTag, setAssetTag] = useState('')
  const [userId, setUserId] = useState('')
  const [employeeSearch, setEmployeeSearch] = useState('')
  const [photoDataUrl, setPhotoDataUrl] = useState<string | null>(null)
  const [photoError, setPhotoError] = useState('')
  const [notes, setNotes] = useState('')
  const [receipt, setReceipt] = useState<KioskCheckoutResult | null>(null)
  const [returnTarget, setReturnTarget] = useState<KioskTransaction | null>(null)

  const safeReceiptHtml = useMemo(() => sanitizePrintableHtml(receipt?.printableHtml), [receipt])

  const activeUsers = (users ?? []).filter((user) => user.isActive !== false)
  const userPool = activeUsers.length > 0 ? activeUsers : (users ?? [])
  const employees = userPool.filter((user) => {
    const term = employeeSearch.trim().toLowerCase()
    return !term || user.fullName.toLowerCase().includes(term) || user.email.toLowerCase().includes(term)
  })

  const handlePhoto = (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0]
    event.target.value = ''
    if (!file) return
    if (!ALLOWED_PHOTO_TYPES.has(file.type.toLowerCase())) {
      setPhotoDataUrl(null)
      setPhotoError(t('kiosk.photoInvalidType'))
      return
    }
    const reader = new FileReader()
    reader.onload = () => {
      const dataUrl = typeof reader.result === 'string' ? reader.result : ''
      if (dataUrl.length > MAX_PHOTO_BASE64_CHARS) {
        setPhotoDataUrl(null)
        setPhotoError(t('kiosk.photoTooLarge'))
        return
      }
      setPhotoError('')
      setPhotoDataUrl(dataUrl || null)
    }
    reader.readAsDataURL(file)
  }

  const clearPhoto = () => {
    setPhotoDataUrl(null)
    setPhotoError('')
    if (photoInputRef.current) photoInputRef.current.value = ''
  }

  const handleCheckout = async (event: FormEvent) => {
    event.preventDefault()
    const tag = assetTag.trim()
    if (!tag || !userId || photoError) return
    try {
      const result = await checkout.mutateAsync({
        assetTag: tag,
        userId,
        photoDataUrl,
        notes: notes.trim() || null
      })
      setReceipt(result)
      setAssetTag('')
      setPhotoDataUrl(null)
      setNotes('')
    } catch {
      // The mutation hook surfaces API errors as a toast.
    }
  }

  const confirmReturn = async () => {
    if (!returnTarget) return
    try {
      await returnMutation.mutateAsync(returnTarget.id)
      setReturnTarget(null)
    } catch {
      // The mutation hook surfaces API errors as a toast.
    }
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t('pages.kiosk.title')}</h1>
        <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('pages.kiosk.subtitle')}</p>
      </div>

      <div className="grid gap-6 lg:grid-cols-5">
        <section className="card p-5 sm:p-6 lg:col-span-3">
          <div className="mb-5 flex items-center gap-2">
            <ScanLine className="h-5 w-5 text-brand-600 dark:text-brand-300" />
            <h2 className="text-lg font-bold text-slate-900 dark:text-slate-100">{t('kiosk.checkoutTitle')}</h2>
          </div>
          <form onSubmit={(event) => void handleCheckout(event)} className="space-y-5">
            <div>
              <label className="label-field text-base" htmlFor="kiosk-tag">{t('kiosk.assetTag')} *</label>
              <input
                id="kiosk-tag"
                className="input-field py-4 text-2xl font-mono tracking-wide"
                placeholder="AST-000123"
                value={assetTag}
                onChange={(event) => setAssetTag(event.target.value)}
                autoComplete="off"
                required
              />
              <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">{t('kiosk.assetTagHint')}</p>
            </div>

            <div>
              <label className="label-field text-base" htmlFor="kiosk-employee-search">{t('kiosk.employee')} *</label>
              <input
                id="kiosk-employee-search"
                className="input-field py-3"
                placeholder={t('kiosk.searchEmployee')}
                value={employeeSearch}
                onChange={(event) => setEmployeeSearch(event.target.value)}
              />
              <select
                className="input-field mt-2 py-3.5"
                value={userId}
                onChange={(event) => setUserId(event.target.value)}
                aria-label={t('kiosk.employee')}
                required
              >
                <option value="">{t('kiosk.selectEmployee')}</option>
                {employees.map((user) => (
                  <option key={user.id} value={user.id}>{user.fullName} · {user.email}</option>
                ))}
              </select>
            </div>

            <div>
              <span className="label-field text-base">{t('kiosk.photo')} <span className="font-normal text-slate-400">({t('common.optional')})</span></span>
              <input
                ref={photoInputRef}
                type="file"
                accept={PHOTO_ACCEPT}
                capture="environment"
                className="hidden"
                onChange={handlePhoto}
                aria-label={t('kiosk.choosePhoto')}
              />
              <div className="flex flex-wrap items-center gap-3">
                <button type="button" className="btn-secondary py-3" onClick={() => photoInputRef.current?.click()}>
                  <Camera className="h-5 w-5" /> {t('kiosk.choosePhoto')}
                </button>
                {photoDataUrl && (
                  <>
                    <img src={photoDataUrl} alt={t('kiosk.photo')} className="h-20 w-20 rounded-lg border border-slate-200 object-cover dark:border-slate-600" />
                    <button type="button" className="inline-flex items-center gap-1 text-sm font-medium text-red-600 hover:underline" onClick={clearPhoto}>
                      <X className="h-4 w-4" /> {t('kiosk.removePhoto')}
                    </button>
                  </>
                )}
              </div>
              {photoError && <p role="alert" className="mt-2 text-sm text-red-600 dark:text-red-400">{photoError}</p>}
            </div>

            <div>
              <label className="label-field text-base" htmlFor="kiosk-notes">{t('common.notes')} <span className="font-normal text-slate-400">({t('common.optional')})</span></label>
              <textarea
                id="kiosk-notes"
                className="input-field min-h-24"
                value={notes}
                onChange={(event) => setNotes(event.target.value)}
                placeholder={t('kiosk.notesPlaceholder')}
              />
            </div>

            <button
              type="submit"
              className="btn-primary w-full py-4 text-lg"
              disabled={checkout.isPending || !assetTag.trim() || !userId || Boolean(photoError)}
            >
              <CheckCircle2 className="h-6 w-6" />
              {checkout.isPending ? t('kiosk.checkingOut') : t('kiosk.checkout')}
            </button>
          </form>
        </section>

        <section className="card overflow-hidden lg:col-span-2">
          <div className="flex items-center gap-2 border-b border-slate-200 px-5 py-4 dark:border-slate-700">
            <ClipboardList className="h-4 w-4 text-slate-400" />
            <h2 className="text-base font-bold text-slate-900 dark:text-slate-100">{t('kiosk.transactions')}</h2>
          </div>
          {isLoading ? (
            <div className="flex min-h-40 items-center justify-center"><LoadingSpinner label={t('common.loading')} /></div>
          ) : isError ? (
            <div className="p-4"><ErrorState onRetry={() => void refetch()} /></div>
          ) : !transactions?.length ? (
            <EmptyState title={t('kiosk.noTransactions')} description={t('kiosk.transactionsHint')} />
          ) : (
            <div className="divide-y divide-slate-100 dark:divide-slate-700">
              {transactions.map((transaction) => {
                const returned = Boolean(transaction.returnedAt)
                return (
                  <div key={transaction.id} className="p-4">
                    <div className="flex items-start justify-between gap-3">
                      <div>
                        <p className="font-mono text-sm font-bold text-brand-700 dark:text-brand-300">{transaction.assetTag}</p>
                        <p className="mt-0.5 text-sm text-slate-700 dark:text-slate-200">{transaction.assetName ?? '—'}</p>
                        <p className="mt-0.5 text-xs text-slate-500 dark:text-slate-400">{transaction.userName}</p>
                      </div>
                      <span className={`shrink-0 rounded-full px-2.5 py-0.5 text-xs font-medium ${
                        returned
                          ? 'bg-slate-100 text-slate-600 dark:bg-slate-700 dark:text-slate-300'
                          : 'bg-emerald-50 text-emerald-700 dark:bg-emerald-900/30 dark:text-emerald-300'
                      }`}>
                        {returned ? t('kiosk.returned') : t('kiosk.checkedOut')}
                      </span>
                    </div>
                    <p className="mt-2 text-xs text-slate-500 dark:text-slate-400">
                      {t('kiosk.checkedOut')}: {formatDateTime(transaction.checkedOutAt)}
                      {transaction.returnedAt ? ` · ${t('kiosk.returned')}: ${formatDateTime(transaction.returnedAt)}` : ''}
                    </p>
                    {transaction.photoDataUrl && (
                      <img src={transaction.photoDataUrl} alt={t('kiosk.photo')} className="mt-2 h-16 w-16 rounded border border-slate-200 object-cover dark:border-slate-600" />
                    )}
                    {!returned && (
                      <button
                        type="button"
                        className="btn-secondary mt-3 w-full py-2.5"
                        onClick={() => setReturnTarget(transaction)}
                      >
                        <RotateCcw className="h-4 w-4" /> {t('kiosk.return')}
                      </button>
                    )}
                  </div>
                )
              })}
            </div>
          )}
        </section>
      </div>

      <Modal
        open={Boolean(receipt)}
        onClose={() => setReceipt(null)}
        title={t('kiosk.receiptTitle')}
        description={t('kiosk.receiptSubtitle')}
        size="lg"
      >
        {receipt && (
          <div className="space-y-4">
            <div id="kiosk-receipt" className="rounded-lg border border-slate-200 bg-white p-5 text-slate-900">
              <h3 className="text-lg font-bold">{receipt.assetName}</h3>
              <dl className="mt-3 grid gap-2 text-sm sm:grid-cols-2">
                <div><dt className="text-slate-500">{t('kiosk.assetTag')}</dt><dd className="font-mono font-semibold">{receipt.assetTag}</dd></div>
                <div><dt className="text-slate-500">{t('kiosk.employee')}</dt><dd className="font-semibold">{receipt.userName}</dd></div>
                <div><dt className="text-slate-500">{t('kiosk.transaction')}</dt><dd className="font-mono text-xs">{receipt.transactionId}</dd></div>
                <div><dt className="text-slate-500">{t('kiosk.checkedOut')}</dt><dd>{formatDateTime(receipt.checkedOutAt)}</dd></div>
              </dl>
              {safeReceiptHtml && (
                <div className="receipt-printable mt-4 border-t border-slate-200 pt-4 text-sm" dangerouslySetInnerHTML={{ __html: safeReceiptHtml }} />
              )}
            </div>
            <div className="no-print flex flex-col-reverse gap-3 sm:flex-row sm:justify-end">
              <button type="button" className="btn-secondary" onClick={() => setReceipt(null)}>{t('common.close')}</button>
              <button type="button" className="btn-primary" onClick={() => window.print()}><Printer className="h-4 w-4" /> {t('kiosk.printReceipt')}</button>
            </div>
          </div>
        )}
      </Modal>

      <ConfirmDialog
        open={Boolean(returnTarget)}
        title={t('kiosk.returnTitle')}
        message={`${returnTarget?.assetTag ?? ''} · ${t('kiosk.returnConfirm')}`}
        confirmLabel={t('kiosk.return')}
        loading={returnMutation.isPending}
        onConfirm={() => void confirmReturn()}
        onClose={() => setReturnTarget(null)}
      />
    </div>
  )
}
