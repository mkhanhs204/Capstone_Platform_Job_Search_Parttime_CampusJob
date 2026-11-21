import type { ReactNode } from "react"
import { number } from "./adminData"

export type PresetDays = 7 | 30 | 90
export type RangePreset = `${PresetDays}` | "custom"

export const PRESET_OPTIONS: { value: RangePreset; label: string; compareLabel: string }[] = [
  { value: "7", label: "7 ngày qua", compareLabel: "so với 7 ngày trước" },
  { value: "30", label: "30 ngày qua", compareLabel: "so với tháng trước" },
  { value: "90", label: "90 ngày qua", compareLabel: "so với quý trước" },
  { value: "custom", label: "Tùy chỉnh", compareLabel: "so với kỳ trước" },
]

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

export function KpiStatCard({
  label,
  value,
  trend,
  compareLabel,
  note,
  noteIcon,
  icon,
}: {
  label: string
  value: string
  trend?: TrendDelta
  compareLabel?: string
  note?: string
  noteIcon?: ReactNode
  icon: ReactNode
}) {
  const trendColor =
    trend?.direction === "up"
      ? "text-emerald-700"
      : trend?.direction === "down"
        ? "text-rose-600"
        : "text-slate-500"

  return (
    <div className="flex items-start gap-3.5 rounded-2xl border border-slate-200/90 bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
      <span className="grid size-11 shrink-0 place-items-center rounded-xl bg-slate-100 text-slate-700">
        {icon}
      </span>
      <div className="min-w-0 flex-1">
        <p className="truncate text-xs font-medium text-slate-500">{label}</p>
        <p className="mt-1 font-display text-2xl font-bold tracking-tight text-slate-900 tabular-nums sm:text-[28px] sm:leading-8">
          {value}
        </p>
        {trend ? (
          <p className="mt-1.5 flex items-center gap-1 text-xs">
            {trend.direction === "up" && (
              <svg viewBox="0 0 16 16" className={`size-3.5 shrink-0 ${trendColor}`} fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <path d="m4 10 4-4 4 4" />
              </svg>
            )}
            {trend.direction === "down" && (
              <svg viewBox="0 0 16 16" className={`size-3.5 shrink-0 ${trendColor}`} fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <path d="m4 6 4 4 4-4" />
              </svg>
            )}
            <span className={`font-semibold tabular-nums ${trendColor}`}>{trend.text}</span>
            {compareLabel && <span className="truncate text-slate-400">{compareLabel}</span>}
          </p>
        ) : note ? (
          <p className="mt-1.5 flex items-center gap-1.5 text-xs text-slate-500">
            {noteIcon}
            <span className="truncate font-medium">{note}</span>
          </p>
        ) : null}
      </div>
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
