import { useMemo, useState } from "react"
import { adminApi, type AnalyticsActivityPoint, type OperationalStatisticsData } from "../../api/admin"
import {
  DataState,
  EmptyData,
  dateRange,
  dateTime,
  number,
  useAdminQuery,
  vietnamDate,
} from "../../components/adminData"
import {
  AnalyticsToolbar,
  KpiStatCard,
  PRESET_OPTIONS,
  TrendArrow,
  analyticsPanel,
  analyticsSelect,
  computePercentTrend,
  computePointsTrend,
  computeYAxisTicks,
  formatPercent,
  formatShortDate,
  getPreviousPeriod,
  mondayOfIsoDate,
  shiftIsoDate,
  topRoundedBarPath,
  useChartWidth,
  type RangePreset,
  type TrendDelta,
  type TrendDirection,
} from "../../components/analyticsShared"
import JobPerformanceTab from "../../components/JobPerformanceTab"
import { ManagerShell } from "../../components/manager"
import { validateDateRange } from "../../utils/formValidation"

const ANALYTICS_TABS = [
  { value: "operations", label: "Thống kê vận hành" },
  { value: "performance", label: "Hiệu quả tin tuyển dụng" },
] as const

type AnalyticsTab = (typeof ANALYTICS_TABS)[number]["value"]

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

const CHART_TONES = {
  blue: { bar: "#3b82f6", active: "#1d4ed8", badge: "bg-blue-50 text-blue-700" },
  teal: { bar: "#14b8a6", active: "#0f766e", badge: "bg-teal-50 text-teal-800" },
} as const

