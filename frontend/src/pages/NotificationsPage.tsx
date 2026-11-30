import { useState } from 'react'
import { Bell, CheckCheck } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { EmptyState } from '../components/common/EmptyState'
import { ErrorState } from '../components/common/ErrorState'
import { LoadingSpinner } from '../components/common/LoadingSpinner'
import { Pagination } from '../components/common/Pagination'
import {
  useMarkAllNotificationsRead,
  useMarkNotificationRead,
  useNotifications
} from '../hooks/useNotifications'
import { formatDateTime } from '../utils/format'

export function NotificationsPage() {
  const { t } = useTranslation()
  const [page, setPage] = useState(1)
  const { data, isLoading, isError, refetch } = useNotifications(page)
  const markRead = useMarkNotificationRead()
  const markAllRead = useMarkAllNotificationsRead()

  const items = data?.items ?? []
  const hasUnread = items.some((item) => !item.isRead)

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t('pages.notifications.title')}</h1>
          <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('pages.notifications.subtitle')}</p>
        </div>
        {hasUnread && (
          <button type="button" className="btn-secondary self-start" onClick={() => void markAllRead.mutateAsync()}>
            <CheckCheck className="h-4 w-4" /> Mark all read
          </button>
        )}
      </div>

      <div className="card overflow-hidden">
        {isLoading ? (
          <div className="flex min-h-48 items-center justify-center"><LoadingSpinner label={t('common.loading')} /></div>
        ) : isError ? (
          <div className="p-4"><ErrorState onRetry={() => void refetch()} /></div>
        ) : items.length === 0 ? (
          <EmptyState title={t('common.noData')} description={t('dashboard.noAlerts')} />
        ) : (
          <>
            <ul className="divide-y divide-slate-100 dark:divide-slate-700">
              {items.map((item) => (
                <li key={item.id} className={`flex gap-3 px-5 py-4 ${item.isRead ? '' : 'bg-brand-50 dark:bg-brand-900/40/50 dark:bg-brand-900/20'}`}>
                  <div className={`flex h-9 w-9 shrink-0 items-center justify-center rounded-lg ${item.isRead ? 'bg-slate-100 dark:bg-slate-700 text-slate-400 dark:bg-slate-700' : 'bg-brand-100 text-brand-700 dark:bg-brand-900 dark:text-brand-200'}`}>
                    <Bell className="h-4 w-4" />
                  </div>
                  <div className="min-w-0 flex-1">
                    <div className="flex flex-wrap items-center gap-2">
                      <p className="text-sm font-semibold text-slate-800 dark:text-slate-100">{item.title}</p>
                      {!item.isRead && <span className="h-2 w-2 rounded-full bg-brand-600" aria-label="Unread" />}
                    </div>
                    <p className="mt-0.5 text-sm text-slate-600 dark:text-slate-300">{item.body}</p>
                    <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">{formatDateTime(item.createdAt)} · {item.type}</p>
                  </div>
                  {!item.isRead && (
                    <button type="button" className="self-start text-xs font-semibold text-brand-600 dark:text-brand-300 hover:underline" onClick={() => void markRead.mutateAsync(item.id)}>
                      Mark read
                    </button>
                  )}
                </li>
              ))}
            </ul>
            <Pagination pageNumber={page} totalPages={data?.totalPages ?? 1} onChange={setPage} totalCount={data?.totalCount} pageSize={data?.pageSize} />
          </>
        )}
      </div>
    </div>
  )
}
