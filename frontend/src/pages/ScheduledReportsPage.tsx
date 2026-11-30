import { useState } from 'react'
import type { FormEvent } from 'react'
import { Edit, Mail, Plus, Trash2 } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { ConfirmDialog } from '../components/common/ConfirmDialog'
import { EmptyState } from '../components/common/EmptyState'
import { ErrorState } from '../components/common/ErrorState'
import { LoadingSpinner } from '../components/common/LoadingSpinner'
import { Modal } from '../components/common/Modal'
import { useAuditCampaigns } from '../hooks/useAuditCampaigns'
import {
  useCreateScheduledReport,
  useDeleteScheduledReport,
  useScheduledReports,
  useUpdateScheduledReport
} from '../hooks/useScheduledReports'
import { formatDateTime } from '../utils/format'
import type {
  CreateScheduledReportRequest,
  ReportFormat,
  ScheduledReport,
  ScheduledReportType
} from '../types'

const REPORT_TYPES: ScheduledReportType[] = ['assets', 'audit', 'campaign']
const FORMATS: ReportFormat[] = ['xlsx', 'csv']

function toDateTimeLocal(iso?: string | null): string {
  if (!iso) return ''
  const date = new Date(iso)
  if (Number.isNaN(date.getTime())) return ''
  const pad = (value: number) => String(value).padStart(2, '0')
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`
}

function defaultNextRun(): string {
  const tomorrow = new Date(Date.now() + 24 * 60 * 60 * 1000)
  tomorrow.setSeconds(0, 0)
  return toDateTimeLocal(tomorrow.toISOString())
}

interface FormState {
  name: string
  reportType: ScheduledReportType
  campaignId: string
  format: ReportFormat
  recipientsCsv: string
  intervalDays: number
  nextRunAt: string
  isActive: boolean
}

function emptyForm(): FormState {
  return {
    name: '',
    reportType: 'assets',
    campaignId: '',
    format: 'xlsx',
    recipientsCsv: '',
    intervalDays: 7,
    nextRunAt: defaultNextRun(),
    isActive: true
  }
}

function formFromReport(report: ScheduledReport): FormState {
  return {
    name: report.name,
    reportType: (REPORT_TYPES.includes(report.reportType as ScheduledReportType)
      ? report.reportType
      : 'assets') as ScheduledReportType,
    campaignId: report.campaignId ?? '',
    format: report.format,
    recipientsCsv: report.recipientsCsv,
    intervalDays: report.intervalDays,
    nextRunAt: toDateTimeLocal(report.nextRunAt),
    isActive: report.isActive
  }
}

export function ScheduledReportsPage() {
  const { t } = useTranslation()
  const { data: reports, isLoading, isError, refetch } = useScheduledReports()
  const { data: campaigns } = useAuditCampaigns()
  const create = useCreateScheduledReport()
  const update = useUpdateScheduledReport()
  const remove = useDeleteScheduledReport()

  const [open, setOpen] = useState(false)
  const [editing, setEditing] = useState<ScheduledReport | null>(null)
  const [form, setForm] = useState<FormState>(emptyForm)
  const [deleteId, setDeleteId] = useState<string | null>(null)

  const busy = create.isPending || update.isPending

  const openForm = (report?: ScheduledReport) => {
    setEditing(report ?? null)
    setForm(report ? formFromReport(report) : emptyForm())
    setOpen(true)
  }

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    if (!form.nextRunAt) return

    const payload: CreateScheduledReportRequest = {
      name: form.name.trim(),
      reportType: form.reportType,
      ...(form.reportType === 'campaign' ? { campaignId: form.campaignId || null } : {}),
      format: form.format,
      recipientsCsv: form.recipientsCsv.trim(),
      intervalDays: Number(form.intervalDays),
      nextRunAt: new Date(form.nextRunAt).toISOString(),
      isActive: form.isActive
    }

    try {
      if (editing) {
        await update.mutateAsync({ id: editing.id, data: payload })
      } else {
        await create.mutateAsync(payload)
      }
      setOpen(false)
      setEditing(null)
    } catch {
      // Errors are surfaced by the mutation hooks as toasts.
    }
  }

  const handleDelete = async () => {
    if (!deleteId) return
    try {
      await remove.mutateAsync(deleteId)
      setDeleteId(null)
    } catch {
      // Errors are surfaced by the mutation hooks as toasts.
    }
  }

  const campaignName = (id?: string | null) =>
    campaigns?.find((campaign) => campaign.id === id)?.name ?? id ?? '—'

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t('pages.scheduledReports.title')}</h1>
          <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('pages.scheduledReports.subtitle')}</p>
        </div>
        <button type="button" className="btn-primary self-start" onClick={() => openForm()}>
          <Plus className="h-4 w-4" /> {t('scheduledReports.new')}
        </button>
      </div>

      <div className="card overflow-hidden">
        {isLoading ? (
          <div className="flex min-h-48 items-center justify-center"><LoadingSpinner label={t('common.loading')} /></div>
        ) : isError ? (
          <div className="p-4"><ErrorState onRetry={() => void refetch()} /></div>
        ) : !reports?.length ? (
          <EmptyState title={t('common.noData')} />
        ) : (
          <ul className="divide-y divide-slate-100 dark:divide-slate-700">
            {reports.map((report) => (
              <li key={report.id} className="flex flex-wrap items-start gap-3 px-5 py-4">
                <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-brand-50 text-brand-600 dark:bg-brand-900/40 dark:text-brand-300">
                  <Mail className="h-4 w-4" />
                </div>
                <div className="min-w-0 flex-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <p className="text-sm font-semibold text-slate-800 dark:text-slate-100">{report.name}</p>
                    <span className={`rounded-full px-2.5 py-0.5 text-xs font-medium ${
                      report.isActive
                        ? 'bg-emerald-50 text-emerald-700 dark:bg-emerald-900/30 dark:text-emerald-300'
                        : 'bg-slate-100 text-slate-600 dark:bg-slate-700 dark:text-slate-300'
                    }`}>
                      {report.isActive ? t('scheduledReports.active') : t('scheduledReports.paused')}
                    </span>
                  </div>
                  <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">
                    {t(`scheduledReports.types.${report.reportType}`)} · {report.format.toUpperCase()} · {t('scheduledReports.everyDays', { days: report.intervalDays })}
                    {report.reportType === 'campaign' && report.campaignId && ` · ${campaignName(report.campaignId)}`}
                  </p>
                  <p className="mt-0.5 truncate text-xs text-slate-500 dark:text-slate-400">
                    {t('scheduledReports.recipients')}: {report.recipientsCsv}
                  </p>
                  <p className="mt-0.5 text-xs text-slate-500 dark:text-slate-400">
                    {t('scheduledReports.nextRun')}: {formatDateTime(report.nextRunAt)} · {t('scheduledReports.lastRun')}: {formatDateTime(report.lastRunAt)}
                  </p>
                  {report.lastError && (
                    <p className="mt-1 text-xs text-red-600 dark:text-red-300">
                      {t('scheduledReports.lastError')}: {report.lastError}
                    </p>
                  )}
                </div>
                <div className="flex items-center gap-1">
                  <button
                    type="button"
                    className="rounded-lg p-2 text-slate-500 dark:text-slate-400 hover:bg-slate-100 dark:hover:bg-slate-700 hover:text-brand-600 dark:hover:text-brand-300"
                    aria-label={`${t('common.edit')} ${report.name}`}
                    onClick={() => openForm(report)}
                  >
                    <Edit className="h-4 w-4" />
                  </button>
                  <button
                    type="button"
                    className="rounded-lg p-2 text-slate-500 dark:text-slate-400 hover:bg-red-50 dark:hover:bg-red-900/20 hover:text-red-600 dark:hover:text-red-300"
                    aria-label={`${t('common.delete')} ${report.name}`}
                    onClick={() => setDeleteId(report.id)}
                  >
                    <Trash2 className="h-4 w-4" />
                  </button>
                </div>
              </li>
            ))}
          </ul>
        )}
      </div>

      <Modal
        open={open}
        onClose={() => setOpen(false)}
        title={editing ? t('scheduledReports.edit') : t('scheduledReports.new')}
        size="lg"
      >
        <form onSubmit={(event) => void submit(event)} className="space-y-4">
          <div>
            <label className="label-field" htmlFor="report-name">{t('scheduledReports.name')} *</label>
            <input id="report-name" className="input-field" value={form.name}
              onChange={(event) => setForm({ ...form, name: event.target.value })} required autoFocus />
          </div>

          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label className="label-field" htmlFor="report-type">{t('scheduledReports.type')}</label>
              <select id="report-type" className="input-field" value={form.reportType}
                onChange={(event) => setForm({ ...form, reportType: event.target.value as ScheduledReportType })}>
                {REPORT_TYPES.map((item) => (
                  <option key={item} value={item}>{t(`scheduledReports.types.${item}`)}</option>
                ))}
              </select>
            </div>
            <div>
              <label className="label-field" htmlFor="report-format">{t('scheduledReports.format')}</label>
              <select id="report-format" className="input-field" value={form.format}
                onChange={(event) => setForm({ ...form, format: event.target.value as ReportFormat })}>
                {FORMATS.map((item) => <option key={item} value={item}>{item.toUpperCase()}</option>)}
              </select>
            </div>
          </div>

          {form.reportType === 'campaign' && (
            <div>
              <label className="label-field" htmlFor="report-campaign">{t('scheduledReports.campaign')}</label>
              <select id="report-campaign" className="input-field" value={form.campaignId}
                onChange={(event) => setForm({ ...form, campaignId: event.target.value })}>
                <option value="">{t('scheduledReports.selectCampaign')}</option>
                {(campaigns ?? []).map((campaign) => (
                  <option key={campaign.id} value={campaign.id}>{campaign.name}</option>
                ))}
              </select>
            </div>
          )}

          <div>
            <label className="label-field" htmlFor="report-recipients">{t('scheduledReports.recipients')} *</label>
            <input id="report-recipients" className="input-field" value={form.recipientsCsv}
              onChange={(event) => setForm({ ...form, recipientsCsv: event.target.value })}
              placeholder="team@example.com, manager@example.com" required />
            <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">{t('scheduledReports.recipientsHint')}</p>
          </div>

          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label className="label-field" htmlFor="report-interval">{t('scheduledReports.intervalDays')}</label>
              <input id="report-interval" type="number" min={1} className="input-field" value={form.intervalDays}
                onChange={(event) => setForm({ ...form, intervalDays: Number(event.target.value) })} required />
            </div>
            <div>
              <label className="label-field" htmlFor="report-next-run">{t('scheduledReports.nextRun')}</label>
              <input id="report-next-run" type="datetime-local" className="input-field" value={form.nextRunAt}
                onChange={(event) => setForm({ ...form, nextRunAt: event.target.value })} required />
            </div>
          </div>

          <label className="flex items-center gap-2 text-sm text-slate-700 dark:text-slate-200">
            <input type="checkbox" className="h-4 w-4 rounded border-slate-300 text-brand-600 focus:ring-brand-500"
              checked={form.isActive}
              onChange={(event) => setForm({ ...form, isActive: event.target.checked })} />
            {t('scheduledReports.active')}
          </label>

          <div className="flex flex-col-reverse gap-3 pt-2 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => setOpen(false)} disabled={busy}>
              {t('common.cancel')}
            </button>
            <button type="submit" className="btn-primary" disabled={busy || !form.name.trim() || !form.recipientsCsv.trim()}>
              {busy ? t('common.loading') : editing ? t('common.save') : t('common.create')}
            </button>
          </div>
        </form>
      </Modal>

      <ConfirmDialog
        open={deleteId !== null}
        title={t('scheduledReports.deleteTitle')}
        message={t('common.deleteConfirm')}
        confirmLabel={t('common.delete')}
        loading={remove.isPending}
        onConfirm={() => void handleDelete()}
        onClose={() => setDeleteId(null)}
      />
    </div>
  )
}
