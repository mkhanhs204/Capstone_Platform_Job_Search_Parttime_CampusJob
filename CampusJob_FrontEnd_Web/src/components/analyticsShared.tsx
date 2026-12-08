import { Children, useLayoutEffect, useRef, useState, type ReactNode } from "react"
import { DateFilters, number } from "./adminData"

export type PresetDays = 7 | 30 | 90
export type RangePreset = `${PresetDays}` | "custom"

export const PRESET_OPTIONS: { value: RangePreset; label: string; compareLabel: string }[] = [
  { value: "7", label: "7 ngày qua", compareLabel: "so với 7 ngày trước" },
  { value: "30", label: "30 ngày qua", compareLabel: "so với tháng trước" },
  { value: "90", label: "90 ngày qua", compareLabel: "so với quý trước" },
  { value: "custom", label: "Tùy chỉnh", compareLabel: "so với kỳ trước" },
]

export const analyticsPanel = "min-w-0 rounded-2xl border border-slate-200/90 bg-white shadow-sm"
export const analyticsSelect = "min-h-10 w-full min-w-0 cursor-pointer truncate rounded-xl border border-slate-200 bg-slate-50 px-3 text-sm font-medium text-slate-800 transition hover:bg-white focus:border-brand focus:bg-white focus:outline-none focus:ring-2 focus:ring-brand/15"

type DateRange = { fromDate: string; toDate: string }

export function AnalyticsToolbar({
  preset, range, onPresetChange, onRangeChange, onExport, exporting, canExport, children, note,
}: {
  preset: RangePreset
  range: DateRange
  onPresetChange: (preset: RangePreset) => void
  onRangeChange: (range: DateRange) => void
  onExport: () => void
  exporting: boolean
  canExport: boolean
  children?: ReactNode
  note?: ReactNode
}) {
  const periodLabel = range.fromDate && range.toDate
    ? `${range.fromDate.split("-").reverse().join("/")} – ${range.toDate.split("-").reverse().join("/")}`
    : "Chọn khoảng ngày"
  const exportLabel = exporting ? "Đang xuất báo cáo" : "Xuất báo cáo"
  const hasMultipleFilters = Children.count(children) > 1

  return (
    <section aria-label="Bộ lọc báo cáo" className={`${analyticsPanel} @container mb-5`}>
      <div className="grid grid-cols-[minmax(0,1fr)_auto] items-center gap-x-2.5 gap-y-3 px-4 py-3.5 sm:px-5 @min-[840px]:grid-cols-[auto_minmax(0,1fr)_auto] @min-[840px]:gap-x-5">
        <div className="col-start-1 row-start-1 flex min-w-0 items-center gap-2 @min-[840px]:gap-3">
          <span className="grid size-8 shrink-0 place-items-center rounded-lg bg-blue-50 text-brand ring-1 ring-blue-100 @min-[840px]:size-10 @min-[840px]:rounded-xl">
            <svg viewBox="0 0 24 24" className="size-4.5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <rect x="3" y="4" width="18" height="18" rx="2" />
              <path d="M16 2v4M8 2v4M3 10h18" />
            </svg>
          </span>
          <div className="min-w-0">
            <p className="text-xs font-medium text-slate-600">Kỳ báo cáo</p>
            <p className="mt-0.5 text-xs font-bold text-navy tabular-nums sm:text-sm">{periodLabel}</p>
          </div>
        </div>

        <div className="col-span-2 row-start-2 grid min-w-0 gap-2.5 border-t border-slate-100 pt-3 min-[360px]:grid-cols-2 @min-[540px]:grid-flow-col @min-[540px]:auto-cols-fr @min-[540px]:grid-cols-none @min-[840px]:col-span-1 @min-[840px]:col-start-2 @min-[840px]:row-start-1 @min-[840px]:border-0 @min-[840px]:pt-0">
          <label className={`grid min-w-0 gap-1.5 text-xs font-semibold text-slate-600 ${hasMultipleFilters ? "col-span-full @min-[540px]:col-span-1" : ""}`}>
            Khoảng thời gian
            <select id="analytics-period" value={preset} onChange={(e) => onPresetChange(e.target.value as RangePreset)} className={analyticsSelect}>
              {PRESET_OPTIONS.map((option) => <option key={option.value} value={option.value}>{option.label}</option>)}
            </select>
          </label>
          {children}
        </div>

        <button
          type="button"
          onClick={onExport}
          disabled={exporting || !canExport}
          aria-label={exportLabel}
          title={exportLabel}
          className="col-start-2 row-start-1 inline-flex min-h-10 min-w-10 cursor-pointer items-center justify-center gap-1.5 rounded-xl bg-brand px-2.5 py-2 text-sm font-semibold text-white shadow-sm transition hover:bg-brand-deep focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-brand disabled:cursor-not-allowed disabled:opacity-50 sm:px-4 @min-[840px]:col-start-3 @min-[840px]:self-end"
        >
          <svg viewBox="0 0 24 24" className="size-4 shrink-0" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
            <path d="M4 15v4a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-4M12 4v12m-4-4 4 4 4-4" />
          </svg>
          <span className="hidden min-[360px]:inline sm:hidden">{exporting ? "Xuất…" : "Xuất"}</span>
          <span className="hidden sm:inline">{exporting ? "Đang xuất…" : "Xuất báo cáo"}</span>
        </button>
      </div>

      {(preset === "custom" || note) && (
        <div className="space-y-3 border-t border-slate-100 px-4 py-3 sm:px-5">
          {preset === "custom" && (
            <DateFilters fromDate={range.fromDate} toDate={range.toDate} onChange={onRangeChange} />
          )}
          {note && <p className="text-xs leading-relaxed text-slate-600">{note}</p>}
        </div>
      )}
    </section>
  )
}

