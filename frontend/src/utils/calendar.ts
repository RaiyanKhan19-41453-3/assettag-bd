/** Small date helpers for the maintenance calendar (no external date library). */

/** Computed on demand so an SPA left open past midnight stays correct. */
export function today(): Date { return new Date() }

export function startOfMonth(date: Date): Date {
  return new Date(date.getFullYear(), date.getMonth(), 1)
}

export function addMonths(date: Date, months: number): Date {
  return new Date(date.getFullYear(), date.getMonth() + months, 1)
}

function addDays(date: Date, days: number): Date {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate() + days)
}

function pad(value: number): string {
  return String(value).padStart(2, '0')
}

/** Local calendar day key (yyyy-MM-dd), matching the API's date-only strings. */
export function toDayKey(date: Date): string {
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`
}

export function todayKey(): string { return toDayKey(today()) }

/** ISO 8601 week number (Monday-first weeks, week 1 contains the first Thursday). */
export function isoWeek(date: Date): number {
  const target = new Date(Date.UTC(date.getFullYear(), date.getMonth(), date.getDate()))
  const dayNumber = target.getUTCDay() || 7
  target.setUTCDate(target.getUTCDate() + 4 - dayNumber)
  const yearStart = new Date(Date.UTC(target.getUTCFullYear(), 0, 1))
  return Math.ceil((((target.getTime() - yearStart.getTime()) / 86_400_000) + 1) / 7)
}

export interface MonthGrid {
  label: string
  weeks: Date[][]
}

/** Monday-first month grid; every row is a full seven-day week. */
export function buildMonthGrid(viewDate: Date): MonthGrid {
  const first = startOfMonth(viewDate)
  const leadingDays = (first.getDay() + 6) % 7
  const start = addDays(first, -leadingDays)
  const lastDay = new Date(viewDate.getFullYear(), viewDate.getMonth() + 1, 0).getDate()
  const cellCount = Math.ceil((leadingDays + lastDay) / 7) * 7
  const days = Array.from({ length: cellCount }, (_, index) => addDays(start, index))
  const weeks = Array.from({ length: cellCount / 7 }, (_, index) => days.slice(index * 7, index * 7 + 7))

  return {
    label: new Intl.DateTimeFormat(undefined, { month: 'long', year: 'numeric' }).format(viewDate),
    weeks
  }
}
