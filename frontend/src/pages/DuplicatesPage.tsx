import { Link } from 'react-router-dom'
import { ArrowLeft, Copy, ExternalLink, Layers3 } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { EmptyState } from '../components/common/EmptyState'
import { ErrorState } from '../components/common/ErrorState'
import { LoadingSpinner } from '../components/common/LoadingSpinner'
import { useDuplicateAssets } from '../hooks/useBulkAssets'

export function DuplicatesPage() {
  const { t } = useTranslation()
  const { data: groups, isLoading, isError, refetch } = useDuplicateAssets()

  return (
    <div className="space-y-5">
      <div>
        <Link to="/assets" className="inline-flex items-center gap-1.5 text-sm text-brand-600 hover:underline dark:text-brand-300">
          <ArrowLeft className="h-4 w-4" /> {t('pages.assets.title')}
        </Link>
        <h1 className="mt-2 text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t('pages.duplicates.title')}</h1>
        <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('pages.duplicates.subtitle')}</p>
      </div>

      {isLoading ? (
        <div className="card flex min-h-48 items-center justify-center"><LoadingSpinner label={t('common.loading')} /></div>
      ) : isError ? (
        <div className="card p-4"><ErrorState onRetry={() => void refetch()} /></div>
      ) : !groups?.length ? (
        <div className="card"><EmptyState title={t('duplicates.noGroups')} description={t('duplicates.hint')} /></div>
      ) : (
        <div className="space-y-4">
          <p className="text-sm text-slate-500 dark:text-slate-400">
            {groups.length} {groups.length === 1 ? t('duplicates.group') : t('duplicates.groups')}
          </p>
          {groups.map((group, index) => (
            <section key={`${group.key}:${group.value}:${index}`} className="card p-5">
              <div className="flex flex-wrap items-center justify-between gap-3">
                <div className="flex items-center gap-2">
                  <Layers3 className="h-5 w-5 text-amber-500" />
                  <div>
                    <p className="font-semibold text-slate-900 dark:text-slate-100">{group.key}: <span className="font-mono">{group.value}</span></p>
                    <p className="text-xs text-slate-500 dark:text-slate-400">
                      {group.count} {group.count === 1 ? t('duplicates.asset') : t('duplicates.assets')}
                    </p>
                  </div>
                </div>
                <Copy className="h-4 w-4 text-slate-400" />
              </div>
              <ul className="mt-4 grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
                {group.assetIds.map((id) => (
                  <li key={id}>
                    <Link
                      to={`/assets/${id}`}
                      className="flex items-center justify-between gap-2 rounded-lg border border-slate-200 px-3 py-2.5 text-sm font-medium text-brand-700 hover:bg-brand-50 dark:border-slate-700 dark:text-brand-300 dark:hover:bg-slate-800"
                    >
                      <span className="font-mono text-xs">{id.slice(0, 8)}</span>
                      <ExternalLink className="h-4 w-4" />
                    </Link>
                  </li>
                ))}
              </ul>
            </section>
          ))}
        </div>
      )}
    </div>
  )
}
