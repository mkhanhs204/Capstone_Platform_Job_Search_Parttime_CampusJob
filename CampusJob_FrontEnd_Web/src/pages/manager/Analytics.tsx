import { useMemo, useState, type ReactNode } from "react"
import { adminApi, type AnalyticsActivityPoint, type OperationalStatisticsData } from "../../api/admin"
import {
  DataState,
  DateFilters,
  EmptyData,
  dateRange,
  dateTime,
  number,
  useAdminQuery,
  vietnamDate,
} from "../../components/adminData"
import {
  KpiStatCard,
  PRESET_OPTIONS,
  TrendArrow,
  computePercentTrend,
  computePointsTrend,
  computeYAxisTicks,
  formatPercent,
  formatShortDate,
  getPreviousPeriod,
  mondayOfIsoDate,
  shiftIsoDate,
  topRoundedBarPath,
  type RangePreset,
  type TrendDelta,
  type TrendDirection,
} from "../../components/analyticsShared"
import JobPerformanceTab from "../../components/JobPerformanceTab"
import { ManagerShell } from "../../components/manager"
import { validateDateRange } from "../../utils/formValidation"

type AnalyticsTab = "operations" | "performance"

const ROLE_OPTIONS = [
  { value: "", label: "Tất cả" },
  { value: "JOBSEEKER", label: "Sinh viên" },
  { value: "RECRUITER", label: "Nhà tuyển dụng" },
]

const REPORT_TYPE_ORDER = ["JOB", "USER", "POST", "REVIEW", "COMMENT", "APPLICATION"] as const

const REPORT_TYPE_LABELS: Record<string, string> = {
  JOB: "Tin tuyển dụng",
  USER: "Người dùng",
  POST: "Bài cộng đồng",
  REVIEW: "Đánh giá",
  COMMENT: "Bình luận",
  APPLICATION: "Đơn ứng tuyển",
}

function groupActivityByWeek(activity: AnalyticsActivityPoint[]): AnalyticsActivityPoint[] {
  const buckets = new Map<string, AnalyticsActivityPoint>()
  for (const row of activity) {
    const monday = mondayOfIsoDate(row.date)
    if (!monday) continue
    const existing = buckets.get(monday)
    if (!existing) {
      buckets.set(monday, { ...row, date: monday })
    } else {
      existing.newUsers += row.newUsers
      existing.jobsPosted += row.jobsPosted
      existing.applications += row.applications
      existing.completedApplications += row.completedApplications
      existing.reportsCreated += row.reportsCreated
      existing.transactions += row.transactions
      existing.revenue += row.revenue
    }
  }
  return Array.from(buckets.values()).sort((a, b) => a.date.localeCompare(b.date))
}

interface WeeklyBarPoint {
  label: string
  rangeText: string
  value: number
}

function buildWeeklySeries(
  stats: OperationalStatisticsData,
  field: "newUsers" | "applications",
): WeeklyBarPoint[] {
  const source =
    stats.weeklyActivity && stats.weeklyActivity.length > 0
      ? [...stats.weeklyActivity].sort((a, b) => a.date.localeCompare(b.date))
      : groupActivityByWeek(stats.activity ?? [])

  return source.map((week, idx) => {
    const rawStart = week.date
    const rawEnd = shiftIsoDate(rawStart, 6)
    const start = rawStart < stats.period.fromDate ? stats.period.fromDate : rawStart
    const end = rawEnd > stats.period.toDate ? stats.period.toDate : rawEnd
    return {
      label: `T${idx + 1}`,
      rangeText: `${formatShortDate(start)} – ${formatShortDate(end)}`,
      value: week[field],
    }
  })
}

function getBarTone(value: number, maxVal: number): string {
  if (maxVal <= 0 || value <= 0) return "#e2e8f0"
  const ratio = value / maxVal
  if (ratio >= 0.85) return "#3f4756"
  if (ratio >= 0.65) return "#8d95a3"
  if (ratio >= 0.45) return "#c7cdd7"
  if (ratio >= 0.25) return "#dce1e8"
  return "#e7eaef"
}

