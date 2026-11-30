import { useState } from 'react'
import type { FormEvent } from 'react'
import { Modal } from '../common/Modal'

interface DisposeAssetModalProps {
  open: boolean
  onClose: () => void
  assetName?: string
  loading?: boolean
  onSubmit: (reason: string, disposedAt: string | null) => Promise<void>
}

export function DisposeAssetModal({ open, onClose, assetName, loading = false, onSubmit }: DisposeAssetModalProps) {
  const [reason, setReason] = useState('')
  const [disposedAt, setDisposedAt] = useState('')

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault()
    if (!reason.trim()) return
    await onSubmit(reason.trim(), disposedAt || null)
    setReason(''); setDisposedAt('')
  }

  return (
    <Modal open={open} onClose={onClose} title="Dispose asset" description={assetName}>
      <form onSubmit={(event) => void handleSubmit(event)} className="space-y-4">
        <div>
          <label className="label-field" htmlFor="dispose-reason">Reason *</label>
          <textarea id="dispose-reason" className="input-field min-h-24 resize-y" value={reason} onChange={(event) => setReason(event.target.value)} placeholder="e.g. End of useful life" required autoFocus />
        </div>
        <div>
          <label className="label-field" htmlFor="dispose-date">Disposal date</label>
          <input id="dispose-date" type="date" className="input-field" value={disposedAt} onChange={(event) => setDisposedAt(event.target.value)} />
        </div>
        <p className="rounded-lg bg-amber-50 dark:bg-amber-900/20 px-3 py-2 text-xs text-amber-700 dark:bg-amber-900/20 dark:text-amber-300">
          Disposed assets can no longer be assigned or returned.
        </p>
        <div className="flex flex-col-reverse gap-3 pt-2 sm:flex-row sm:justify-end">
          <button type="button" className="btn-secondary" onClick={onClose} disabled={loading}>Cancel</button>
          <button type="submit" className="btn-danger" disabled={loading || !reason.trim()}>{loading ? 'Disposing…' : 'Dispose asset'}</button>
        </div>
      </form>
    </Modal>
  )
}
