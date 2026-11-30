import { useRef, useState } from 'react'
import { FileJson, RefreshCw } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { EmptyState } from '../components/common/EmptyState'
import { ErrorState } from '../components/common/ErrorState'
import { LoadingSpinner } from '../components/common/LoadingSpinner'
import { useHrisSyncRuns, useRunHrisSync } from '../hooks/useHrisSync'
import type { HrisSyncRun, HrisSyncUserInput } from '../types'
import { formatDateTime } from '../utils/format'

const thClass = 'px-4 py-3 text-left text-xs font-semibold uppercase tracking-wide text-slate-500 dark:text-slate-400'
const tdClass = 'px-4 py-3 text-sm text-slate-700 dark:text-slate-200'

function errorList(errors?: HrisSyncRun['errors']): string[] {
  if (Array.isArray(errors)) return errors
  if (typeof errors === 'string' && errors.trim()) {
    try {
      const parsed: unknown = JSON.parse(errors)
      if (Array.isArray(parsed)) return parsed.filter((item): item is string => typeof item === 'string')
    } catch {
      // A plain message string is still useful to show.
    }
    return [errors]
  }
  return []
}

function isUserInput(value: unknown): value is HrisSyncUserInput {
  if (!value || typeof value !== 'object') return false
  const item = value as Record<string, unknown>
  return typeof item.email === 'string' && typeof item.fullName === 'string'
}