function WeeklyBarChart({
  title,
  icon,
  rows,
  unitLabel,
}: {
  title: string
  icon: ReactNode
  rows: WeeklyBarPoint[]
  unitLabel: string
}) {
  const [hoveredIdx, setHoveredIdx] = useState<number | null>(null)
  const maxVal = Math.max(0, ...rows.map((r) => r.value))
  const { maxTick, ticks } = computeYAxisTicks(maxVal, 5)
  const total = rows.reduce((sum, r) => sum + r.value, 0)

  const showSubdates = rows.length <= 6
  const chartWidth = 540
  const chartHeight = showSubdates ? 242 : 230
  const padLeft = 46
  const padRight = 14
  const padTop = 26
  const padBottom = showSubdates ? 40 : 30
  const plotW = chartWidth - padLeft - padRight
  const plotH = chartHeight - padTop - padBottom

  const barCount = Math.max(1, rows.length)
  const slotW = plotW / barCount
  const barW = Math.min(64, Math.max(18, slotW * 0.68))
  const hovered = hoveredIdx !== null ? rows[hoveredIdx] : null

  return (
    <section className="rounded-2xl border border-slate-200/90 bg-white p-5 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
      <div className="mb-4 flex items-center justify-between gap-3">
        <div className="flex items-center gap-2.5">
          <span className="grid size-8 place-items-center rounded-lg bg-slate-100 text-slate-700">
            {icon}
          </span>
          <h2 className="font-display text-[15px] font-bold text-slate-900">{title}</h2>
        </div>
        <span className="text-xs font-medium text-slate-500">
          Tổng: <b className="font-semibold text-slate-800">{number(total)}</b>
        </span>
      </div>

      {rows.length === 0 ? (
        <EmptyData>Chưa có dữ liệu trong khoảng thời gian đã chọn.</EmptyData>
      ) : (
        <div className="relative">
          {hovered && (
            <div className="pointer-events-none absolute -top-1 right-1 z-10 rounded-lg border border-slate-200 bg-slate-900 px-2.5 py-1 text-xs font-medium text-white shadow-sm">
              <span>{hovered.label}</span>
              <span className="mx-1 text-slate-400">({hovered.rangeText}):</span>
              <b>
                {number(hovered.value)} {unitLabel}
              </b>
            </div>
          )}

          <svg
            viewBox={`0 0 ${chartWidth} ${chartHeight}`}
            className="h-56 w-full select-none overflow-visible"
            role="img"
            aria-label={title}
          >
            {ticks.map((tick) => {
              const y = padTop + plotH - (tick / maxTick) * plotH
              return (
                <g key={tick}>
                  <line
                    x1={padLeft}
                    x2={chartWidth - padRight}
                    y1={y}
                    y2={y}
                    stroke={tick === 0 ? "#cbd5e1" : "#f1f5f9"}
                    strokeWidth={1}
                  />
                  <text
                    x={padLeft - 8}
                    y={y + 4}
                    textAnchor="end"
                    className="fill-slate-400 text-[11px] font-medium tabular-nums"
                  >
                    {number(tick)}
                  </text>
                </g>
              )
            })}

            {rows.map((row, i) => {
              const cx = padLeft + i * slotW + slotW / 2
              return (
                <line
                  key={`v-${row.label}-${i}`}
                  x1={cx}
                  x2={cx}
                  y1={padTop}
                  y2={padTop + plotH}
                  stroke="#f8fafc"
                  strokeWidth={1}
                />
              )
            })}

            {rows.map((row, i) => {
              const cx = padLeft + i * slotW + slotW / 2
              const x = cx - barW / 2
              const rawH = (row.value / maxTick) * plotH
              const h = row.value > 0 ? Math.max(4, rawH) : 2
              const y = padTop + plotH - h
              const isHovered = hoveredIdx === i
              const fill = isHovered ? "#1d4ed8" : getBarTone(row.value, maxVal)
              const showValue = rows.length <= 10 || isHovered || row.value === maxVal

              return (
                <g
                  key={row.label + row.rangeText}
                  onMouseEnter={() => setHoveredIdx(i)}
                  onMouseLeave={() => setHoveredIdx(null)}
                  className="cursor-pointer"
                >
                  <rect
                    x={padLeft + i * slotW}
                    y={padTop}
                    width={slotW}
                    height={plotH + padBottom}
                    fill="transparent"
                  />
                  <path
                    d={topRoundedBarPath(x, y, barW, h, 5)}
                    fill={fill}
                    className="transition-colors duration-150"
                  >
                    <title>{`${row.label} (${row.rangeText}): ${number(row.value)} ${unitLabel}`}</title>
                  </path>
                  {showValue && (
                    <text
                      x={cx}
                      y={y - 6}
                      textAnchor="middle"
                      className={`text-[11px] font-semibold tabular-nums ${
                        isHovered ? "fill-brand" : "fill-slate-600"
                      }`}
                    >
                      {number(row.value)}
                    </text>
                  )}
                  <text
                    x={cx}
                    y={padTop + plotH + 17}
                    textAnchor="middle"
                    className={`text-[11px] font-semibold ${
                      isHovered ? "fill-slate-900" : "fill-slate-500"
                    }`}
                  >
                    {row.label}
                  </text>
                  {showSubdates && (
                    <text
                      x={cx}
                      y={padTop + plotH + 31}
                      textAnchor="middle"
                      className="fill-slate-400 text-[9.5px] font-medium tabular-nums"
                    >
                      {row.rangeText.replace(/\s+/g, "")}
                    </text>
                  )}
                </g>
              )
            })}
          </svg>
        </div>
      )}
    </section>
  )
}