function WeeklyBarChart({
  title,
  tone,
  rows,
  unitLabel,
}: {
  title: string
  tone: keyof typeof CHART_TONES
  rows: WeeklyBarPoint[]
  unitLabel: string
}) {
  const [hoveredIdx, setHoveredIdx] = useState<number | null>(null)
  const maxVal = Math.max(0, ...rows.map((r) => r.value))
  const { maxTick, ticks } = computeYAxisTicks(maxVal, 5)
  const total = rows.reduce((sum, r) => sum + r.value, 0)

  const showSubdates = rows.length <= 6
  const padLeft = Math.max(36, number(maxTick).length * 7 + 12)
  const padRight = 12
  const minWidth = Math.max(250, padLeft + padRight + rows.length * (showSubdates ? 42 : 31))
  const { containerRef, width: chartWidth } = useChartWidth(minWidth)
  const chartHeight = showSubdates ? 250 : 238
  const padTop = 30
  const padBottom = showSubdates ? 40 : 30
  const plotW = chartWidth - padLeft - padRight
  const plotH = chartHeight - padTop - padBottom

  const barCount = Math.max(1, rows.length)
  const slotW = plotW / barCount
  const barW = Math.min(64, Math.max(18, slotW * 0.68))
  const hovered = hoveredIdx !== null ? rows[hoveredIdx] : null
  const colors = CHART_TONES[tone]

  return (
    <section ref={containerRef} className={`${analyticsPanel} p-4 sm:p-5`}>
      <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
        <h2 className="font-display text-base font-bold text-navy">{title}</h2>
        <span className={`inline-flex items-baseline gap-1.5 rounded-lg px-2.5 py-1 text-xs font-medium ${colors.badge}`}>
          Tổng <b className="text-sm font-bold tabular-nums">{number(total)}</b>
        </span>
      </div>

      {rows.length === 0 ? (
        <EmptyData>Chưa có dữ liệu trong khoảng thời gian đã chọn.</EmptyData>
      ) : (
        <div className="relative">
          {hovered && (
            <div className="pointer-events-none absolute top-0 right-0 z-10 rounded-lg bg-navy px-2.5 py-1.5 text-xs font-medium text-white shadow-lg">
              <span>{hovered.label}</span>
              <span className="mx-1 text-slate-400">({hovered.rangeText}):</span>
              <b>
                {number(hovered.value)} {unitLabel}
              </b>
            </div>
          )}

          <div className="overflow-x-auto">
            <svg
              viewBox={`0 0 ${chartWidth} ${chartHeight}`}
              width={chartWidth}
              height={chartHeight}
              className="block select-none"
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
                      stroke={tick === 0 ? "#cbd5e1" : "#e2e8f0"}
                      strokeDasharray={tick === 0 ? undefined : "3 4"}
                      strokeWidth={1}
                    />
                    <text
                      x={padLeft - 8}
                      y={y + 4}
                      textAnchor="end"
                      className="fill-slate-500 text-[12px] font-medium tabular-nums"
                    >
                      {number(tick)}
                    </text>
                  </g>
                )
              })}

              {rows.map((row, i) => {
                const cx = padLeft + i * slotW + slotW / 2
                const x = cx - barW / 2
                const rawH = (row.value / maxTick) * plotH
                const h = row.value > 0 ? Math.max(4, rawH) : 2
                const y = padTop + plotH - h
                const isHovered = hoveredIdx === i
                const fill = row.value === 0 ? "#e2e8f0" : isHovered ? colors.active : colors.bar
                const showValue = slotW >= 46 || isHovered || (maxVal > 0 && row.value === maxVal)

                return (
                  <g
                    key={row.label + row.rangeText}
                    onMouseEnter={() => setHoveredIdx(i)}
                    onMouseLeave={() => setHoveredIdx(null)}
                  >
                    <rect
                      x={padLeft + i * slotW}
                      y={padTop}
                      width={slotW}
                      height={plotH + padBottom}
                      fill="transparent"
                    />
                    <path
                      d={topRoundedBarPath(x, y, barW, h, 6)}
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
                        className={`text-[12px] font-semibold tabular-nums ${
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
                        className="fill-slate-500 text-[11px] tabular-nums"
                      >
                        {slotW >= 74 ? row.rangeText : row.rangeText.split(" – ")[0]}
                      </text>
                    )}
                  </g>
                )
              })}
            </svg>
          </div>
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
      <AnalyticsToolbar
        preset={preset}
        range={range}
        onPresetChange={handlePresetChange}
        onRangeChange={setRange}
        onExport={() => void handleExport()}
        exporting={exporting}
        canExport={Boolean(data)}
        note={role && "Bộ lọc vai trò áp dụng cho người dùng hoạt động và người dùng mới theo tuần. Các chỉ số khác hiển thị số liệu toàn hệ thống."}
      >
        <label className="grid min-w-0 gap-1.5 text-xs font-semibold text-slate-600">
          Vai trò
          <select id="analytics-role" value={role} onChange={(e) => setRole(e.target.value)} className={analyticsSelect}>
            {ROLE_OPTIONS.map((option) => <option key={option.value} value={option.value}>{option.label}</option>)}
          </select>
        </label>
      </AnalyticsToolbar>

      {exportError && (
        <div role="alert" className="mb-4 rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-700">
          {exportError}
        </div>
      )}

      <DataState loading={query.loading} error={query.error} retry={query.reload} />

      {data && (
        <div className="space-y-5">
          <div className="grid gap-3 min-[360px]:grid-cols-2 sm:gap-4 xl:grid-cols-4">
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
              tone="violet"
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
              tone="teal"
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
              tone="amber"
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
            <WeeklyBarChart title="Người dùng mới theo tuần" tone="blue" rows={weeklyNewUsers} unitLabel="người dùng" />
            <WeeklyBarChart title="Đơn ứng tuyển theo tuần" tone="teal" rows={weeklyApplications} unitLabel="đơn" />
          </div>

          <div className="grid items-start gap-5 xl:grid-cols-[minmax(0,1.7fr)_minmax(0,1fr)]">
            <section className={`${analyticsPanel} overflow-hidden`}>
              <div className="flex flex-wrap items-center justify-between gap-2.5 p-4 sm:px-5">
                <div>
                  <h2 className="font-display text-base font-bold text-navy">Phân bố báo cáo vi phạm</h2>
                  <p className="mt-0.5 text-xs text-slate-600">
                    <b className="font-semibold text-slate-800 tabular-nums">{number(data.stats.reportsCreated)}</b> báo cáo trong kỳ
                  </p>
                </div>
                <a
                  href="/manager/reports"
                  className="inline-flex min-h-9 items-center gap-1.5 rounded-lg bg-blue-50 px-2.5 text-xs font-semibold text-brand transition hover:bg-blue-100"
                >
                  Xử lý báo cáo
                  <svg viewBox="0 0 20 20" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <path d="M5 10h10M11 6l4 4-4 4" />
                  </svg>
                </a>
              </div>

              {reportRows.length > 0 ? (
                <div className="overflow-x-auto">
                  <table className="w-full min-w-[290px] text-left text-sm">
                    <thead className="border-y border-slate-200/80 bg-slate-50 text-xs text-slate-600">
                      <tr>
                        <th scope="col" className="py-2.5 pr-2 pl-4 font-semibold sm:pl-5">Loại báo cáo</th>
                        <th scope="col" className="px-2 py-2.5 font-semibold">Số lượng</th>
                        <th scope="col" className="px-2 py-2.5 font-semibold">Tỷ lệ</th>
                        <th scope="col" className="py-2.5 pr-4 pl-2 font-semibold sm:pr-5">Xu hướng</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-100">
                      {reportRows.map((row) => (
                        <tr key={row.key} className="transition-colors hover:bg-slate-50/70">
                          <th scope="row" className="py-3 pr-2 pl-4 font-semibold text-slate-800 sm:pl-5">{row.label}</th>
                          <td className="px-2 py-3 text-slate-700 tabular-nums">{number(row.count)}</td>
                          <td className="px-2 py-3">
                            <div className="flex items-center gap-2 text-slate-700 tabular-nums">
                              <span className="w-12">{formatPercent(row.share)}</span>
                              <span aria-hidden="true" className="relative hidden h-1.5 w-12 shrink-0 overflow-hidden rounded-full bg-blue-50 sm:block">
                                <span className="absolute inset-y-0 left-0 rounded-full bg-blue-500" style={{ width: `${row.share}%` }} />
                              </span>
                            </div>
                          </td>
                          <td className="py-3 pr-4 pl-2 sm:pr-5">
                            <span className="inline-flex items-center gap-1.5 font-medium whitespace-nowrap tabular-nums">
                              <TrendArrow direction={row.trend.direction} />
                              <span
                                className={
                                  row.trend.direction === "up"
                                    ? "text-emerald-700"
                                    : row.trend.direction === "down"
                                      ? "text-rose-600"
                                      : "text-slate-600"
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
                <div className="px-4 pb-4 sm:px-5">
                  <EmptyData>Chưa có báo cáo vi phạm nào trong khoảng thời gian đã chọn.</EmptyData>
                </div>
              )}
            </section>

            <section className="min-w-0 rounded-2xl bg-linear-to-br from-navy to-brand-deep p-4 text-white shadow-sm sm:p-5">
              <div className="flex items-center gap-2.5">
                <span className="grid size-9 shrink-0 place-items-center rounded-xl bg-white/10 text-blue-100">
                  <svg viewBox="0 0 24 24" className="size-4.5" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <rect x="2" y="5" width="20" height="14" rx="2" />
                    <path d="M2 10h20m-15 5h3" />
                  </svg>
                </span>
                <h2 className="font-display text-base font-semibold text-blue-100">Doanh thu gói tin</h2>
              </div>
              <p className="mt-4 font-display text-[clamp(1.5rem,3vw,2.125rem)] leading-none font-bold tracking-tight tabular-nums">
                {number(data.stats.revenue)} <span className="text-lg font-semibold text-blue-200">₫</span>
              </p>
              <div className="mt-4 flex flex-wrap items-center justify-between gap-x-2 gap-y-1 border-t border-white/15 pt-3 text-xs">
                <span className="text-blue-100">Giao dịch đã thanh toán</span>
                <b className="font-semibold tabular-nums">
                  {number(data.stats.paidTransactions)} / {number(data.stats.transactions)}
                </b>
              </div>
              <div aria-hidden="true" className="mt-2 h-1.5 overflow-hidden rounded-full bg-white/15">
                <div className="h-full rounded-full bg-blue-300" style={{
                  width: `${data.stats.transactions ? (data.stats.paidTransactions / data.stats.transactions) * 100 : 0}%`,
                }} />
              </div>
              <a
                href="/manager/tx"
                className="mt-4 inline-flex min-h-9 items-center gap-1.5 rounded-lg bg-white/10 px-2.5 text-xs font-semibold text-white transition hover:bg-white/20"
              >
                Xem giao dịch
                <svg viewBox="0 0 20 20" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <path d="M5 10h10M11 6l4 4-4 4" />
                </svg>
              </a>
            </section>
          </div>

          <p className="text-xs text-slate-600">Cập nhật lúc {dateTime(data.stats.generatedAtUtc)}.</p>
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
      title="Phân tích & báo cáo"
      intro="Theo dõi hoạt động hệ thống và hiệu quả tuyển dụng theo kỳ."
      bgClass="bg-[#f4f7fc]"
      compactHeader
      action={
        <div
          role="tablist"
          aria-label="Chế độ xem phân tích"
          className="grid w-full grid-cols-2 gap-1 rounded-xl border border-slate-200 bg-white p-1 shadow-sm sm:w-auto"
          onKeyDown={(event) => {
            if (!["ArrowLeft", "ArrowRight", "Home", "End"].includes(event.key)) return
            event.preventDefault()
            const next = event.key === "Home" || (event.key !== "End" && tab === "performance")
              ? "operations"
              : "performance"
            setTab(next)
            event.currentTarget.querySelector<HTMLButtonElement>(`#analytics-tab-${next}`)?.focus()
          }}
        >
          {ANALYTICS_TABS.map(({ value, label }) => (
            <button
              key={value}
              id={`analytics-tab-${value}`}
              type="button"
              role="tab"
              aria-selected={tab === value}
              aria-controls="analytics-view"
              tabIndex={tab === value ? 0 : -1}
              onClick={() => setTab(value)}
              className={`min-h-10 cursor-pointer rounded-lg px-2 py-1.5 text-xs leading-snug font-semibold transition focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-brand sm:px-4 sm:text-sm ${
                tab === value ? "bg-brand text-white shadow-sm" : "text-slate-600 hover:bg-blue-50 hover:text-brand"
              }`}
            >
              {label}
            </button>
          ))}
        </div>
      }
    >
      <div id="analytics-view" role="tabpanel" aria-labelledby={`analytics-tab-${tab}`}>
        {tab === "operations" ? <OperationalStatisticsTab /> : <JobPerformanceTab />}
      </div>
    </ManagerShell>
  )
}