export function HrisSyncPage() {
  const { t } = useTranslation()
  const { data: runs, isLoading, isError, refetch } = useHrisSyncRuns()
  const sync = useRunHrisSync()
  const fileInputRef = useRef<HTMLInputElement>(null)

  const [jsonText, setJsonText] = useState('')
  const [fileName, setFileName] = useState('')
  const [deactivateMissing, setDeactivateMissing] = useState(false)
  const [parseError, setParseError] = useState<string | null>(null)
  const [result, setResult] = useState<HrisSyncRun | null>(null)

  const handleFile = async (file: File | undefined) => {
    if (!file) return
    try {
      const content = await file.text()
      setJsonText(content)
      setFileName(file.name)
      setParseError(null)
    } catch {
      setParseError(t('hris.invalidJson'))
    }
    if (fileInputRef.current) fileInputRef.current.value = ''
  }

  const handleSync = async () => {
    let parsed: unknown
    try {
      parsed = JSON.parse(jsonText)
    } catch {
      setParseError(t('hris.invalidJson'))
      return
    }
    if (!Array.isArray(parsed) || parsed.length === 0) {
      setParseError(t('hris.emptyUsers'))
      return
    }
    if (!parsed.every(isUserInput)) {
      setParseError(t('hris.invalidJson'))
      return
    }
    setParseError(null)
    try {
      const run = await sync.mutateAsync({ users: parsed, deactivateMissing })
      setResult(run)
    } catch {
      // The mutation hook surfaces API errors as a toast.
    }
  }

  const resultErrors = errorList(result?.errors)

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t('pages.hrisSync.title')}</h1>
        <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('pages.hrisSync.subtitle')}</p>
      </div>

      <section className="card space-y-4 p-5">
        <div>
          <label className="label-field" htmlFor="hris-json">{t('hris.inputLabel')}</label>
          <textarea
            id="hris-json"
            className="input-field min-h-56 resize-y font-mono text-xs"
            value={jsonText}
            onChange={(event) => {
              setJsonText(event.target.value)
              setFileName('')
              setParseError(null)
            }}
            placeholder={'[\n  { "email": "person@example.com", "fullName": "Example Person", "role": "Employee", "departmentName": "IT", "active": true }\n]'}
            spellCheck={false}
          />
          <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">{t('hris.inputHint')}</p>
        </div>

        <div className="flex flex-wrap items-center gap-3">
          <input
            ref={fileInputRef}
            type="file"
            accept=".json,application/json"
            className="hidden"
            onChange={(event) => void handleFile(event.target.files?.[0])}
          />
          <button type="button" className="btn-secondary" onClick={() => fileInputRef.current?.click()}>
            <FileJson className="h-4 w-4" /> {t('hris.fileLabel')}
          </button>
          {fileName && <span className="text-xs text-slate-500 dark:text-slate-400">{fileName}</span>}

          <label className="ml-auto flex items-center gap-2 text-sm text-slate-700 dark:text-slate-200">
            <input
              type="checkbox"
              className="h-4 w-4 rounded border-slate-300 text-brand-600 focus:ring-brand-500"
              checked={deactivateMissing}
              onChange={(event) => setDeactivateMissing(event.target.checked)}
            />
            {t('hris.deactivateMissing')}
          </label>

          <button
            type="button"
            className="btn-primary"
            disabled={sync.isPending || !jsonText.trim()}
            onClick={() => void handleSync()}
          >
            <RefreshCw className={`h-4 w-4 ${sync.isPending ? 'animate-spin' : ''}`} />
            {sync.isPending ? t('hris.syncing') : t('hris.sync')}
          </button>
        </div>

        {parseError && (
          <p className="rounded-lg border border-red-200 bg-red-50 px-3 py-2 text-sm text-red-700 dark:border-red-900/40 dark:bg-red-900/20 dark:text-red-300">
            {parseError}
          </p>
        )}

        {result && (
          <div className="rounded-lg border border-slate-200 bg-slate-50 p-4 dark:border-slate-700 dark:bg-slate-800/50">
            <div className="flex flex-wrap items-center gap-2">
              <h2 className="text-sm font-bold text-slate-900 dark:text-slate-100">{t('hris.result')}</h2>
              <span className="rounded-full bg-brand-50 px-2.5 py-0.5 text-xs font-medium text-brand-700 dark:bg-brand-900/30 dark:text-brand-300">
                {t(`hris.status.${result.status}`, { defaultValue: result.status })}
              </span>
              <span className="text-xs text-slate-500 dark:text-slate-400">{formatDateTime(result.finishedAt ?? result.startedAt)}</span>
            </div>
            <dl className="mt-3 grid gap-3 sm:grid-cols-4">
              {[
                { label: t('hris.created'), value: result.created },
                { label: t('hris.updated'), value: result.updated },
                { label: t('hris.deactivated'), value: result.deactivated },
                { label: t('hris.skipped'), value: result.skipped }
              ].map((item) => (
                <div key={item.label}>
                  <dt className="text-xs uppercase tracking-wide text-slate-500 dark:text-slate-400">{item.label}</dt>
                  <dd className="mt-0.5 text-lg font-semibold text-slate-900 dark:text-slate-100">{item.value}</dd>
                </div>
              ))}
            </dl>
            {resultErrors.length > 0 && (
              <div className="mt-3">
                <p className="text-xs font-semibold text-red-700 dark:text-red-300">{t('hris.errors')}</p>
                <ul className="mt-1 list-disc space-y-0.5 pl-5 text-xs text-red-600 dark:text-red-300">
                  {resultErrors.map((error, index) => <li key={`${index}-${error}`}>{error}</li>)}
                </ul>
              </div>
            )}
          </div>
        )}
      </section>

      <section className="card overflow-hidden">
        <div className="border-b border-slate-200 px-5 py-4 dark:border-slate-700">
          <h2 className="text-base font-bold text-slate-900 dark:text-slate-100">{t('hris.runs')}</h2>
        </div>
        {isLoading ? (
          <div className="flex min-h-40 items-center justify-center"><LoadingSpinner label={t('common.loading')} /></div>
        ) : isError ? (
          <div className="p-4"><ErrorState message={t('hris.loadError')} onRetry={() => void refetch()} /></div>
        ) : !runs?.length ? (
          <EmptyState title={t('hris.noRuns')} />
        ) : (
          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-100 dark:divide-slate-700">
              <thead className="bg-slate-50 dark:bg-slate-800/60">
                <tr>
                  <th className={thClass}>{t('escalation.startsAt')}</th>
                  <th className={thClass}>{t('escalation.endsAt')}</th>
                  <th className={thClass}>{t('common.status')}</th>
                  <th className={thClass}>{t('hris.created')}</th>
                  <th className={thClass}>{t('hris.updated')}</th>
                  <th className={thClass}>{t('hris.deactivated')}</th>
                  <th className={thClass}>{t('hris.skipped')}</th>
                  <th className={thClass}>{t('hris.errors')}</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100 dark:divide-slate-700">
                {runs.map((run) => {
                  const errors = errorList(run.errors)
                  return (
                    <tr key={run.id}>
                      <td className={tdClass}>{formatDateTime(run.startedAt)}</td>
                      <td className={tdClass}>{formatDateTime(run.finishedAt)}</td>
                      <td className={tdClass}>
                        <span className={`rounded-full px-2.5 py-0.5 text-xs font-medium ${
                          run.status === 'Completed'
                            ? 'bg-emerald-50 text-emerald-700 dark:bg-emerald-900/30 dark:text-emerald-300'
                            : run.status === 'Failed'
                              ? 'bg-red-50 text-red-700 dark:bg-red-900/30 dark:text-red-300'
                              : 'bg-amber-50 text-amber-700 dark:bg-amber-900/30 dark:text-amber-300'
                        }`}>
                          {t(`hris.status.${run.status}`, { defaultValue: run.status })}
                        </span>
                      </td>
                      <td className={tdClass}>{run.created}</td>
                      <td className={tdClass}>{run.updated}</td>
                      <td className={tdClass}>{run.deactivated}</td>
                      <td className={tdClass}>{run.skipped}</td>
                      <td className={tdClass}>
                        {errors.length > 0 ? (
                          <span className="text-xs text-red-600 dark:text-red-300" title={errors.join('\n')}>{errors.length}</span>
                        ) : (
                          '—'
                        )}
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </div>
  )
}
