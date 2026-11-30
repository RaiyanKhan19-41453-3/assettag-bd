import { useTranslation } from 'react-i18next'
import type { DashboardTrend } from '../../types'

const SERIES = [
  {
    key: 'assetsCreated' as const,
    labelKey: 'dashboard.trends.assetsCreated',
    className: 'fill-emerald-500 dark:fill-emerald-400',
    swatch: 'bg-emerald-500 dark:bg-emerald-400'
  },
  {
    key: 'assignments' as const,
    labelKey: 'dashboard.trends.assignments',
    className: 'fill-blue-500 dark:fill-blue-400',
    swatch: 'bg-blue-500 dark:bg-blue-400'
  },
  {
    key: 'maintenanceTickets' as const,
    labelKey: 'dashboard.trends.maintenance',
    className: 'fill-amber-500 dark:fill-amber-400',
    swatch: 'bg-amber-500 dark:bg-amber-400'
  }
]

interface TrendsChartProps {
  data: DashboardTrend[]
}

/** Small grouped bar chart drawn with plain SVG — no chart library required. */
export function TrendsChart({ data }: TrendsChartProps) {
  const { t } = useTranslation()

  if (data.length === 0) {
    return (
      <p className="py-12 text-center text-sm text-slate-500 dark:text-slate-400">
        {t('dashboard.trends.noData')}
      </p>
    )
  }

  const width = 720
  const height = 240
  const paddingX = 12
  const top = 12
  const bottom = 34
  const chartHeight = height - top - bottom

  const peak = Math.max(1, ...data.flatMap((row) => SERIES.map((series) => row[series.key])))
  const max = Math.max(5, Math.ceil(peak / 5) * 5)
  const groupWidth = (width - paddingX * 2) / data.length
  const barWidth = Math.max(3, Math.min(18, (groupWidth - 14) / SERIES.length))
  const barGap = 3
  const y = (value: number) => top + chartHeight - (value / max) * chartHeight

  return (
    <div>
      <svg
        viewBox={`0 0 ${width} ${height}`}
        className="h-auto w-full"
        role="img"
        aria-label={t('dashboard.trends.title')}
      >
        {[0, max / 2, max].map((tick) => (
          <g key={tick}>
            <line
              x1={paddingX}
              x2={width - paddingX}
              y1={y(tick)}
              y2={y(tick)}
              className="stroke-slate-200 dark:stroke-slate-700"
              strokeWidth={1}
            />
            <text
              x={paddingX - 2}
              y={y(tick) + 4}
              textAnchor="end"
              fontSize={10}
              className="fill-slate-400 dark:fill-slate-500"
            >
              {Math.round(tick)}
            </text>
          </g>
        ))}

        {data.map((row, index) => {
          const groupX = paddingX + index * groupWidth + 7
          const seriesWidth = barWidth * SERIES.length + barGap * (SERIES.length - 1)
          const startX = groupX + Math.max(0, (groupWidth - 14 - seriesWidth) / 2)

          return (
            <g key={`${row.month}-${index}`}>
              {SERIES.map((series, seriesIndex) => {
                const value = row[series.key] ?? 0
                return (
                  <rect
                    key={series.key}
                    x={startX + seriesIndex * (barWidth + barGap)}
                    y={y(value)}
                    width={barWidth}
                    height={Math.max(value > 0 ? 2 : 0, chartHeight - (y(value) - top))}
                    rx={2}
                    className={series.className}
                  >
                    <title>{t(series.labelKey)}: {value}</title>
                  </rect>
                )
              })}
              <text
                x={paddingX + index * groupWidth + groupWidth / 2}
                y={height - 12}
                textAnchor="middle"
                fontSize={11}
                className="fill-slate-500 dark:fill-slate-400"
              >
                {row.month.slice(0, 7)}
              </text>
            </g>
          )
        })}
      </svg>

      <div className="mt-3 flex flex-wrap items-center gap-x-4 gap-y-2">
        {SERIES.map((series) => (
          <span key={series.key} className="flex items-center gap-1.5 text-xs text-slate-500 dark:text-slate-400">
            <span className={`h-2.5 w-2.5 rounded-sm ${series.swatch}`} />
            {t(series.labelKey)}
          </span>
        ))}
      </div>
    </div>
  )
}
