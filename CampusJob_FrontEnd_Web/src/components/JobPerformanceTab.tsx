import { useEffect, useMemo, useState } from "react"
import {
  adminApi,
  type JobPostingPerformanceData,
  type JobPostingPerformanceItem,
} from "../api/admin"
import { categoriesApi, type CategoryDto } from "../api/categories"
import {
  DataState,

  EmptyData,
  dateRange,
  dateTime,
  number,
  useAdminQuery,
  vietnamDate,
} from "./adminData"
import {
  AnalyticsToolbar,
  KpiStatCard,
  PRESET_OPTIONS,
  analyticsPanel,
  analyticsSelect,
  computePercentTrend,
  computeYAxisTicks,
  formatPercent,
  formatShortDate,
  getPreviousPeriod,
  mondayOfIsoDate,
  shiftIsoDate,
  topRoundedBarPath,
  useChartWidth,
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
  const chartHeight = showSubdates ? 250 : 238
  const padLeft = Math.max(36, number(maxTick).length * 7 + 12)
  const padRight = 12
  const padTop = 30
  const minWidth = Math.max(250, padLeft + padRight + rows.length * (showSubdates ? 46 : 37))
  const { containerRef, width: chartWidth } = useChartWidth(minWidth)
  const padBottom = showSubdates ? 40 : 30
  const plotW = chartWidth - padLeft - padRight
  const plotH = chartHeight - padTop - padBottom

  const groupCount = Math.max(1, rows.length)
  const slotW = plotW / groupCount
  const pairGap = 4
  const barW = Math.min(38, (slotW * 0.74 - pairGap) / 2)
  const hovered = hoveredIdx !== null ? rows[hoveredIdx] : null

  return (
    <section ref={containerRef} className={`${analyticsPanel} p-4 sm:p-5`}>
      <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
        <h2 className="font-display text-base font-bold text-navy">Ứng tuyển và tuyển dụng theo tuần</h2>
        <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-xs font-medium text-slate-600">
          <span className="inline-flex items-center gap-1.5">
            <span className="size-2.5 rounded-full bg-teal-500" />
            Đơn ứng tuyển
          </span>
          <span className="inline-flex items-center gap-1.5">
            <span className="size-2.5 rounded-full bg-blue-500" />
            Đã tuyển
          </span>
        </div>
      </div>

      {rows.length === 0 ? (
        <EmptyData>Chưa có dữ liệu ứng tuyển theo tuần trong kỳ đã chọn.</EmptyData>
      ) : (
        <div className="relative">
          {hovered && (
            <div className="pointer-events-none absolute top-0 right-0 z-10 rounded-lg bg-navy px-2.5 py-1.5 text-xs font-medium text-white shadow-lg">
              <span>{hovered.label}</span>
              <span className="mx-1 text-slate-400">({hovered.rangeText}):</span>
              <b>{number(hovered.applications)}</b> ứng tuyển · <b>{number(hovered.hired)}</b> đã tuyển
            </div>
          )}

          <div className="overflow-x-auto">
            <svg
              viewBox={`0 0 ${chartWidth} ${chartHeight}`}
              width={chartWidth}
              height={chartHeight}
              className="block select-none"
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
                const x1 = cx - pairGap / 2 - barW
                const x2 = cx + pairGap / 2
                const h1 = row.applications > 0 ? Math.max(4, (row.applications / maxTick) * plotH) : 2
                const h2 = row.hired > 0 ? Math.max(4, (row.hired / maxTick) * plotH) : 2
                const y1 = padTop + plotH - h1
                const y2 = padTop + plotH - h2
                const isHovered = hoveredIdx === i
                const showLabels = slotW >= 58 || isHovered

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
                      d={topRoundedBarPath(x1, y1, barW, h1, 4)}
                      fill={row.applications === 0 ? "#e2e8f0" : isHovered ? "#0f766e" : "#14b8a6"}
                      className="transition-colors duration-150"
                    >
                      <title>{`${row.label} (${row.rangeText}) - Đơn ứng tuyển: ${number(row.applications)}`}</title>
                    </path>
                    <path
                      d={topRoundedBarPath(x2, y2, barW, h2, 4)}
                      fill={row.hired === 0 ? "#e2e8f0" : isHovered ? "#1d4ed8" : "#3b82f6"}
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
                          className="fill-teal-800 text-[11px] font-semibold tabular-nums"
                        >
                          {number(row.applications)}
                        </text>
                        <text
                          x={x2 + barW / 2}
                          y={y2 - 5}
                          textAnchor="middle"
                          className="fill-blue-700 text-[11px] font-semibold tabular-nums"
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
      <AnalyticsToolbar
        preset={preset}
        range={range}
        onPresetChange={handlePresetChange}
        onRangeChange={(next) => {
          setRange(next)
          setPageNumber(1)
        }}
        onExport={() => void handleExport()}
        exporting={exporting}
        canExport={Boolean(data)}
      >
        <label className="grid min-w-0 gap-1.5 text-xs font-semibold text-slate-600">
          Danh mục
          <select
            value={categoryId}
            onChange={(e) => {
              setCategoryId(e.target.value)
              setPageNumber(1)
            }}
            className={analyticsSelect}
          >
            <option value="">Tất cả danh mục</option>
            {categories.map((category) => <option key={category.id} value={String(category.id)}>{category.name}</option>)}
          </select>
        </label>
        <label className="grid min-w-0 gap-1.5 text-xs font-semibold text-slate-600">
          Trạng thái
          <select
            value={status}
            onChange={(e) => {
              setStatus(e.target.value)
              setPageNumber(1)
            }}
            className={analyticsSelect}
          >
            {STATUS_OPTIONS.map((option) => <option key={option.value} value={option.value}>{option.label}</option>)}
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
              label="Tin trong kỳ"
              tone="violet"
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
              tone="teal"
              value={number(data.perf.applications)}
              note={`${number(data.perf.selectedApplications)} đơn đã chọn lọc`}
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
              note={`Tỷ lệ tuyển ${formatPercent(data.perf.hiringRate)}`}
              icon={
                <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2" />
                  <circle cx="12" cy="7" r="4" />
                </svg>
              }
            />
            <KpiStatCard
              label="Tin hết hạn"
              tone="amber"
              value={number(data.perf.expiredJobs)}
              note={`${formatPercent(expiredShare)} số tin trong kỳ`}
              icon={
                <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <circle cx="12" cy="12" r="9" />
                  <polyline points="12 7 12 12 15 14" />
                </svg>
              }
            />
          </div>

          <div className="grid gap-5 lg:grid-cols-[minmax(0,1.6fr)_minmax(0,1fr)]">
            <GroupedWeeklyChart rows={weeklySeries} />

            <section className={`${analyticsPanel} flex flex-col p-4 sm:p-5`}>
              <h2 className="font-display text-base font-bold text-navy">Tỷ lệ chuyển đổi</h2>
              <div className="mt-3 grid flex-1 content-center gap-3">
                {[
                  {
                    label: "Đơn được chọn lọc",
                    count: data.perf.selectedApplications,
                    rate: selectionRate,
                    panel: "border-teal-100 bg-teal-50/60",
                    value: "text-teal-800",
                    bar: "bg-teal-500",
                  },
                  {
                    label: "Đã tuyển thành công",
                    count: data.perf.hiredApplications,
                    rate: data.perf.hiringRate,
                    panel: "border-blue-100 bg-blue-50/60",
                    value: "text-blue-800",
                    bar: "bg-blue-500",
                  },
                ].map((metric) => (
                  <div key={metric.label} className={`min-w-0 rounded-xl border p-3 ${metric.panel}`}>
                    <div className="flex flex-wrap items-baseline justify-between gap-x-2 gap-y-1">
                      <span className="text-sm font-semibold text-slate-800">{metric.label}</span>
                      <b className={`font-display text-xl leading-none font-bold tabular-nums ${metric.value}`}>
                        {formatPercent(metric.rate)}
                      </b>
                    </div>
                    <div aria-hidden="true" className="my-2 h-1.5 overflow-hidden rounded-full bg-white">
                      <div
                        className={`h-full rounded-full ${metric.bar}`}
                        style={{ width: `${Math.min(100, Math.max(0, metric.rate))}%` }}
                      />
                    </div>
                    <p className="text-xs text-slate-600 tabular-nums">
                      {number(metric.count)} / {number(data.perf.applications)} đơn ứng tuyển
                    </p>
                  </div>
                ))}
              </div>
              <div className="mt-3 flex flex-wrap items-baseline justify-between gap-x-2 gap-y-1 border-t border-slate-100 pt-3 text-xs">
                <span className="text-slate-600">Công việc đã hoàn tất</span>
                <b className="font-semibold text-slate-800 tabular-nums">
                  {number(data.perf.completedApplications)} đơn · {formatPercent(completionOfHired)} số đã tuyển
                </b>
              </div>
            </section>
          </div>

          <section className={`${analyticsPanel} overflow-hidden`}>
            <div className="flex flex-wrap items-center justify-between gap-3 p-4 sm:px-5">
              <div>
                <h2 className="font-display text-base font-bold text-navy">Tin tuyển dụng nổi bật</h2>
                <p className="mt-0.5 text-xs text-slate-600">{number(data.perf.jobs.totalCount)} tin</p>
              </div>
              <select
                aria-label="Sắp xếp tin tuyển dụng"
                value={sortBy}
                onChange={(e) => {
                  setSortBy(e.target.value as (typeof SORT_OPTIONS)[number]["value"])
                  setPageNumber(1)
                }}
                className={`${analyticsSelect} sm:w-auto`}
              >
                {SORT_OPTIONS.map((opt) => (
                  <option key={opt.value} value={opt.value}>
                    {opt.label}
                  </option>
                ))}
              </select>
            </div>

            {data.perf.jobs.items.length > 0 ? (
              <>
                <div className="relative overflow-x-auto">
                  <table className="w-full min-w-[780px] text-left text-sm">
                    <thead className="border-y border-slate-200/80 bg-slate-50 text-xs text-slate-600">
                      <tr>
                        <th scope="col" className="py-2.5 pr-3 pl-4 font-semibold sm:pl-5">Tin tuyển dụng</th>
                        <th scope="col" className="px-3 py-2.5 font-semibold">Nhà tuyển dụng</th>
                        <th scope="col" className="px-3 py-2.5 font-semibold">Trạng thái</th>
                        <th scope="col" className="px-3 py-2.5 text-right font-semibold">Ứng tuyển</th>
                        <th scope="col" className="px-3 py-2.5 text-right font-semibold">Đã tuyển</th>
                        <th scope="col" className="px-3 py-2.5 text-right font-semibold">Tỷ lệ tuyển</th>
                        <th scope="col"><span className="sr-only">Chi tiết</span></th>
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
                            <th scope="row" className="py-3 pr-3 pl-4 font-normal sm:pl-5">
                              <span className="block font-semibold text-navy">
                                {job.title?.trim() || `Tin #${job.jobId}`}
                              </span>
                              <span className="text-xs text-slate-500">
                                {job.categoryName ?? `#${job.categoryId}`}
                              </span>
                            </th>
                            <td className="px-3 py-3">
                              <div className="flex items-center gap-2.5">
                                <span aria-hidden="true" className="grid size-8 shrink-0 place-items-center rounded-lg bg-blue-50 text-[11px] font-bold text-brand">
                                  {initials(recruiterLabel)}
                                </span>
                                <div className="min-w-0">
                                  <span className="block max-w-52 truncate font-medium text-slate-800" title={recruiterLabel}>
                                    {recruiterLabel}
                                  </span>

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
                              <span className="text-xs text-slate-500"> / {number(job.vacancies)}</span>
                            </td>
                            <td className="px-3 py-3 text-right font-medium tabular-nums text-slate-800">
                              {number(job.hiredApplications)}
                            </td>
                            <td className="px-3 py-3 text-right tabular-nums">
                              <span className="block font-bold text-slate-900">
                                {formatPercent(job.hiringRate)}
                              </span>
                              <span className="text-[11px] whitespace-nowrap text-slate-500">
                                {number(job.completedApplications)} hoàn tất
                              </span>
                            </td>
                            <td className="py-3 pr-4 pl-3 text-right sm:pr-5">
                              <button
                                type="button"
                                onClick={() => setSelectedJob(job)}
                                className="min-h-9 cursor-pointer rounded-lg bg-blue-50 px-3 text-xs font-semibold whitespace-nowrap text-brand transition hover:bg-blue-100"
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
                  <div className="flex flex-wrap items-center justify-between gap-2 border-t border-slate-100 px-4 py-3 text-xs text-slate-600 sm:px-5">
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
              <div className="px-4 pb-4 sm:px-5">
                <EmptyData>Chưa có tin tuyển dụng nào trong khoảng thời gian và bộ lọc đã chọn.</EmptyData>
              </div>
            )}
          </section>

          <p className="text-xs text-slate-600">Cập nhật lúc {dateTime(data.perf.generatedAtUtc)}.</p>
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