function OperationalStatisticsTab() {
  const [preset, setPreset] = useState<RangePreset>("30")
  const [range, setRange] = useState(() => dateRange(30))
  const [role, setRole] = useState("")
  const [exporting, setExporting] = useState(false)
  const [exportError, setExportError] = useState("")

  const datesValid = Object.keys(validateDateRange(range, vietnamDate())).length === 0
  const prevRange = useMemo(() => getPreviousPeriod(range.fromDate, range.toDate), [range.fromDate, range.toDate])

  const query = useAdminQuery(
    async (signal) => {
      if (!datesValid) throw new Error("Vui lòng chọn khoảng ngày hợp lệ để xem phân tích.")
      const [stats, prevStats] = await Promise.all([
        adminApi.operationalStatistics({ ...range, role: role || undefined }, signal),
        adminApi
          .operationalStatistics({ ...prevRange, role: role || undefined }, signal)
          .catch(() => null),
      ])
      return { stats, prevStats }
    },
    [range.fromDate, range.toDate, prevRange.fromDate, prevRange.toDate, role],
  )

  const data = datesValid ? query.data : null
  const compareLabel =
    PRESET_OPTIONS.find((opt) => opt.value === preset)?.compareLabel ?? "so với kỳ trước"

  const handlePresetChange = (value: RangePreset) => {
    setPreset(value)
    if (value !== "custom") {
      setRange(dateRange(Number(value)))
    }
  }

  const handleExport = async () => {
    if (!datesValid) return
    setExporting(true)
    setExportError("")
    try {
      const blob = await adminApi.operationalStatisticsExport({
        ...range,
        role: role || undefined,
      })
      const url = window.URL.createObjectURL(blob)
      const a = document.createElement("a")
      a.href = url
      a.download = `operational-statistics-${range.fromDate}-${range.toDate}.csv`
      document.body.appendChild(a)
      a.click()
      a.remove()
      window.URL.revokeObjectURL(url)
    } catch (err) {
      setExportError(err instanceof Error ? err.message : "Không thể xuất tệp báo cáo.")
    } finally {
      setExporting(false)
    }
  }

  const weeklyNewUsers = useMemo(
    () => (data ? buildWeeklySeries(data.stats, "newUsers") : []),
    [data],
  )
  const weeklyApplications = useMemo(
    () => (data ? buildWeeklySeries(data.stats, "applications") : []),
    [data],
  )

  const reportRows = useMemo(() => {
    if (!data) return []
    const currentMap = new Map<string, number>()
    for (const item of data.stats.reportDistribution ?? []) {
      const key = (item.targetType ?? "").toUpperCase()
      if (key) currentMap.set(key, item.count)
    }
    const prevMap = new Map<string, number>()
    for (const item of data.prevStats?.reportDistribution ?? []) {
      const key = (item.targetType ?? "").toUpperCase()
      if (key) prevMap.set(key, item.count)
    }

    const keys = new Set<string>([
      ...Array.from(currentMap.keys()).filter((k) => (currentMap.get(k) ?? 0) > 0),
      ...Array.from(prevMap.keys()).filter((k) => (prevMap.get(k) ?? 0) > 0),
    ])

    const rows = Array.from(keys).map((key) => ({
      key,
      label: REPORT_TYPE_LABELS[key] ?? key,
      count: currentMap.get(key) ?? 0,
      prevCount: data.prevStats ? (prevMap.get(key) ?? 0) : null,
    }))

    const total = rows.reduce((sum, r) => sum + r.count, 0)

    return rows
      .sort((a, b) => {
        if (b.count !== a.count) return b.count - a.count
        const idxA = REPORT_TYPE_ORDER.indexOf(a.key as (typeof REPORT_TYPE_ORDER)[number])
        const idxB = REPORT_TYPE_ORDER.indexOf(b.key as (typeof REPORT_TYPE_ORDER)[number])
        return (idxA === -1 ? 99 : idxA) - (idxB === -1 ? 99 : idxB)
      })
      .map((row) => ({
        ...row,
        share: total > 0 ? (row.count * 100) / total : 0,
        trend: computePercentTrend(row.count, row.prevCount),
      }))
  }, [data])

  const activeUsersTrend: TrendDelta = useMemo(() => {
    if (!data) return { direction: "flat", text: "—" }
    const previousActiveUsers = data.stats.previousActiveUsers ?? data.prevStats?.activeUsers
    return computePercentTrend(data.stats.activeUsers, previousActiveUsers)
  }, [data])

  const jobsTrend: TrendDelta = useMemo(
    () =>
      data
        ? computePercentTrend(data.stats.jobsPosted, data.prevStats?.jobsPosted)
        : { direction: "flat", text: "—" },
    [data],
  )

  const applicationsTrend: TrendDelta = useMemo(
    () =>
      data
        ? computePercentTrend(data.stats.applications, data.prevStats?.applications)
        : { direction: "flat", text: "—" },
    [data],
  )

  const completionTrend: TrendDelta = useMemo(
    () =>
      data
        ? computePointsTrend(data.stats.completionRate, data.prevStats?.completionRate)
        : { direction: "flat" as TrendDirection, text: "—" },
    [data],
  )

  return (
    <>
      {/* Top Filter Bar */}
      <div className="mb-5 rounded-2xl border border-slate-200/90 bg-white px-5 py-3.5 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
        <div className="flex flex-wrap items-center justify-between gap-4">
          <div className="flex flex-wrap items-center gap-6">
            <div className="flex items-center gap-3">
              <span className="grid size-10 shrink-0 place-items-center rounded-xl bg-slate-100 text-slate-700">
                <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <rect x="3" y="4" width="18" height="18" rx="2" />
                  <path d="M16 2v4M8 2v4M3 10h18" />
                </svg>
              </span>
              <div className="grid gap-1">
                <label htmlFor="analytics-period" className="text-xs font-medium text-slate-500">
                  Khoảng thời gian
                </label>
                <select
                  id="analytics-period"
                  value={preset}
                  onChange={(e) => handlePresetChange(e.target.value as RangePreset)}
                  className="min-w-[170px] rounded-lg border border-slate-200 bg-white px-3 py-1.5 text-sm font-medium text-slate-800 focus:border-brand focus:outline-none cursor-pointer"
                >
                  {PRESET_OPTIONS.map((opt) => (
                    <option key={opt.value} value={opt.value}>
                      {opt.label}
                    </option>
                  ))}
                </select>
              </div>
            </div>

            <div className="hidden h-10 w-px bg-slate-200 sm:block" aria-hidden="true" />

            <div className="flex items-center gap-3">
              <span className="grid size-10 shrink-0 place-items-center rounded-xl bg-slate-100 text-slate-700">
                <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2" />
                  <circle cx="9" cy="7" r="4" />
                  <path d="M22 21v-2a4 4 0 0 0-3-3.87" />
                  <path d="M16 3.13a4 4 0 0 1 0 7.75" />
                </svg>
              </span>
              <div className="grid gap-1">
                <label htmlFor="analytics-role" className="text-xs font-medium text-slate-500">
                  Vai trò
                </label>
                <select
                  id="analytics-role"
                  aria-label="Lọc vai trò phân tích"
                  value={role}
                  onChange={(e) => setRole(e.target.value)}
                  className="min-w-[170px] rounded-lg border border-slate-200 bg-white px-3 py-1.5 text-sm font-medium text-slate-800 focus:border-brand focus:outline-none cursor-pointer"
                >
                  {ROLE_OPTIONS.map((opt) => (
                    <option key={opt.value} value={opt.value}>
                      {opt.label}
                    </option>
                  ))}
                </select>
              </div>
            </div>
          </div>

          <button
            type="button"
            onClick={() => void handleExport()}
            disabled={exporting || !data}
            className="inline-flex items-center gap-2 rounded-xl border border-slate-200 bg-white px-4 py-2 text-sm font-semibold text-slate-800 shadow-2xs transition hover:border-slate-300 hover:bg-slate-50 disabled:cursor-not-allowed disabled:opacity-50 cursor-pointer"
          >
            <svg viewBox="0 0 24 24" className="size-4 text-slate-700" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4" />
              <polyline points="7 10 12 15 17 10" />
              <line x1="12" y1="15" x2="12" y2="3" />
            </svg>
            {exporting ? "Đang xuất…" : "Xuất báo cáo"}
          </button>
        </div>

        {preset === "custom" && (
          <div className="mt-3.5 border-t border-slate-100 pt-3.5">
            <DateFilters fromDate={range.fromDate} toDate={range.toDate} onChange={setRange} />
          </div>
        )}

        {role && (
          <p className="mt-3 border-t border-slate-100 pt-2.5 text-xs text-slate-500">
            Bộ lọc vai trò (<b className="font-semibold text-slate-700">{ROLE_OPTIONS.find((r) => r.value === role)?.label}</b>) áp dụng cho chỉ số{" "}
            <b className="font-medium text-slate-700">Người dùng hoạt động</b> và <b className="font-medium text-slate-700">Người dùng mới theo tuần</b>; các số liệu tin đăng, ứng tuyển và báo cáo phản ánh toàn sàn.
          </p>
        )}
      </div>

      {exportError && (
        <div role="alert" className="mb-4 rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-700">
          {exportError}
        </div>
      )}

      <DataState loading={query.loading} error={query.error} retry={query.reload} />

      {data && (
        <div className="space-y-5">
          <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <KpiStatCard
              label="Người dùng hoạt động"
              value={number(data.stats.activeUsers)}
              trend={activeUsersTrend}
              compareLabel={compareLabel}
              icon={
                <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2" />
                  <circle cx="9" cy="7" r="4" />
                  <path d="M22 21v-2a4 4 0 0 0-3-3.87" />
                  <path d="M16 3.13a4 4 0 0 1 0 7.75" />
                </svg>
              }
            />
            <KpiStatCard
              label="Tin được đăng"
              value={number(data.stats.jobsPosted)}
              trend={jobsTrend}
              compareLabel={compareLabel}
              icon={
                <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z" />
                  <polyline points="14 2 14 8 20 8" />
                  <line x1="16" y1="13" x2="8" y2="13" />
                  <line x1="16" y1="17" x2="8" y2="17" />
                </svg>
              }
            />
            <KpiStatCard
              label="Đơn ứng tuyển"
              value={number(data.stats.applications)}
              trend={applicationsTrend}
              compareLabel={compareLabel}
              icon={
                <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <line x1="22" y1="2" x2="11" y2="13" />
                  <polygon points="22 2 15 22 11 13 2 9 22 2" />
                </svg>
              }
            />
            <KpiStatCard
              label="Tỷ lệ hoàn thành"
              value={formatPercent(data.stats.completionRate)}
              trend={completionTrend}
              compareLabel={compareLabel}
              icon={
                <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <path d="M21.21 15.89A10 10 0 1 1 8 2.83" />
                  <path d="M22 12A10 10 0 0 0 12 2v10z" />
                </svg>
              }
            />
          </div>

          <div className="grid gap-5 lg:grid-cols-2">
            <WeeklyBarChart
              title="Người dùng mới theo tuần"
              rows={weeklyNewUsers}
              unitLabel="người dùng"
              icon={
                <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <path d="M3 3v18h18" />
                  <rect x="7" y="10" width="3" height="7" rx="0.5" fill="currentColor" />
                  <rect x="12" y="6" width="3" height="11" rx="0.5" fill="currentColor" />
                  <rect x="17" y="13" width="3" height="4" rx="0.5" fill="currentColor" />
                </svg>
              }
            />
            <WeeklyBarChart
              title="Đơn ứng tuyển theo tuần"
              rows={weeklyApplications}
              unitLabel="đơn"
              icon={
                <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <path d="M3 3v18h18" />
                  <rect x="7" y="10" width="3" height="7" rx="0.5" fill="currentColor" />
                  <rect x="12" y="6" width="3" height="11" rx="0.5" fill="currentColor" />
                  <rect x="17" y="13" width="3" height="4" rx="0.5" fill="currentColor" />
                </svg>
              }
            />
          </div>

          <section className="overflow-hidden rounded-2xl border border-slate-200/90 bg-white shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
            <div className="flex items-center justify-between gap-3 px-5 py-4">
              <div className="flex items-center gap-2.5">
                <span className="grid size-8 place-items-center rounded-lg bg-slate-100 text-slate-700">
                  <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z" />
                    <polyline points="14 2 14 8 20 8" />
                    <line x1="16" y1="13" x2="8" y2="13" />
                    <line x1="16" y1="17" x2="8" y2="17" />
                  </svg>
                </span>
                <h2 className="font-display text-[15px] font-bold text-slate-900">
                  Phân bố báo cáo vi phạm
                </h2>
              </div>
              <div className="flex items-center gap-4">
                <span className="text-xs font-medium text-slate-500">
                  Tổng: <b className="font-semibold text-slate-800">{number(data.stats.reportsCreated)}</b> báo cáo
                </span>
                <a
                  href="/manager/reports"
                  className="inline-flex items-center gap-1 text-xs font-semibold text-brand hover:underline"
                >
                  Xử lý báo cáo
                  <svg viewBox="0 0 20 20" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <path d="M5 10h10M11 6l4 4-4 4" />
                  </svg>
                </a>
              </div>
            </div>

            {reportRows.length > 0 ? (
              <div className="overflow-x-auto px-5 pb-4">
                <table className="w-full min-w-[540px] border-collapse text-left text-sm">
                  <thead>
                    <tr className="border-y border-slate-200/90 bg-slate-50/70 text-xs font-semibold text-slate-600">
                      <th className="px-3 py-2.5">Loại</th>
                      <th className="px-3 py-2.5">Số lượng</th>
                      <th className="px-3 py-2.5">Tỷ lệ</th>
                      <th className="px-3 py-2.5">Xu hướng</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100">
                    {reportRows.map((row) => (
                      <tr key={row.key} className="transition-colors hover:bg-slate-50/60">
                        <td className="px-3 py-3 font-medium text-slate-800">{row.label}</td>
                        <td className="px-3 py-3 tabular-nums text-slate-700">{number(row.count)}</td>
                        <td className="px-3 py-3 tabular-nums text-slate-700">{formatPercent(row.share)}</td>
                        <td className="px-3 py-3">
                          <span className="inline-flex items-center gap-1.5 font-medium tabular-nums">
                            <TrendArrow direction={row.trend.direction} />
                            <span
                              className={
                                row.trend.direction === "up"
                                  ? "text-emerald-700"
                                  : row.trend.direction === "down"
                                    ? "text-rose-600"
                                    : "text-slate-500"
                              }
                            >
                              {row.trend.text}
                            </span>
                          </span>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            ) : (
              <EmptyData>Chưa có báo cáo vi phạm nào trong khoảng thời gian đã chọn.</EmptyData>
            )}
          </section>

          <section className="flex flex-wrap items-center justify-between gap-4 rounded-2xl border border-slate-200/90 bg-white px-5 py-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
            <div className="flex flex-wrap items-center gap-6">
              <div className="flex items-center gap-3">
                <span className="grid size-9 shrink-0 place-items-center rounded-xl bg-slate-100 text-slate-700">
                  <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <rect x="2" y="5" width="20" height="14" rx="2" />
                    <line x1="2" y1="10" x2="22" y2="10" />
                  </svg>
                </span>
                <div>
                  <p className="text-xs font-medium text-slate-500">Doanh thu gói tin</p>
                  <p className="font-display text-lg font-bold text-slate-900 tabular-nums">
                    {number(data.stats.revenue)}đ
                  </p>
                </div>
              </div>
              <div className="hidden h-8 w-px bg-slate-200 sm:block" aria-hidden="true" />
              <div className="text-xs text-slate-600">
                <span className="block text-slate-400">Giao dịch trong kỳ</span>
                <b className="font-semibold text-slate-800 tabular-nums">
                  {number(data.stats.paidTransactions)}/{number(data.stats.transactions)} đơn PAID
                </b>
              </div>
            </div>
            <a
              href="/manager/tx"
              className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-3.5 py-2 text-xs font-semibold text-slate-700 transition hover:border-slate-300 hover:bg-slate-50"
            >
              Xem giao dịch
              <svg viewBox="0 0 20 20" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <path d="M5 10h10M11 6l4 4-4 4" />
              </svg>
            </a>
          </section>

          <p className="text-xs text-slate-400">
            Kỳ {formatShortDate(data.stats.period.fromDate)} – {formatShortDate(data.stats.period.toDate)} · Cập nhật lúc{" "}
            {dateTime(data.stats.generatedAtUtc)}.
          </p>
        </div>
      )}
    </>
  )
}

export default function Analytics() {
  const [tab, setTab] = useState<AnalyticsTab>("operations")

  return (
    <ManagerShell
      active="analytics"
      title="Phân tích vận hành"
      intro="Số liệu tổng hợp trực tiếp từ người dùng, tin tuyển dụng, đơn ứng tuyển và báo cáo vi phạm theo kỳ."
      bgClass="bg-[#f8f9fb]"
      compactHeader
      action={
        <div
          role="tablist"
          aria-label="Chế độ xem phân tích"
          className="inline-flex rounded-xl border border-slate-200/90 bg-white p-1 shadow-2xs"
        >
          <button
            type="button"
            role="tab"
            aria-selected={tab === "operations"}
            onClick={() => setTab("operations")}
            className={`rounded-lg px-3.5 py-1.5 text-xs font-semibold transition cursor-pointer ${
              tab === "operations"
                ? "bg-brand text-white shadow-2xs"
                : "text-slate-600 hover:text-slate-900"
            }`}
          >
            Thống kê vận hành
          </button>
          <button
            type="button"
            role="tab"
            aria-selected={tab === "performance"}
            onClick={() => setTab("performance")}
            className={`rounded-lg px-3.5 py-1.5 text-xs font-semibold transition cursor-pointer ${
              tab === "performance"
                ? "bg-brand text-white shadow-2xs"
                : "text-slate-600 hover:text-slate-900"
            }`}
          >
            Hiệu quả tin tuyển dụng
          </button>
        </div>
      }
    >
      {tab === "operations" ? <OperationalStatisticsTab /> : <JobPerformanceTab />}
    </ManagerShell>
  )
}
