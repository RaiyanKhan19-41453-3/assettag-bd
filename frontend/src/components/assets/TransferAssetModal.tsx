import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { Modal } from '../common/Modal'
import { ErrorState } from '../common/ErrorState'
import { LoadingSpinner } from '../common/LoadingSpinner'
import { SignaturePad } from '../common/SignaturePad'
import { useUsers } from '../../hooks/useUsers'
import type { TransferAssetRequest } from '../../types'

interface TransferAssetModalProps {
  open: boolean
  onClose: () => void
  assetName?: string
  assetTag?: string
  loading?: boolean
  onSubmit: (data: TransferAssetRequest) => Promise<void>
}

export function TransferAssetModal({
  open,
  onClose,
  assetName,
  assetTag,
  loading = false,
  onSubmit
}: TransferAssetModalProps) {
  const [toUserId, setToUserId] = useState('')
  const [conditionNotes, setConditionNotes] = useState('')
  const [dueDate, setDueDate] = useState('')
  const [signature, setSignature] = useState<string | null>(null)
  const { data: employees, isLoading, isError, refetch } = useUsers('Employee')

  useEffect(() => {
    if (open) {
      setToUserId(''); setConditionNotes(''); setDueDate(''); setSignature(null)
    }
  }, [open])

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault()
    if (!toUserId) return
    await onSubmit({
      toUserId,
      conditionNotes: conditionNotes.trim() || null,
      dueDate: dueDate || null,
      signatureDataUrl: signature
    })
  }

  return (
    <Modal
      open={open}
      onClose={onClose}
      title="Transfer asset"
      description={`${assetName ?? ''}${assetTag ? ` · ${assetTag}` : ''}`.trim() || 'Choose the new custodian.'}
      size="lg"
    >
      {isLoading ? (
        <div className="py-8"><LoadingSpinner label="Loading employees…" /></div>
      ) : isError ? (
        <ErrorState message="Could not load employees." onRetry={() => void refetch()} />
      ) : (
        <form onSubmit={(event) => void handleSubmit(event)} className="space-y-4">
          <div>
            <label className="label-field" htmlFor="transfer-user">New custodian *</label>
            <select id="transfer-user" className="input-field" value={toUserId} onChange={(event) => setToUserId(event.target.value)} required autoFocus>
              <option value="">Select an employee…</option>
              {employees?.map((employee) => (
                <option key={employee.id} value={employee.id}>
                  {employee.fullName}{employee.department ? ` · ${employee.department}` : ''}
                </option>
              ))}
            </select>
          </div>
          <div>
            <label className="label-field" htmlFor="transfer-due">Due date (optional)</label>
            <input id="transfer-due" type="date" className="input-field" value={dueDate} onChange={(event) => setDueDate(event.target.value)} />
          </div>
          <div>
            <label className="label-field" htmlFor="transfer-notes">Condition notes</label>
            <textarea id="transfer-notes" className="input-field min-h-20 resize-y" value={conditionNotes} onChange={(event) => setConditionNotes(event.target.value)} maxLength={1000} />
          </div>
          <SignaturePad value={signature} onChange={setSignature} label="Handover signature (optional)" />
          <div className="flex flex-col-reverse gap-3 pt-2 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={onClose} disabled={loading}>Cancel</button>
            <button type="submit" className="btn-primary" disabled={loading || !toUserId}>{loading ? 'Transferring…' : 'Transfer asset'}</button>
          </div>
        </form>
      )}
    </Modal>
  )
}