export type TrendDirection = "up" | "down" | "flat"

export interface TrendDelta {
  direction: TrendDirection
  text: string
}

export function shiftIsoDate(isoDate: string, deltaDays: number): string {
  const d = new Date(`${isoDate}T00:00:00Z`)
  if (Number.isNaN(d.getTime())) return isoDate
  d.setUTCDate(d.getUTCDate() + deltaDays)
  return d.toISOString().slice(0, 10)
}

export function diffDaysInclusive(fromDate: string, toDate: string): number {
  const from = new Date(`${fromDate}T00:00:00Z`).getTime()
  const to = new Date(`${toDate}T00:00:00Z`).getTime()
  if (Number.isNaN(from) || Number.isNaN(to) || to < from) return 1
  return Math.round((to - from) / 86_400_000) + 1
}

export function getPreviousPeriod(fromDate: string, toDate: string) {
  const days = diffDaysInclusive(fromDate, toDate)
  const prevTo = shiftIsoDate(fromDate, -1)
  const prevFrom = shiftIsoDate(prevTo, -(days - 1))
  return { fromDate: prevFrom, toDate: prevTo }
}

export function formatShortDate(isoDate: string): string {
  const parts = isoDate.split("-")
  return parts.length === 3 ? `${parts[2]}/${parts[1]}` : isoDate
}

export function formatPercent(value: number, digits = 1): string {
  return `${value.toLocaleString("vi-VN", {
    minimumFractionDigits: digits,
    maximumFractionDigits: digits,
  })}%`
}

export function computePercentTrend(current: number, previous: number | null | undefined): TrendDelta {
  if (previous == null) return { direction: "flat", text: "—" }
  if (previous === 0) {
    if (current === 0) return { direction: "flat", text: "0,0%" }
    return { direction: "up", text: `+${number(current)} mới` }
  }
  const pct = ((current - previous) / previous) * 100
  if (Math.abs(pct) < 0.05) return { direction: "flat", text: "0,0%" }
  const sign = pct > 0 ? "+" : ""
  return {
    direction: pct > 0 ? "up" : "down",
    text: `${sign}${pct.toLocaleString("vi-VN", {
      minimumFractionDigits: 1,
      maximumFractionDigits: 1,
    })}%`,
  }
}

export function computePointsTrend(current: number, previous: number | null | undefined): TrendDelta {
  if (previous == null) return { direction: "flat", text: "—" }
  const diff = current - previous
  if (Math.abs(diff) < 0.05) return { direction: "flat", text: "0,0 điểm" }
  const sign = diff > 0 ? "+" : ""
  return {
    direction: diff > 0 ? "up" : "down",
    text: `${sign}${diff.toLocaleString("vi-VN", {
      minimumFractionDigits: 1,
      maximumFractionDigits: 1,
    })} điểm`,
  }
}

export function computeYAxisTicks(maxVal: number, segments = 5): { maxTick: number; ticks: number[] } {
  if (maxVal <= 0) {
    return { maxTick: 5, ticks: [0, 1, 2, 3, 4, 5] }
  }
  const roughStep = maxVal / segments
  const magnitude = 10 ** Math.floor(Math.log10(roughStep))
  const normalized = roughStep / magnitude
  const niceNormalized =
    normalized <= 1 ? 1 : normalized <= 2 ? 2 : normalized <= 2.5 ? 2.5 : normalized <= 5 ? 5 : 10
  let step = Math.max(1, Math.ceil(niceNormalized * magnitude))
  let maxTick = step * segments
  while (maxTick < maxVal) {
    step += Math.max(1, magnitude)
    maxTick = step * segments
  }
  const ticks = Array.from({ length: segments + 1 }, (_, i) => Math.round(i * step))
  return { maxTick: ticks[ticks.length - 1], ticks }
}

