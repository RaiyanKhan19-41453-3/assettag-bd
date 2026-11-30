import { useRef } from 'react'
import { Download, FileText, Image, Trash2, UploadCloud } from 'lucide-react'
import { EmptyState } from '../common/EmptyState'
import { ErrorState } from '../common/ErrorState'
import { LoadingSpinner } from '../common/LoadingSpinner'
import {
  useAssetFiles,
  useDeleteAssetFile,
  useUploadAssetFile
} from '../../hooks/useAssets'
import { assetsService } from '../../services/assets.service'
import type { AssetFile } from '../../types'

export function AssetFilesGallery({ assetId, canManage }: { assetId: string; canManage: boolean }) {
  const inputRef = useRef<HTMLInputElement>(null)
  const { data: files, isLoading, isError, refetch } = useAssetFiles(assetId)
  const upload = useUploadAssetFile(assetId)
  const remove = useDeleteAssetFile(assetId)

  const handleUpload = (file: File | undefined) => {
    if (!file) return
    const kind = file.type.startsWith('image/') ? 'Photo' : 'Document'
    void upload.mutateAsync({ file, kind }).finally(() => {
      if (inputRef.current) inputRef.current.value = ''
    })
  }

  return (
    <div className="card overflow-hidden">
      <div className="flex flex-wrap items-center justify-between gap-2 border-b border-slate-200 dark:border-slate-700 px-5 py-4 dark:border-slate-700">
        <h2 className="text-base font-bold text-slate-900 dark:text-slate-100">Photos & documents</h2>
        {canManage && (
          <button type="button" className="btn-secondary px-3 py-1.5 text-xs" onClick={() => inputRef.current?.click()} disabled={upload.isPending}>
            <UploadCloud className="h-3.5 w-3.5" /> Upload
          </button>
        )}
        <input
          ref={inputRef}
          type="file"
          className="hidden"
          accept="image/*,application/pdf,.doc,.docx,.xls,.xlsx,.txt"
          onChange={(event) => handleUpload(event.target.files?.[0])}
          aria-label="Upload asset file"
        />
      </div>

      {isLoading ? (
        <div className="py-8"><LoadingSpinner label="Loading files…" /></div>
      ) : isError ? (
        <div className="p-4"><ErrorState onRetry={() => void refetch()} /></div>
      ) : !files?.length ? (
        <EmptyState title="No files yet" description="Upload photos and documents of any size — they are scanned and stored in MinIO." />
      ) : (
        <ul className="divide-y divide-slate-100 dark:divide-slate-700">
          {files.map((file: AssetFile) => (
            <li key={file.id} className="flex items-center gap-3 px-5 py-3.5">
              <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-slate-100 dark:bg-slate-700 text-slate-500 dark:bg-slate-700 dark:text-slate-300">
                {file.contentType?.startsWith('image/') || file.kind === 'Photo' ? <Image className="h-4 w-4" /> : <FileText className="h-4 w-4" />}
              </div>
              <div className="min-w-0 flex-1">
                <p className="truncate text-sm font-medium text-slate-800 dark:text-slate-100">{file.fileName}</p>
                <p className="text-xs text-slate-500 dark:text-slate-400">
                  {file.kind ?? 'Document'} · {file.sizeBytes ? `${Math.ceil(file.sizeBytes / 1024)} KB` : '—'}
                </p>
              </div>
              <button type="button" className="rounded-lg p-2 text-slate-500 dark:text-slate-400 hover:bg-slate-100 dark:bg-slate-700 hover:text-brand-600 dark:hover:bg-slate-700" onClick={() => file.url ? window.open(file.url, '_blank', 'noopener,noreferrer') : void assetsService.downloadFile(assetId, file.id)} aria-label={`Download ${file.fileName}`}>
                <Download className="h-4 w-4" />
              </button>
              {canManage && (
                <button type="button" className="rounded-lg p-2 text-slate-500 dark:text-slate-400 hover:bg-red-50 dark:bg-red-900/20 hover:text-red-600 dark:hover:bg-red-900/30" onClick={() => void remove.mutateAsync(file.id)} aria-label={`Delete ${file.fileName}`}>
                  <Trash2 className="h-4 w-4" />
                </button>
              )}
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
