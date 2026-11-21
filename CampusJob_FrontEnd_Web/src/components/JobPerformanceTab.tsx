import { useEffect, useMemo, useState } from "react"
import {
  adminApi,
  type JobPostingPerformanceData,
  type JobPostingPerformanceItem,
} from "../api/admin"
import { categoriesApi, type CategoryDto } from "../api/categories"
import {
  DataState,
  DateFilters,
  EmptyData,
  dateRange,
  dateTime,
  number,
  useAdminQuery,
  vietnamDate,
} from "./adminData"
import {
  KpiStatCard,
  PRESET_OPTIONS,
  computePercentTrend,
  computeYAxisTicks,
  formatPercent,
  formatShortDate,
  getPreviousPeriod,
  mondayOfIsoDate,
  shiftIsoDate,
  topRoundedBarPath,
  type RangePreset,
} from "./analyticsShared"
import { Modal, initials } from "./seeker"
import { validateDateRange } from "../utils/formValidation"

const STATUS_OPTIONS = [
  { value: "", label: "Tất cả trạng thái" },
  { value: "Open", label: "Đang tuyển" },
  { value: "Closed", label: "Đã đóng" },
  { value: "Expired", label: "Hết hạn" },
]

const SORT_OPTIONS = [
  { value: "Applications", label: "Ứng tuyển nhiều nhất" },
  { value: "Hired", label: "Tuyển nhiều nhất" },
  { value: "Newest", label: "Mới nhất" },
] as const

const JOB_STATUS_BADGES: Record<string, { label: string; cls: string }> = {
  OPEN: { label: "Đang tuyển", cls: "bg-emerald-50 text-emerald-700 border-emerald-200" },
  CLOSED: { label: "Đã đóng", cls: "bg-slate-100 text-slate-600 border-slate-200" },
  EXPIRED: { label: "Hết hạn", cls: "bg-amber-50 text-amber-700 border-amber-200" },
  DRAFT: { label: "Nháp", cls: "bg-slate-100 text-slate-500 border-slate-200" },
  1: { label: "Đang tuyển", cls: "bg-emerald-50 text-emerald-700 border-emerald-200" },
  2: { label: "Đã đóng", cls: "bg-slate-100 text-slate-600 border-slate-200" },
  3: { label: "Hết hạn", cls: "bg-amber-50 text-amber-700 border-amber-200" },
  0: { label: "Nháp", cls: "bg-slate-100 text-slate-500 border-slate-200" },
}

interface WeeklyPerfPoint {
  label: string
  rangeText: string
  applications: number
  hired: number
}

function buildWeeklyPerfSeries(perf: JobPostingPerformanceData): WeeklyPerfPoint[] {
  let weeks = perf.weeklyActivity ?? []
  if (weeks.length === 0 && perf.activity && perf.activity.length > 0) {
    const map = new Map<string, { date: string; applications: number; hiredApplications: number }>()
    for (const row of perf.activity) {
      const monday = mondayOfIsoDate(row.date)
      if (!monday) continue
      const cur = map.get(monday)
      if (!cur) {
        map.set(monday, {
          date: monday,
          applications: row.applications,
          hiredApplications: row.hiredApplications,
        })
      } else {
        cur.applications += row.applications
        cur.hiredApplications += row.hiredApplications
      }
    }
    weeks = Array.from(map.values())
  }

  return [...weeks]
    .sort((a, b) => a.date.localeCompare(b.date))
    .map((week, idx) => {
      const rawEnd = shiftIsoDate(week.date, 6)
      const start = week.date < perf.period.fromDate ? perf.period.fromDate : week.date
      const end = rawEnd > perf.period.toDate ? perf.period.toDate : rawEnd
      return {
        label: `T${idx + 1}`,
        rangeText: `${formatShortDate(start)} – ${formatShortDate(end)}`,
        applications: week.applications,
        hired: week.hiredApplications,
      }
    })
}

