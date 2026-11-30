import { useTranslation } from 'react-i18next'

interface PaginationProps {
  pageNumber: number
  totalPages: number
  onChange: (page: number) => void
  totalCount?: number
  pageSize?: number
}

/** Shared pager for every paged list in the app. */
export function Pagination({ pageNumber, totalPages, onChange, totalCount, pageSize }: PaginationProps) {
  const { t } = useTranslation()

  if (totalPages <= 1) return null

  const rangeStart = pageSize ? (pageNumber - 1) * pageSize + 1 : undefined

  return (
    <div className="flex flex-wrap items-center justify-between gap-3 border-t border-slate-200 dark:border-slate-700 px-5 py-3 text-xs text-slate-500 dark:border-slate-700 dark:text-slate-400">
      <span>
        {t('common.page')} {pageNumber} / {totalPages}
        {totalCount !== undefined && ` · ${totalCount}`}
        {rangeStart !== undefined && pageSize && ` (${rangeStart}–${Math.min(rangeStart + pageSize - 1, totalCount ?? rangeStart + pageSize - 1)})`}
      </span>
      <div className="flex gap-2">
        <button
          type="button"
          className="btn-secondary px-3 py-1.5 text-xs"
          disabled={pageNumber <= 1}
          onClick={() => onChange(pageNumber - 1)}
        >
          {t('common.previous')}
        </button>
        <button
          type="button"
          className="btn-secondary px-3 py-1.5 text-xs"
          disabled={pageNumber >= totalPages}
          onClick={() => onChange(pageNumber + 1)}
        >
          {t('common.next')}
        </button>
      </div>
    </div>
  )
}