export function useChartWidth(minimumWidth: number) {
  const containerRef = useRef<HTMLElement>(null)
  const [availableWidth, setAvailableWidth] = useState(0)

  useLayoutEffect(() => {
    const container = containerRef.current
    if (!container) return

    const observer = new ResizeObserver(([entry]) => setAvailableWidth(Math.floor(entry.contentRect.width)))
    observer.observe(container)
    return () => observer.disconnect()
  }, [])

  return { containerRef, width: Math.max(availableWidth, minimumWidth) }
}

export function topRoundedBarPath(x: number, y: number, w: number, h: number, r: number): string {
  if (h <= 0) return ""
  const radius = Math.min(r, w / 2, h)
  return [
    `M ${x} ${y + h}`,
    `L ${x} ${y + radius}`,
    `Q ${x} ${y} ${x + radius} ${y}`,
    `L ${x + w - radius} ${y}`,
    `Q ${x + w} ${y} ${x + w} ${y + radius}`,
    `L ${x + w} ${y + h}`,
    "Z",
  ].join(" ")
}

export function mondayOfIsoDate(isoDate: string): string | null {
  const d = new Date(`${isoDate}T00:00:00Z`)
  if (Number.isNaN(d.getTime())) return null
  const offset = (d.getUTCDay() + 6) % 7
  d.setUTCDate(d.getUTCDate() - offset)
  return d.toISOString().slice(0, 10)
}

const KPI_TONES = {
  blue: "bg-blue-50 text-blue-700 ring-blue-100",
  violet: "bg-violet-50 text-violet-700 ring-violet-100",
  teal: "bg-teal-50 text-teal-700 ring-teal-100",
  amber: "bg-amber-50 text-amber-800 ring-amber-100",
} as const

export function KpiStatCard({
  label,
  value,
  trend,
  compareLabel,
  note,
  icon,
  tone = "blue",
}: {
  label: string
  value: string
  trend?: TrendDelta
  compareLabel?: string
  note?: string
  icon: ReactNode
  tone?: keyof typeof KPI_TONES
}) {
  const trendTone =
    trend?.direction === "up"
      ? "bg-emerald-50 text-emerald-800"
      : trend?.direction === "down"
        ? "bg-rose-50 text-rose-700"
        : "bg-slate-100 text-slate-600"

  return (
    <div className={`${analyticsPanel} flex flex-col p-3.5 sm:p-4`}>
      <div className="flex min-h-9 items-center justify-between gap-2.5">
        <p className="text-xs font-semibold leading-snug text-slate-600 sm:text-sm">{label}</p>
        <span className={`grid size-9 shrink-0 place-items-center rounded-xl ring-1 ring-inset ${KPI_TONES[tone]}`}>{icon}</span>
      </div>
      <p className="mt-2.5 font-display text-2xl leading-none font-bold tracking-tight text-navy tabular-nums sm:text-[32px]">{value}</p>
      {trend ? (
        <div className="mt-3 flex flex-wrap items-center gap-x-2 gap-y-1 text-xs">
          <span className={`inline-flex items-center gap-0.5 rounded-md px-1.5 py-0.5 font-semibold tabular-nums ${trendTone}`}>
            <TrendArrow direction={trend.direction} />
            {trend.text}
          </span>
          {compareLabel && trend.text !== "—" && <span className="text-[11px] leading-snug text-slate-600">{compareLabel}</span>}
        </div>
      ) : note ? (
        <p className="mt-3 text-xs leading-snug text-slate-600">{note}</p>
      ) : null}
    </div>
  )
}

export function TrendArrow({ direction }: { direction: TrendDirection }) {
  if (direction === "up") {
    return (
      <svg viewBox="0 0 20 20" className="size-4 shrink-0 text-emerald-700" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
        <polyline points="3 14 8 9 11 12 17 6" />
        <polyline points="13 6 17 6 17 10" />
      </svg>
    )
  }
  if (direction === "down") {
    return (
      <svg viewBox="0 0 20 20" className="size-4 shrink-0 text-rose-600" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
        <polyline points="3 6 8 11 11 8 17 14" />
        <polyline points="13 14 17 14 17 10" />
      </svg>
    )
  }
  return (
    <svg viewBox="0 0 20 20" className="size-4 shrink-0 text-slate-400" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      <line x1="4" y1="10" x2="16" y2="10" />
    </svg>
  )
}