function GroupedWeeklyChart({ rows }: { rows: WeeklyPerfPoint[] }) {
  const [hoveredIdx, setHoveredIdx] = useState<number | null>(null)
  const maxVal = Math.max(0, ...rows.flatMap((r) => [r.applications, r.hired]))
  const { maxTick, ticks } = computeYAxisTicks(maxVal, 5)

  const showSubdates = rows.length <= 6
  const chartWidth = 560
  const chartHeight = showSubdates ? 248 : 236
  const padLeft = 46
  const padRight = 14
  const padTop = 28
  const padBottom = showSubdates ? 40 : 30
  const plotW = chartWidth - padLeft - padRight
  const plotH = chartHeight - padTop - padBottom

  const groupCount = Math.max(1, rows.length)
  const slotW = plotW / groupCount
  const pairGap = 4
  const barW = Math.min(34, Math.max(10, (slotW * 0.68 - pairGap) / 2))
  const hovered = hoveredIdx !== null ? rows[hoveredIdx] : null

  return (
    <section className="rounded-2xl border border-slate-200/90 bg-white p-5 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <div className="flex items-center gap-2.5">
          <span className="grid size-8 place-items-center rounded-lg bg-slate-100 text-slate-700">
            <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <path d="M3 3v18h18" />
              <rect x="7" y="10" width="3" height="7" rx="0.5" fill="currentColor" />
              <rect x="12" y="6" width="3" height="11" rx="0.5" fill="currentColor" />
              <rect x="17" y="13" width="3" height="4" rx="0.5" fill="currentColor" />
            </svg>
          </span>
          <h2 className="font-display text-[15px] font-bold text-slate-900">
            Ứng tuyển / đã tuyển theo tuần
          </h2>
        </div>

        <div className="flex items-center gap-4 text-xs font-medium text-slate-600">
          <span className="inline-flex items-center gap-1.5">
            <span className="size-2.5 rounded-full bg-[#3f4756]" />
            Đơn ứng tuyển
          </span>
          <span className="inline-flex items-center gap-1.5">
            <span className="size-2.5 rounded-full bg-[#cbd2dc]" />
            Đã tuyển
          </span>
        </div>
      </div>

      {rows.length === 0 ? (
        <EmptyData>Chưa có dữ liệu ứng tuyển theo tuần trong kỳ đã chọn.</EmptyData>
      ) : (
        <div className="relative">
          {hovered && (
            <div className="pointer-events-none absolute -top-1 right-1 z-10 rounded-lg border border-slate-200 bg-slate-900 px-2.5 py-1 text-xs font-medium text-white shadow-sm">
              <span>{hovered.label}</span>
              <span className="mx-1 text-slate-400">({hovered.rangeText}):</span>
              <b>{number(hovered.applications)}</b> ứng tuyển · <b>{number(hovered.hired)}</b> đã tuyển
            </div>
          )}

          <svg
            viewBox={`0 0 ${chartWidth} ${chartHeight}`}
            className="h-60 w-full select-none overflow-visible"
            role="img"
            aria-label="Ứng tuyển và đã tuyển theo tuần"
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
              const x1 = cx - pairGap / 2 - barW
              const x2 = cx + pairGap / 2
              const h1 = row.applications > 0 ? Math.max(4, (row.applications / maxTick) * plotH) : 2
              const h2 = row.hired > 0 ? Math.max(4, (row.hired / maxTick) * plotH) : 2
              const y1 = padTop + plotH - h1
              const y2 = padTop + plotH - h2
              const isHovered = hoveredIdx === i
              const showLabels = rows.length <= 8 || isHovered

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
                    d={topRoundedBarPath(x1, y1, barW, h1, 4)}
                    fill={isHovered ? "#1d4ed8" : row.applications > 0 ? "#3f4756" : "#e2e8f0"}
                    className="transition-colors duration-150"
                  >
                    <title>{`${row.label} (${row.rangeText}) - Đơn ứng tuyển: ${number(row.applications)}`}</title>
                  </path>
                  <path
                    d={topRoundedBarPath(x2, y2, barW, h2, 4)}
                    fill={isHovered ? "#60a5fa" : row.hired > 0 ? "#cbd2dc" : "#e2e8f0"}
                    className="transition-colors duration-150"
                  >
                    <title>{`${row.label} (${row.rangeText}) - Đã tuyển: ${number(row.hired)}`}</title>
                  </path>

                  {showLabels && (
                    <>
                      <text
                        x={x1 + barW / 2}
                        y={y1 - 5}
                        textAnchor="middle"
                        className="fill-slate-700 text-[10px] font-semibold tabular-nums"
                      >
                        {number(row.applications)}
                      </text>
                      <text
                        x={x2 + barW / 2}
                        y={y2 - 5}
                        textAnchor="middle"
                        className="fill-slate-500 text-[10px] font-semibold tabular-nums"
                      >
                        {number(row.hired)}
                      </text>
                    </>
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

export default function JobPerformanceTab() {
  const [preset, setPreset] = useState<RangePreset>("30")
  const [range, setRange] = useState(() => dateRange(30))
  const [categoryId, setCategoryId] = useState("")
  const [status, setStatus] = useState("")
  const [sortBy, setSortBy] = useState<(typeof SORT_OPTIONS)[number]["value"]>("Applications")
  const [pageNumber, setPageNumber] = useState(1)
  const [categories, setCategories] = useState<CategoryDto[]>([])
  const [selectedJob, setSelectedJob] = useState<JobPostingPerformanceItem | null>(null)
  const [exporting, setExporting] = useState(false)
  const [exportError, setExportError] = useState("")

  const pageSize = 8
  const datesValid = Object.keys(validateDateRange(range, vietnamDate())).length === 0
  const prevRange = useMemo(() => getPreviousPeriod(range.fromDate, range.toDate), [range.fromDate, range.toDate])
  const compareLabel =
    PRESET_OPTIONS.find((opt) => opt.value === preset)?.compareLabel ?? "so với kỳ trước"

  useEffect(() => {
    let active = true
    void categoriesApi
      .getCategories()
      .then((list) => {
        if (active) setCategories(list)
      })
      .catch(() => {})
    return () => {
      active = false
    }
  }, [])

  const query = useAdminQuery(
    async (signal) => {
      if (!datesValid) throw new Error("Vui lòng chọn khoảng ngày hợp lệ để xem hiệu quả tin tuyển dụng.")
      const filters = {
        categoryId: categoryId ? Number(categoryId) : undefined,
        status: status || undefined,
      }
      const [perf, prevPerf] = await Promise.all([
        adminApi.jobPostingPerformance(
          { ...range, ...filters, sortBy, pageNumber, pageSize },
          signal,
        ),
        adminApi
          .jobPostingPerformance(
            { ...prevRange, ...filters, pageNumber: 1, pageSize: 1 },
            signal,
          )
          .catch(() => null),
      ])
      return { perf, prevPerf }
    },
    [
      range.fromDate,
      range.toDate,
      prevRange.fromDate,
      prevRange.toDate,
      categoryId,
      status,
      sortBy,
      pageNumber,
    ],
  )

  const data = datesValid ? query.data : null

  const handlePresetChange = (value: RangePreset) => {
    setPreset(value)
    setPageNumber(1)
    if (value !== "custom") {
      setRange(dateRange(Number(value)))
    }
  }

  const handleExport = async () => {
    if (!datesValid) return
    setExporting(true)
    setExportError("")
    try {
      const blob = await adminApi.jobPostingPerformanceExport({
        ...range,
        categoryId: categoryId ? Number(categoryId) : undefined,
        status: status || undefined,
        sortBy,
      })
      const url = window.URL.createObjectURL(blob)
      const a = document.createElement("a")
      a.href = url
      a.download = `job-posting-performance-${range.fromDate}-${range.toDate}.csv`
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

  const weeklySeries = useMemo(
    () => (data ? buildWeeklyPerfSeries(data.perf) : []),
    [data],
  )

  const totalJobsTrend = useMemo(
    () => (data ? computePercentTrend(data.perf.totalJobs, data.prevPerf?.totalJobs) : undefined),
    [data],
  )

  const selectionRate = data?.perf.applications
    ? (data.perf.selectedApplications * 100) / data.perf.applications
    : 0
  const expiredShare = data?.perf.totalJobs
    ? (data.perf.expiredJobs * 100) / data.perf.totalJobs
    : 0
  const completionOfHired = data?.perf.hiredApplications
    ? (data.perf.completedApplications * 100) / data.perf.hiredApplications
    : 0
  const totalPages = data ? Math.max(1, Math.ceil(data.perf.jobs.totalCount / pageSize)) : 1

  return (
    <>
      {/* Filter Bar */}
      <div className="mb-5 rounded-2xl border border-slate-200/90 bg-white px-5 py-3.5 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
        <div className="flex flex-wrap items-end justify-between gap-4">
          <div className="grid flex-1 gap-3 sm:grid-cols-3">
            <label className="grid gap-1">
              <span className="text-xs font-medium text-slate-500">Khoảng thời gian</span>
              <div className="relative">
                <select
                  aria-label="Khoảng thời gian hiệu quả tin"
                  value={preset}
                  onChange={(e) => handlePresetChange(e.target.value as RangePreset)}
                  className="w-full rounded-lg border border-slate-200 bg-white px-3 py-2 text-sm font-medium text-slate-800 focus:border-brand focus:outline-none cursor-pointer"
                >
                  {PRESET_OPTIONS.map((opt) => (
                    <option key={opt.value} value={opt.value}>
                      {opt.label}
                    </option>
                  ))}
                </select>
              </div>
            </label>

            <label className="grid gap-1">
              <span className="text-xs font-medium text-slate-500">Danh mục</span>
              <select
                aria-label="Lọc danh mục"
                value={categoryId}
                onChange={(e) => {
                  setCategoryId(e.target.value)
                  setPageNumber(1)
                }}
                className="w-full rounded-lg border border-slate-200 bg-white px-3 py-2 text-sm font-medium text-slate-800 focus:border-brand focus:outline-none cursor-pointer"
              >
                <option value="">Tất cả danh mục</option>
                {categories.map((c) => (
                  <option key={c.id} value={String(c.id)}>
                    {c.name}
                  </option>
                ))}
              </select>
            </label>

            <label className="grid gap-1">
              <span className="text-xs font-medium text-slate-500">Trạng thái</span>
              <select
                aria-label="Lọc trạng thái tin"
                value={status}
                onChange={(e) => {
                  setStatus(e.target.value)
                  setPageNumber(1)
                }}
                className="w-full rounded-lg border border-slate-200 bg-white px-3 py-2 text-sm font-medium text-slate-800 focus:border-brand focus:outline-none cursor-pointer"
              >
                {STATUS_OPTIONS.map((opt) => (
                  <option key={opt.value} value={opt.value}>
                    {opt.label}
                  </option>
                ))}
              </select>
            </label>
          </div>

          <button
            type="button"
            onClick={() => void handleExport()}
            disabled={exporting || !data}
            className="inline-flex h-[38px] items-center gap-2 rounded-xl border border-slate-200 bg-white px-4 text-sm font-semibold text-slate-800 shadow-2xs transition hover:border-slate-300 hover:bg-slate-50 disabled:cursor-not-allowed disabled:opacity-50 cursor-pointer"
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
            <DateFilters
              fromDate={range.fromDate}
              toDate={range.toDate}
              onChange={(next) => {
                setRange(next)
                setPageNumber(1)
              }}
            />
          </div>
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
          {/* Row 1: 4 KPI Summary Cards */}
          <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <KpiStatCard
              label="Tin trong kỳ"
              value={number(data.perf.totalJobs)}
              trend={totalJobsTrend}
              compareLabel={compareLabel}
              icon={
                <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <rect x="3" y="7" width="18" height="13" rx="2" />
                  <path d="M8 7V5a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2" />
                </svg>
              }
            />
            <KpiStatCard
              label="Đơn ứng tuyển"
              value={number(data.perf.applications)}
              note={`Chọn lọc ${formatPercent(selectionRate)} (${number(data.perf.selectedApplications)} đơn)`}
              noteIcon={
                <span className="grid size-3.5 place-items-center rounded-full bg-slate-200 text-[9px] font-bold text-slate-600">
                  i
                </span>
              }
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
              label="Đã tuyển"
              value={number(data.perf.hiredApplications)}
              note={`${formatPercent(data.perf.hiringRate)} đơn`}
              noteIcon={
                <svg viewBox="0 0 16 16" className="size-3.5 text-slate-500" fill="none" stroke="currentColor" strokeWidth="1.8" aria-hidden="true">
                  <circle cx="8" cy="8" r="6" />
                  <path d="M8 2v6l4 2" />
                </svg>
              }
              icon={
                <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2" />
                  <circle cx="12" cy="7" r="4" />
                </svg>
              }
            />
            <KpiStatCard
              label="Tin hết hạn"
              value={number(data.perf.expiredJobs)}
              note={`${formatPercent(expiredShare)} tin`}
              noteIcon={
                <svg viewBox="0 0 16 16" className="size-3.5 text-slate-500" fill="none" stroke="currentColor" strokeWidth="1.8" aria-hidden="true">
                  <circle cx="8" cy="8" r="6" />
                  <path d="M8 4.5v3.5l2.5 1.5" />
                </svg>
              }
              icon={
                <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <circle cx="12" cy="12" r="9" />
                  <polyline points="12 7 12 12 15 14" />
                </svg>
              }
            />
          </div>

          {/* Row 2: Grouped Bar Chart + Conversion Rates */}
          <div className="grid gap-5 lg:grid-cols-[1.45fr_1fr]">
            <GroupedWeeklyChart rows={weeklySeries} />

            <section className="flex flex-col rounded-2xl border border-slate-200/90 bg-white p-5 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
              <div className="mb-4 flex items-center gap-2.5">
                <span className="grid size-8 place-items-center rounded-lg bg-slate-100 text-slate-700">
                  <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <path d="M21.21 15.89A10 10 0 1 1 8 2.83" />
                    <path d="M22 12A10 10 0 0 0 12 2v10z" />
                  </svg>
                </span>
                <h2 className="font-display text-[15px] font-bold text-slate-900">Tỷ lệ chuyển đổi</h2>
              </div>

              <div className="grid flex-1 gap-3 sm:grid-cols-2">
                <div className="flex flex-col justify-between rounded-xl border border-slate-100 bg-slate-50/70 p-4 text-center">
                  <div>
                    <p className="font-display text-3xl font-bold tracking-tight text-slate-900 tabular-nums">
                      {formatPercent(selectionRate)}
                    </p>
                    <p className="mt-1.5 text-xs font-semibold text-slate-700">
                      Ứng tuyển → chọn lọc
                    </p>
                  </div>
                  <p className="mt-4 flex items-start justify-center gap-1.5 text-left text-[11px] leading-relaxed text-slate-500">
                    <span className="mt-0.5 grid size-3.5 shrink-0 place-items-center rounded-full bg-slate-200 text-[9px] font-bold text-slate-600">
                      i
                    </span>
                    <span>
                      Trung bình {formatPercent(selectionRate)} đơn ứng tuyển được chọn lọc ({number(data.perf.selectedApplications)}/{number(data.perf.applications)}).
                    </span>
                  </p>
                </div>

                <div className="flex flex-col justify-between rounded-xl border border-slate-100 bg-slate-50/70 p-4 text-center">
                  <div>
                    <p className="font-display text-3xl font-bold tracking-tight text-slate-900 tabular-nums">
                      {formatPercent(data.perf.hiringRate)}
                    </p>
                    <p className="mt-1.5 text-xs font-semibold text-slate-700">
                      Ứng tuyển → đã tuyển
                    </p>
                  </div>
                  <p className="mt-4 flex items-start justify-center gap-1.5 text-left text-[11px] leading-relaxed text-slate-500">
                    <span className="mt-0.5 grid size-3.5 shrink-0 place-items-center rounded-full bg-slate-200 text-[9px] font-bold text-slate-600">
                      i
                    </span>
                    <span>
                      Trung bình {formatPercent(data.perf.hiringRate)} đơn ứng tuyển được tuyển dụng thành công ({number(data.perf.hiredApplications)}/{number(data.perf.applications)}).
                    </span>
                  </p>
                </div>
              </div>

              <div className="mt-3 flex flex-wrap items-center justify-between gap-2 rounded-xl border border-slate-100 bg-white px-3.5 py-2.5 text-xs text-slate-600">
                <span>Đã hoàn tất công việc trong kỳ</span>
                <b className="font-semibold text-slate-900 tabular-nums">
                  {number(data.perf.completedApplications)} đơn ({formatPercent(completionOfHired)} số đã tuyển)
                </b>
              </div>
            </section>
          </div>

          {/* Row 3: Top Performing Jobs Table */}
          <section className="overflow-hidden rounded-2xl border border-slate-200/90 bg-white shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
            <div className="flex flex-wrap items-center justify-between gap-3 px-5 py-4">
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
                  Top tin có hiệu suất cao
                </h2>
              </div>

              <div className="flex items-center gap-2.5">
                <select
                  aria-label="Sắp xếp tin tuyển dụng"
                  value={sortBy}
                  onChange={(e) => {
                    setSortBy(e.target.value as (typeof SORT_OPTIONS)[number]["value"])
                    setPageNumber(1)
                  }}
                  className="rounded-lg border border-slate-200 bg-white px-3 py-1.5 text-xs font-medium text-slate-700 focus:border-brand focus:outline-none cursor-pointer"
                >
                  {SORT_OPTIONS.map((opt) => (
                    <option key={opt.value} value={opt.value}>
                      {opt.label}
                    </option>
                  ))}
                </select>
                <span className="text-xs font-medium text-slate-500">
                  {number(data.perf.jobs.totalCount)} tin
                </span>
              </div>
            </div>

            {data.perf.jobs.items.length > 0 ? (
              <>
                <div className="overflow-x-auto px-5 pb-3">
                  <table className="w-full min-w-[740px] border-collapse text-left text-sm">
                    <thead>
                      <tr className="border-y border-slate-200/90 bg-slate-50/70 text-xs font-semibold text-slate-600">
                        <th className="px-3 py-2.5">Tin</th>
                        <th className="px-3 py-2.5">Recruiter</th>
                        <th className="px-3 py-2.5">Trạng thái</th>
                        <th className="px-3 py-2.5 text-right">Ứng tuyển</th>
                        <th className="px-3 py-2.5 text-right">Đã tuyển</th>
                        <th className="px-3 py-2.5 text-right">Tỷ lệ</th>
                        <th className="px-3 py-2.5 text-right" />
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-100">
                      {data.perf.jobs.items.map((job) => {
                        const st = JOB_STATUS_BADGES[String(job.status).toUpperCase()] ?? {
                          label: String(job.status),
                          cls: "bg-slate-100 text-slate-600 border-slate-200",
                        }
                        const recruiterLabel = job.companyName?.trim() || job.recruiterId || "—"
                        return (
                          <tr key={job.jobId} className="transition-colors hover:bg-slate-50/60">
                            <td className="px-3 py-3">
                              <span className="block font-semibold text-slate-900">
                                {job.title?.trim() || `Tin #${job.jobId}`}
                              </span>
                              <span className="text-xs text-slate-500">
                                {job.categoryName ?? `#${job.categoryId}`}
                              </span>
                            </td>
                            <td className="px-3 py-3">
                              <div className="flex items-center gap-2.5">
                                <span className="grid size-7 shrink-0 place-items-center rounded-full bg-slate-100 text-[11px] font-bold text-slate-700">
                                  {initials(recruiterLabel)}
                                </span>
                                <div className="min-w-0">
                                  <span className="block truncate font-medium text-slate-800">
                                    {recruiterLabel}
                                  </span>
                                  <span className="text-[11px] text-slate-400">Recruiter</span>
                                </div>
                              </div>
                            </td>
                            <td className="px-3 py-3">
                              <span
                                className={`inline-flex items-center rounded-full border px-2.5 py-0.5 text-xs font-medium ${st.cls}`}
                              >
                                {st.label}
                              </span>
                              {job.isHidden && (
                                <span className="ml-1.5 inline-flex items-center rounded-full border border-rose-200 bg-rose-50 px-2 py-0.5 text-[11px] font-medium text-rose-700">
                                  Đã ẩn
                                </span>
                              )}
                            </td>
                            <td className="px-3 py-3 text-right tabular-nums text-slate-800">
                              <span className="font-semibold">{number(job.applications)}</span>
                              <span className="text-xs text-slate-400"> / {number(job.vacancies)}</span>
                            </td>
                            <td className="px-3 py-3 text-right font-medium tabular-nums text-slate-800">
                              {number(job.hiredApplications)}
                            </td>
                            <td className="px-3 py-3 text-right tabular-nums">
                              <span className="block font-bold text-slate-900">
                                {formatPercent(job.hiringRate)}
                              </span>
                              <span className="text-[11px] text-slate-400">
                                {number(job.completedApplications)} hoàn tất
                              </span>
                            </td>
                            <td className="px-3 py-3 text-right">
                              <button
                                type="button"
                                onClick={() => setSelectedJob(job)}
                                className="rounded-lg border border-slate-200 bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 transition hover:border-slate-300 hover:bg-slate-50 cursor-pointer"
                              >
                                Xem chi tiết
                              </button>
                            </td>
                          </tr>
                        )
                      })}
                    </tbody>
                  </table>
                </div>

                {totalPages > 1 && (
                  <div className="flex items-center justify-between border-t border-slate-100 px-5 py-3 text-xs text-slate-500">
                    <span>
                      Trang <b className="text-slate-800">{pageNumber}</b> / {totalPages}
                    </span>
                    <div className="flex items-center gap-2">
                      <button
                        type="button"
                        disabled={pageNumber <= 1}
                        onClick={() => setPageNumber((p) => Math.max(1, p - 1))}
                        className="rounded-lg border border-slate-200 bg-white px-3 py-1 font-medium text-slate-700 hover:bg-slate-50 disabled:opacity-40 cursor-pointer disabled:cursor-not-allowed"
                      >
                        Trước
                      </button>
                      <button
                        type="button"
                        disabled={!data.perf.jobs.hasNextPage}
                        onClick={() => setPageNumber((p) => p + 1)}
                        className="rounded-lg border border-slate-200 bg-white px-3 py-1 font-medium text-slate-700 hover:bg-slate-50 disabled:opacity-40 cursor-pointer disabled:cursor-not-allowed"
                      >
                        Sau
                      </button>
                    </div>
                  </div>
                )}
              </>
            ) : (
              <EmptyData>Chưa có tin tuyển dụng nào trong khoảng thời gian và bộ lọc đã chọn.</EmptyData>
            )}
          </section>

          <p className="text-xs text-slate-400">
            Kỳ {formatShortDate(data.perf.period.fromDate)} – {formatShortDate(data.perf.period.toDate)} · Cập nhật lúc{" "}
            {dateTime(data.perf.generatedAtUtc)}.
          </p>
        </div>
      )}

      {selectedJob && (
        <Modal
          title={selectedJob.title?.trim() || `Tin tuyển dụng #${selectedJob.jobId}`}
          onClose={() => setSelectedJob(null)}
        >
          <div className="space-y-4 text-sm">
            <div className="grid grid-cols-2 gap-3 rounded-xl border border-slate-200 bg-slate-50 p-3.5 text-xs">
              <div>
                <p className="text-slate-500">Nhà tuyển dụng</p>
                <p className="mt-0.5 font-semibold text-slate-900">
                  {selectedJob.companyName?.trim() || selectedJob.recruiterId || "—"}
                </p>
              </div>
              <div>
                <p className="text-slate-500">Danh mục</p>
                <p className="mt-0.5 font-semibold text-slate-900">
                  {selectedJob.categoryName ?? `#${selectedJob.categoryId}`}
                </p>
              </div>
              <div>
                <p className="text-slate-500">Ngày tạo</p>
                <p className="mt-0.5 font-medium text-slate-800">{dateTime(selectedJob.createdAtUtc)}</p>
              </div>
              <div>
                <p className="text-slate-500">Hết hạn</p>
                <p className="mt-0.5 font-medium text-slate-800">{dateTime(selectedJob.expiredAtUtc)}</p>
              </div>
            </div>

            <div className="grid grid-cols-2 gap-3 sm:grid-cols-4">
              <div className="rounded-xl border border-slate-200 p-3 text-center">
                <p className="text-[11px] text-slate-500">Chỉ tiêu</p>
                <p className="mt-1 font-display text-lg font-bold text-slate-900 tabular-nums">
                  {number(selectedJob.vacancies)}
                </p>
              </div>
              <div className="rounded-xl border border-slate-200 p-3 text-center">
                <p className="text-[11px] text-slate-500">Ứng tuyển</p>
                <p className="mt-1 font-display text-lg font-bold text-slate-900 tabular-nums">
                  {number(selectedJob.applications)}
                </p>
              </div>
              <div className="rounded-xl border border-slate-200 p-3 text-center">
                <p className="text-[11px] text-slate-500">Đã tuyển</p>
                <p className="mt-1 font-display text-lg font-bold text-slate-900 tabular-nums">
                  {number(selectedJob.hiredApplications)}
                </p>
              </div>
              <div className="rounded-xl border border-slate-200 p-3 text-center">
                <p className="text-[11px] text-slate-500">Tỷ lệ tuyển</p>
                <p className="mt-1 font-display text-lg font-bold text-brand tabular-nums">
                  {formatPercent(selectedJob.hiringRate)}
                </p>
              </div>
            </div>

            <div className="flex items-center justify-between rounded-xl border border-slate-100 bg-slate-50/70 px-3.5 py-2.5 text-xs text-slate-600">
              <span>Đã chọn lọc: <b className="text-slate-900">{number(selectedJob.selectedApplications)}</b></span>
              <span>Đã hoàn tất: <b className="text-slate-900">{number(selectedJob.completedApplications)}</b></span>
            </div>

            <div className="flex justify-end gap-2.5 pt-1">
              <a
                href="/manager/jobs"
                className="rounded-xl border border-slate-200 bg-white px-3.5 py-2 text-xs font-semibold text-slate-700 hover:bg-slate-50"
              >
                Mở kiểm duyệt tin
              </a>
              <button
                type="button"
                onClick={() => setSelectedJob(null)}
                className="rounded-xl bg-brand px-4 py-2 text-xs font-semibold text-white hover:opacity-95 cursor-pointer"
              >
                Đóng
              </button>
            </div>
          </div>
        </Modal>
      )}
    </>
  )
}
