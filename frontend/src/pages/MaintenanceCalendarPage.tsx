import { useMemo, useState } from 'react'
import type { FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { CalendarDays, ChevronLeft, ChevronRight, Plus, Wrench } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { ErrorState } from '../components/common/ErrorState'
import { LoadingSpinner } from '../components/common/LoadingSpinner'
import { Modal } from '../components/common/Modal'
import { toDateInputValue } from '../constants'
import { useAssets } from '../hooks/useAssets'
import { useMaintenanceLogsForAssets } from '../hooks/useMaintenance'
import { useCreateMaintenanceSchedule, useMaintenanceSchedules } from '../hooks/useMaintenanceSchedules'
import type { MaintenanceSchedule } from '../types'
import { addMonths, buildMonthGrid, isoWeek, startOfMonth, today, todayKey, toDayKey } from '../utils/calendar'

interface CalendarEvent {
  id: string
  label: string
  kind: 'due' | 'ticket'
}

const EMPTY_SCHEDULES: MaintenanceSchedule[] = []

export function MaintenanceCalendarPage() {
  const { t } = useTranslation()
  const { data, isLoading, isError, refetch } = useMaintenanceSchedules()
  const schedules = data ?? EMPTY_SCHEDULES
  const assetIds = useMemo(
    () => Array.from(new Set(schedules.map((schedule) => schedule.assetId).filter(Boolean))),
    [schedules]
  )
  const {
    logs,
    isLoading: logsLoading,
    isError: logsError,
    refetch: refetchLogs
  } = useMaintenanceLogsForAssets(assetIds)

  const { data: assets } = useAssets({ pageNumber: 1, pageSize: 100 })
  const create = useCreateMaintenanceSchedule()

  const [viewDate, setViewDate] = useState(() => startOfMonth(today()))
  const currentDayKey = todayKey()
  const [open, setOpen] = useState(false)
  const [assetId, setAssetId] = useState('')
  const [title, setTitle] = useState('')
  const [intervalDays, setIntervalDays] = useState(90)
  const [nextDueDate, setNextDueDate] = useState('')

  const { label, weeks } = useMemo(() => buildMonthGrid(viewDate), [viewDate])
  const weekdays = useMemo(
    () => weeks[0].map((day) => new Intl.DateTimeFormat(undefined, { weekday: 'short' }).format(day)),
    [weeks]
  )

  const eventsByDay = useMemo(() => {
    const map = new Map<string, CalendarEvent[]>()

    const add = (key: string | undefined, event: CalendarEvent) => {
      if (!key) return
      const list = map.get(key) ?? []
      list.push(event)
      map.set(key, list)
    }

    schedules.forEach((schedule) => {
      add(toDateInputValue(schedule.nextDueDate), {
        id: `due-${schedule.id}`,
        label: `${schedule.title} · ${schedule.assetTag ?? schedule.assetName ?? ''}`.trim(),
        kind: 'due'
      })
    })

    logs
      .filter((log) => log.status !== 'Resolved')
      .forEach((log) => {
        add(toDateInputValue(log.dueDate ?? log.createdAt), {
          id: `ticket-${log.id}`,
          label: `${log.assetTag} · ${log.issueDescription}`,
          kind: 'ticket'
        })
      })

    return map
  }, [schedules, logs])

  const openCreate = (dayKey?: string) => {
    setNextDueDate(dayKey ?? '')
    setAssetId('')
    setTitle('')
    setIntervalDays(90)
    setOpen(true)
  }

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    await create.mutateAsync({
      assetId,
      title: title.trim(),
      intervalDays: Number(intervalDays),
      nextDueDate,
      isActive: true
    })
    setOpen(false)
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{t('pages.calendar.title')}</h1>
          <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{t('pages.calendar.subtitle')}</p>
        </div>
        <div className="flex flex-wrap gap-2">
          <Link to="/maintenance-schedules" className="btn-secondary self-start">
            {t('calendar.schedulesLink')}
          </Link>
          <button type="button" className="btn-primary self-start" onClick={() => openCreate()}>
            <Plus className="h-4 w-4" /> {t('common.create')}
          </button>
        </div>
      </div>

      <div className="card overflow-hidden">
        {isLoading ? (
          <div className="flex min-h-48 items-center justify-center"><LoadingSpinner label={t('common.loading')} /></div>
        ) : isError ? (
          <div className="p-4"><ErrorState onRetry={() => void refetch()} /></div>
        ) : (
          <>
            <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-200 px-4 py-3 dark:border-slate-700">
              <div className="flex items-center gap-2">
                <CalendarDays className="h-5 w-5 text-brand-600 dark:text-brand-300" />
                <h2 className="text-lg font-semibold text-slate-800 dark:text-slate-100">{label}</h2>
                {logsLoading && <span className="text-xs text-slate-400">{t('common.loading')}</span>}
                {logsError && (
                  <button type="button" className="text-xs font-semibold text-brand-600 hover:underline" onClick={refetchLogs}>
                    {t('common.retry')}
                  </button>
                )}
              </div>
              <div className="flex items-center gap-1">
                <button
                  type="button"
                  onClick={() => setViewDate(startOfMonth(today()))}
                  className="rounded-lg border border-slate-200 px-3 py-1.5 text-xs font-semibold text-slate-600 hover:bg-slate-100 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
                >
                  {t('calendar.today')}
                </button>
                <button
                  type="button"
                  onClick={() => setViewDate((current) => addMonths(current, -1))}
                  className="rounded-lg border border-slate-200 p-1.5 text-slate-600 hover:bg-slate-100 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
                  aria-label={t('calendar.previousMonth')}
                  title={t('calendar.previousMonth')}
                >
                  <ChevronLeft className="h-4 w-4" />
                </button>
                <button
                  type="button"
                  onClick={() => setViewDate((current) => addMonths(current, 1))}
                  className="rounded-lg border border-slate-200 p-1.5 text-slate-600 hover:bg-slate-100 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
                  aria-label={t('calendar.nextMonth')}
                  title={t('calendar.nextMonth')}
                >
                  <ChevronRight className="h-4 w-4" />
                </button>
              </div>
            </div>

            <div className="px-3 py-3 sm:px-4">
              <div className="flex">
                <div className="w-8 shrink-0" />
                <div className="grid flex-1 grid-cols-7 gap-px">
                  {weekdays.map((weekday, index) => (
                    <div key={`${weekday}-${index}`} className="pb-2 text-center text-[11px] font-semibold uppercase tracking-wide text-slate-400 dark:text-slate-500">
                      {weekday}
                    </div>
                  ))}
                </div>
              </div>

              <div className="space-y-px">
                {weeks.map((week) => (
                  <div key={toDayKey(week[0])} className="flex gap-px">
                    <div className="flex w-8 shrink-0 items-center justify-center text-[10px] text-slate-400 dark:text-slate-500" title={t('calendar.week')}>
                      {isoWeek(week[3])}
                    </div>
                    <div className="grid flex-1 grid-cols-7 gap-px">
                      {week.map((day) => {
                        const key = toDayKey(day)
                        const inMonth = day.getMonth() === viewDate.getMonth()
                        const events = eventsByDay.get(key) ?? []
                        return (
                          <button
                            key={key}
                            type="button"
                            onClick={() => openCreate(key)}
                            title={t('calendar.newSchedule')}
                            className={`min-h-24 border border-slate-100 p-1.5 text-left transition hover:bg-brand-50 dark:border-slate-800 dark:hover:bg-slate-800 ${
                              inMonth ? 'bg-white dark:bg-slate-900' : 'bg-slate-50 dark:bg-slate-950'
                            } ${key === currentDayKey ? 'ring-2 ring-inset ring-brand-500' : ''}`}
                          >
                            <span
                              className={`inline-flex h-6 w-6 items-center justify-center rounded-full text-xs font-semibold ${
                                key === currentDayKey
                                  ? 'bg-brand-600 text-white'
                                  : inMonth
                                    ? 'text-slate-700 dark:text-slate-200'
                                    : 'text-slate-400 dark:text-slate-600'
                              }`}
                            >
                              {day.getDate()}
                            </span>
                            <span className="mt-1 block space-y-1">
                              {events.slice(0, 3).map((event) => (
                                <span
                                  key={event.id}
                                  className={`flex items-center gap-1 truncate rounded px-1 py-0.5 text-[10px] font-medium ${
                                    event.kind === 'due'
                                      ? 'bg-amber-50 text-amber-700 dark:bg-amber-900/30 dark:text-amber-200'
                                      : 'bg-red-50 text-red-700 dark:bg-red-900/30 dark:text-red-200'
                                  }`}
                                  title={event.label}
                                >
                                  {event.kind === 'ticket' && <Wrench className="h-3 w-3 shrink-0" />}
                                  <span className="truncate">{event.label}</span>
                                </span>
                              ))}
                              {events.length > 3 && (
                                <span className="block px-1 text-[10px] text-slate-400">+{events.length - 3}</span>
                              )}
                            </span>
                          </button>
                        )
                      })}
                    </div>
                  </div>
                ))}
              </div>

              <div className="mt-3 flex flex-wrap gap-4 text-[11px] text-slate-500 dark:text-slate-400">
                <span className="flex items-center gap-1.5">
                  <span className="h-2.5 w-2.5 rounded bg-amber-400" /> {t('calendar.legendDue')}
                </span>
                <span className="flex items-center gap-1.5">
                  <span className="h-2.5 w-2.5 rounded bg-red-400" /> {t('calendar.legendTicket')}
                </span>
              </div>
            </div>
          </>
        )}
      </div>

      <Modal
        open={open}
        onClose={() => setOpen(false)}
        title={t('calendar.newSchedule')}
        description={nextDueDate ? t('calendar.newScheduleHint') : undefined}
      >
        <form onSubmit={(event) => void submit(event)} className="space-y-4">
          <div>
            <label className="label-field" htmlFor="calendar-asset">Asset *</label>
            <select id="calendar-asset" className="input-field" value={assetId} onChange={(event) => setAssetId(event.target.value)} required>
              <option value="">Select an asset…</option>
              {(assets?.items ?? []).map((asset) => <option key={asset.id} value={asset.id}>{asset.assetTag} · {asset.name}</option>)}
            </select>
          </div>
          <div>
            <label className="label-field" htmlFor="calendar-title">{t('common.name')} *</label>
            <input id="calendar-title" className="input-field" value={title} onChange={(event) => setTitle(event.target.value)} placeholder="e.g. Quarterly inspection" required />
          </div>
          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label className="label-field" htmlFor="calendar-interval">Interval (days)</label>
              <input id="calendar-interval" type="number" min={1} className="input-field" value={intervalDays} onChange={(event) => setIntervalDays(Number(event.target.value))} required />
            </div>
            <div>
              <label className="label-field" htmlFor="calendar-due">Next due date *</label>
              <input id="calendar-due" type="date" className="input-field" value={toDateInputValue(nextDueDate) || nextDueDate} onChange={(event) => setNextDueDate(event.target.value)} required />
            </div>
          </div>
          <div className="flex flex-col-reverse gap-3 pt-2 sm:flex-row sm:justify-end">
            <button type="button" className="btn-secondary" onClick={() => setOpen(false)} disabled={create.isPending}>{t('common.cancel')}</button>
            <button type="submit" className="btn-primary" disabled={create.isPending || !assetId}>{t('common.create')}</button>
          </div>
        </form>
      </Modal>
    </div>
  )
}
