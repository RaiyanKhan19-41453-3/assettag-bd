import type { LucideIcon } from 'lucide-react'

interface StatCardProps {
  label: string
  value: number | string
  icon: LucideIcon
  tone?: 'brand' | 'green' | 'blue' | 'amber' | 'slate'
  hint?: string
}

const toneClasses = {
  brand: 'bg-brand-50 dark:bg-brand-900/40 text-brand-600 dark:text-brand-300',
  green: 'bg-emerald-50 dark:bg-emerald-900/20 text-emerald-600',
  blue: 'bg-blue-50 text-blue-600',
  amber: 'bg-amber-50 dark:bg-amber-900/20 text-amber-600',
  slate: 'bg-slate-100 dark:bg-slate-700 text-slate-600 dark:text-slate-300'
}

export function StatCard({ label, value, icon: Icon, tone = 'brand', hint }: StatCardProps) {
  return (
    <div className="card p-4 sm:p-5">
      <div className="flex items-start justify-between gap-3">
        <div>
          <p className="text-xs font-medium uppercase tracking-wide text-slate-500 dark:text-slate-400">{label}</p>
          <p className="mt-2 text-2xl font-bold text-slate-900 dark:text-slate-100 sm:text-3xl">{value}</p>
          {hint && <p className="mt-1 text-xs text-slate-400">{hint}</p>}
        </div>
        <div className={`flex h-10 w-10 shrink-0 items-center justify-center rounded-lg ${toneClasses[tone]}`}>
          <Icon className="h-5 w-5" />
        </div>
      </div>
    </div>
  )
}
