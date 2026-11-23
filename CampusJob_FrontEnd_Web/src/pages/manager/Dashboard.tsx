import { useMemo, useState, type ReactNode } from "react"
import { adminApi, type AnalyticsActivityPoint, type ManagerDashboardData } from "../../api/admin"
import { DataState, dateRange, dateTime, number, useAdminQuery } from "../../components/adminData"
import { ManagerShell } from "../../components/manager"

type Range = "today" | "7d" | "30d"
type FeedFilter = "all" | "jobs" | "reports"

const UNRESOLVED_REPORT_STATUSES = new Set(["PENDING", "IN_REVIEW", "INREVIEW", "ACCEPTED"])

const REPORT_TARGET_LABELS: Record<string, string> = {
  JOB: "Tin tuyển dụng",
  POST: "Bài viết",
  COMMENT: "Bình luận",
  USER: "Người dùng",
  REVIEW: "Đánh giá",
  APPLICATION: "Đơn ứng tuyển",
}

const REPORT_STATUS_LABELS: Record<string, string> = {
  PENDING: "Chờ xử lý",
  IN_REVIEW: "Đang xem xét",
  INREVIEW: "Đang xem xét",
  ACCEPTED: "Đã tiếp nhận",
}

const RANGE_DAYS: Record<Range, number> = {
  today: 1,
  "7d": 7,
  "30d": 30,
}

const RANGE_LABEL: Record<Range, string> = {
  today: "hôm nay",
  "7d": "7 ngày qua",
  "30d": "30 ngày qua",
}

function Panel({ children, className = "" }: { children: ReactNode; className?: string }) {
  return (
    <section
      className={`rounded-[28px] border-2 border-slate-400/80 bg-white p-6 shadow-[0_14px_34px_-24px_rgba(15,23,42,0.18)] ${className}`}
    >
      {children}
    </section>
  )
}

function PanelHead({ title, intro, aside }: { title: string; intro?: string; aside?: ReactNode }) {
  return (
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div>
        <h2 className="font-display text-lg font-bold text-navy">{title}</h2>
        {intro && <p className="mt-1 text-sm text-ink-soft">{intro}</p>}
      </div>
      {aside}
    </div>
  )
}

const Badge = ({
  children,
  color = "bg-mint text-[#12793a]",
}: {
  children: ReactNode
  color?: string
}) => (
  <span className={`inline-flex items-center gap-1 whitespace-nowrap rounded-full px-3 py-1 text-xs font-bold ${color}`}>
    {children}
  </span>
)

const MoreLink = ({ href, children }: { href: string; children: ReactNode }) => (
  <a href={href} className="inline-flex items-center gap-1 text-sm font-semibold text-brand hover:underline">
    {children}
    <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      <path d="M5 12h14m-5-5 5 5-5 5" />
    </svg>
  </a>
)

function Kpi({
  title,
  value,
  sub,
  icon,
  tone,
  badge,
  children,
}: {
  title: string
  value: string | number
  sub: string
  icon: ReactNode
  tone: string
  badge?: ReactNode
  children: ReactNode
}) {
  return (
    <div className={`flex min-h-44 flex-col rounded-[28px] border-2 p-5 ${tone}`}>
      <div className="flex items-start justify-between gap-3">
        <p className="text-sm font-semibold text-navy">{title}</p>
        <span className="grid size-9 place-items-center rounded-2xl bg-white/70 text-brand">
          {icon}
        </span>
      </div>
      <div className="mt-2 flex flex-wrap items-center gap-2">
        <p className="font-display text-4xl font-extrabold text-navy">{value}</p>
        {badge}
      </div>
      <p className="mt-1 text-xs text-ink-soft">{sub}</p>
      <div className="mt-auto pt-4">{children}</div>
    </div>
  )
}

function formatShortDate(isoDate: string): string {
  const parts = isoDate.split("-")
  if (parts.length !== 3) return isoDate
  return `${parts[2]}/${parts[1]}`
}

function formatCompactRevenue(amount: number): string {
  if (amount <= 0) return "0đ"
  if (amount >= 1_000_000) {
    return `${(amount / 1_000_000).toLocaleString("vi-VN", { maximumFractionDigits: 1 })}tr`
  }
  if (amount >= 1000) {
    return `${Math.round(amount / 1000).toLocaleString("vi-VN")}k`
  }
  return `${number(amount)}đ`
}

function LineChart({ series }: { series: { label: string; value: number }[] }) {
  if (series.length === 0) {
    return (
      <div className="grid h-full place-items-center text-sm text-ink-soft">
        Chưa có dữ liệu hoạt động trong khoảng thời gian đã chọn.
      </div>
    )
  }

  const values = series.map((s) => s.value)
  const rawMin = Math.min(...values)
  const rawMax = Math.max(...values)
  const min = Math.max(0, rawMin - 1)
  const max = rawMax === min ? min + 2 : rawMax + 1
  const spanX = 552
  const points = series.map((item, i) => {
    const x = series.length === 1 ? 300 : 24 + (i / (series.length - 1)) * spanX
    const y = 216 - ((item.value - min) / (max - min)) * 168
    return { x, y, label: item.label, value: item.value }
  })
  const line = points.map((p, i) => `${i ? "L" : "M"}${p.x.toFixed(1)},${p.y.toFixed(1)}`).join(" ")
  const area =
    points.length === 1
      ? `M${points[0].x.toFixed(1)},${points[0].y.toFixed(1)} L${points[0].x.toFixed(1)},224 Z`
      : `${line} L${points[points.length - 1].x.toFixed(1)},224 L${points[0].x.toFixed(1)},224 Z`
  const labelStep = series.length > 8 ? Math.ceil(series.length / 7) : 1

  return (
    <svg viewBox="0 0 600 250" className="h-full w-full overflow-visible" role="img" aria-label="Biểu đồ xu hướng vận hành">
      <defs>
        <linearGradient id="managerTrendFill" x1="0" x2="0" y1="0" y2="1">
          <stop offset="0" stopColor="#1d4ed8" stopOpacity=".22" />
          <stop offset="1" stopColor="#1d4ed8" stopOpacity="0" />
        </linearGradient>
      </defs>
      {[45, 95, 145, 195].map((y) => (
        <line key={y} x1="20" x2="580" y1={y} y2={y} stroke="#d9e3f7" strokeDasharray="4 6" />
      ))}
      <path d={area} fill="url(#managerTrendFill)" />
      {points.length > 1 && (
        <path d={line} fill="none" stroke="#1d4ed8" strokeWidth="3.5" strokeLinecap="round" strokeLinejoin="round" />
      )}
      {points.map((p, i) => (
        <circle
          key={p.label + i}
          cx={p.x}
          cy={p.y}
          r={i === points.length - 1 ? 7 : 4}
          fill={i === points.length - 1 ? "#ffd426" : "white"}
          stroke={i === points.length - 1 ? "#0a1a4a" : "#1d4ed8"}
          strokeWidth="2.5"
        >
          <title>{`${p.label}: ${number(p.value)} tác vụ`}</title>
        </circle>
      ))}
      {points.map((p, i) => {
        const showLabel = i === 0 || i === points.length - 1 || i % labelStep === 0
        return showLabel ? (
          <text key={p.label + i} x={p.x} y="246" textAnchor="middle" className="fill-[#4b5a85] text-[11px] font-semibold">
            {p.label}
          </text>
        ) : null
      })}
    </svg>
  )
}

function buildSparklinePath(activity: AnalyticsActivityPoint[]): string {
  const recent = activity.slice(-7)
  if (recent.length <= 1) return "M2 22 L218 22"
  const vals = recent.map((a) => a.jobsPosted)
  const max = Math.max(1, ...vals)
  return vals
    .map((v, i) => {
      const x = 4 + (i / (vals.length - 1)) * 212
      const y = 30 - (v / max) * 24
      return `${i === 0 ? "M" : "L"}${x.toFixed(1)} ${y.toFixed(1)}`
    })
    .join(" ")
}

function buildCategories(data: ManagerDashboardData) {
  const stats = data.statistics
  const raw = [
    { label: "Tin tuyển dụng", count: stats.jobsPosted, color: "#1d4ed8" },
    { label: "Đơn ứng tuyển", count: stats.applications, color: "#8b5cf6" },
    { label: "Báo cáo vi phạm", count: stats.reportsCreated, color: "#ec4899" },
    { label: "Giao dịch gói", count: stats.transactions, color: "#f59e0b" },
  ]
  const sum = raw.reduce((acc, item) => acc + item.count, 0)
  return {
    sum,
    items: raw.map((item) => ({
      ...item,
      pct: sum > 0 ? Math.round((item.count * 100) / sum) : 0,
    })),
  }
}

export default function MDash() {
  const [range, setRange] = useState<Range>("7d")
  const [feedFilter, setFeedFilter] = useState<FeedFilter>("all")
  const period = dateRange(RANGE_DAYS[range])

  const query = useAdminQuery(
    (signal) => adminApi.managerDashboard(period, signal),
    [range, period.fromDate, period.toDate],
  )
  const data = query.data

  const activitySeries = useMemo(() => {
    const raw = data?.statistics.activity ?? []
    return raw.map((a) => ({
      label: formatShortDate(a.date),
      value: a.jobsPosted + a.applications + a.reportsCreated + a.transactions,
    }))
  }, [data])

  const { recentFeed, pendingJobFeedCount, pendingReportFeedCount } = useMemo(() => {
    if (!data) return { recentFeed: [], pendingJobFeedCount: 0, pendingReportFeedCount: 0 }
    const jobItems = (data.attention.pendingJobs ?? []).map((job) => ({
      key: `job-${job.id}`,
      kind: "jobs" as const,
      badge: "Kiểm duyệt",
      badgeTone: "bg-sky text-brand",
      title: job.title?.trim() || `Tin tuyển dụng #${job.id}`,
      detail: `Chờ duyệt · Nhà tuyển dụng ${job.recruiterId ?? "—"}`,
      href: "/manager/jobs",
      createdAtUtc: job.createdAtUtc,
    }))
    const reportItems = (data.attention.recentReports ?? [])
      .filter((rep) => UNRESOLVED_REPORT_STATUSES.has(String(rep.status ?? "").toUpperCase()))
      .map((rep) => {
        const targetKey = String(rep.targetType ?? "").toUpperCase()
        const statusKey = String(rep.status ?? "PENDING").toUpperCase()
        const targetLabel = REPORT_TARGET_LABELS[targetKey] ?? rep.targetType ?? "Nội dung"
        const statusLabel = REPORT_STATUS_LABELS[statusKey] ?? rep.status ?? "Chờ xử lý"
        return {
          key: `report-${rep.id}`,
          kind: "reports" as const,
          badge: "Báo cáo",
          badgeTone: "bg-pink text-[#b4235a]",
          title: rep.reason?.trim() || `Báo cáo #${rep.id}`,
          detail: `${targetLabel} #${rep.targetId ?? ""} · ${statusLabel}`,
          href: "/manager/reports",
          createdAtUtc: rep.createdAtUtc,
        }
      })
    const combined = [
      ...(feedFilter === "reports" ? [] : jobItems),
      ...(feedFilter === "jobs" ? [] : reportItems),
    ]
      .sort((a, b) => Date.parse(b.createdAtUtc) - Date.parse(a.createdAtUtc))
      .slice(0, 6)
    return {
      recentFeed: combined,
      pendingJobFeedCount: jobItems.length,
      pendingReportFeedCount: reportItems.length,
    }
  }, [data, feedFilter])

  const queueHref =
    feedFilter === "reports" || (feedFilter === "all" && pendingJobFeedCount === 0 && pendingReportFeedCount > 0)
      ? "/manager/reports"
      : "/manager/jobs"
  const queueLabel =
    queueHref === "/manager/reports" ? "Mở báo cáo vi phạm" : "Mở kiểm duyệt tin"

  const rangeSwitch = (
    <div
      role="radiogroup"
      aria-label="Khoảng thời gian"
      className="flex gap-1 rounded-full border border-slate-200/85 bg-slate-50/80 p-1 text-sm font-semibold shadow-2xs"
    >
      {(
        [
          { key: "today", label: "Hôm nay" },
          { key: "7d", label: "7 ngày qua" },
          { key: "30d", label: "30 ngày qua" },
        ] as const
      ).map((r) => (
        <button
          key={r.key}
          type="button"
          role="radio"
          aria-checked={range === r.key}
          onClick={() => setRange(r.key)}
          className={`whitespace-nowrap rounded-full px-4 py-2 transition-colors cursor-pointer ${
            range === r.key ? "bg-brand text-white" : "text-ink-soft hover:text-navy"
          }`}
        >
          {r.label}
        </button>
      ))}
    </div>
  )

  const pendingJobs = data?.attention.pendingModerationJobs ?? 0
  const unresolvedReports = data?.attention.unresolvedReports ?? 0
  const unverifiedRecruiters = data?.attention.unverifiedRecruiters ?? 0
  const usersPendingVerification = data?.attention.usersPendingVerification ?? 0
  const stats = data?.statistics
  const completionPct = Math.min(100, Math.max(0, stats?.completionRate ?? 0))
  const distribution = data ? buildCategories(data) : { sum: 0, items: [] }
  const activityBars = (stats?.activity ?? []).slice(-7)
  const barMax = Math.max(1, ...activityBars.map((a) => a.applications + a.jobsPosted))
  let offset = 0

  const queueItems = [
    {
      title: "Tin tuyển dụng chờ duyệt",
      count: pendingJobs,
      desc: "Kiểm tra nội dung tuyển dụng từ các doanh nghiệp",
      href: "/manager/jobs",
      icon: (
        <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8">
          <path d="M9 5H7a2 2 0 0 0-2 2v12a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V7a2 2 0 0 0-2-2h-2" />
          <path d="m9 14 2 2 4-4" />
        </svg>
      ),
      tone: "bg-sky text-brand",
    },
    {
      title: "Báo cáo vi phạm chờ xử lý",
      count: unresolvedReports,
      desc: "Xem xét khiếu nại và phản ánh từ người dùng",
      href: "/manager/reports",
      icon: (
        <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8">
          <path d="M4 15s1-1 4-1 5 2 8 2 4-1 4-1V3s-1 1-4 1-5-2-8-2-4 1-4 1z" />
          <line x1="4" y1="22" x2="4" y2="15" />
        </svg>
      ),
      tone: "bg-pink text-[#b4235a]",
    },
    {
      title: "Hồ sơ NTD chờ xác minh",
      count: unverifiedRecruiters,
      desc: "Đối soát giấy tờ pháp lý & cấp dấu xác minh doanh nghiệp",
      href: "/manager/verifications",
      icon: (
        <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8">
          <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z" />
          <path d="m9 12 2 2 4-4" />
        </svg>
      ),
      tone: "bg-lilac text-[#5b34c9]",
    },
    {
      title: "Giao dịch gói trong kỳ",
      count: stats?.transactions ?? 0,
      desc: `${number(stats?.paidTransactions ?? 0)} giao dịch thanh toán thành công`,
      href: "/manager/tx",
      icon: (
        <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8">
          <rect x="2" y="5" width="20" height="14" rx="2" />
          <line x1="2" y1="10" x2="22" y2="10" />
        </svg>
      ),
      tone: "bg-butter text-[#8a6a00]",
    },
  ]

  return (
    <ManagerShell
      active="dash"
      title="Tổng quan vận hành"
      intro="Theo dõi các hàng đợi kiểm duyệt, số liệu vận hành và xử lý nội dung trên nền tảng."
      action={rangeSwitch}
    >
      <DataState loading={query.loading && !data} error={data ? "" : query.error} retry={query.reload} />

      {data && stats && (
        <>
          {/* Row 1: 4 KPI Cards */}
          <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <Kpi
              title="Tin chờ duyệt"
              value={number(pendingJobs)}
              sub={`${number(stats.jobsPosted)} tin mới đăng trong kỳ`}
              tone="border-blue-400/80 bg-sky"
              icon={
                <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8">
                  <path d="M9 5H7a2 2 0 0 0-2 2v12a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V7a2 2 0 0 0-2-2h-2" />
                  <path d="m9 14 2 2 4-4" />
                </svg>
              }
              badge={
                pendingJobs > 0 ? (
                  <Badge color="bg-butter text-[#8a6a00]">Cần xử lý</Badge>
                ) : (
                  <Badge>Đã sạch</Badge>
                )
              }
            >
              <svg viewBox="0 0 220 34" className="h-9 w-full">
                <path
                  d={buildSparklinePath(stats.activity ?? [])}
                  fill="none"
                  stroke="#1d4ed8"
                  strokeWidth="3"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                />
              </svg>
            </Kpi>

            <Kpi
              title="Báo cáo vi phạm"
              value={number(unresolvedReports)}
              sub={`${number(stats.reportsCreated)} báo cáo tạo mới trong kỳ`}
              tone="border-rose-400/80 bg-pink/20"
              icon={
                <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8">
                  <path d="M4 15s1-1 4-1 5 2 8 2 4-1 4-1V3s-1 1-4 1-5-2-8-2-4 1-4 1z" />
                  <line x1="4" y1="22" x2="4" y2="15" />
                </svg>
              }
              badge={
                unresolvedReports > 0 ? (
                  <Badge color="bg-pink text-[#b4235a]">Ưu tiên</Badge>
                ) : (
                  <Badge>0 báo cáo</Badge>
                )
              }
            >
              <div className="flex justify-between text-xs text-ink-soft">
                <span>Tỷ lệ hoàn tất ứng tuyển</span>
                <b className="text-navy">{completionPct.toLocaleString("vi-VN", { maximumFractionDigits: 1 })}%</b>
              </div>
              <div className="mt-2 h-2 rounded-full bg-white/80">
                <div className="h-full rounded-full bg-[#b4235a]" style={{ width: `${completionPct}%` }} />
              </div>
            </Kpi>

            <Kpi
              title="NTD chờ xác minh"
              value={number(unverifiedRecruiters)}
              sub={`${number(usersPendingVerification)} tài khoản chờ xác minh email`}
              tone="border-violet-400/80 bg-lilac"
              icon={
                <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8">
                  <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z" />
                  <path d="m9 12 2 2 4-4" />
                </svg>
              }
              badge={
                unverifiedRecruiters > 0 ? (
                  <Badge color="bg-lilac text-[#5b34c9]">Xác minh</Badge>
                ) : (
                  <Badge>Đã xử lý</Badge>
                )
              }
            >
              <div className="flex h-9 items-end gap-1.5">
                {(activityBars.length > 0 ? activityBars : [{ date: "0", applications: 0, jobsPosted: 0 }]).map((a, i, arr) => {
                  const total = a.applications + a.jobsPosted
                  const height = Math.max(18, Math.round((total / barMax) * 100))
                  return (
                    <span
                      key={a.date + i}
                      className={`flex-1 rounded-md ${i === arr.length - 1 ? "bg-[#5b34c9]" : "bg-white/80"}`}
                      style={{ height: `${height}%` }}
                      title={`${a.date}: ${number(total)} tin & đơn ứng tuyển`}
                    />
                  )
                })}
              </div>
            </Kpi>

            <Kpi
              title="Doanh thu gói tin"
              value={formatCompactRevenue(stats.revenue)}
              sub={`${number(stats.paidTransactions)}/${number(stats.transactions)} giao dịch thành công`}
              tone="border-amber-500/75 bg-butter"
              icon={
                <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8">
                  <line x1="12" y1="1" x2="12" y2="23" />
                  <path d="M17 5H9.5a3.5 3.5 0 0 0 0 7h5a3.5 3.5 0 0 1 0 7H6" />
                </svg>
              }
              badge={<Badge color="bg-mint text-[#12793a]">{number(stats.paidTransactions)} đơn PAID</Badge>}
            >
              <div className="flex justify-between rounded-2xl bg-white/70 px-3 py-2 text-xs text-ink-soft">
                <span>Tổng cộng</span>
                <b className="text-navy">{number(stats.revenue)}đ</b>
              </div>
            </Kpi>
          </div>

          {/* Row 2: Charts */}
          <div className="mt-6 grid gap-6 xl:grid-cols-[1fr_320px]">
            <Panel>
              <PanelHead
                title="Xu hướng hoạt động vận hành"
                intro={`Biến động tin đăng, ứng tuyển, báo cáo và giao dịch trong ${RANGE_LABEL[range]}`}
                aside={
                  <span className="flex items-center gap-2 text-xs font-semibold text-ink-soft">
                    <i className="h-1 w-4 rounded-full bg-brand" />
                    Tổng phát sinh theo ngày
                  </span>
                }
              />
              <div className="mt-5 h-64">
                <LineChart series={activitySeries} />
              </div>
              <div className="mt-4 flex flex-wrap items-center justify-between gap-2 rounded-2xl bg-snow px-4 py-3 text-xs text-ink-soft">
                <span>
                  Người dùng hoạt động: <b className="text-navy">{number(stats.activeUsers)}</b> · Mới trong kỳ:{" "}
                  <b className="text-navy">{number(stats.newUsers)}</b> · Hoàn tất:{" "}
                  <b className="text-navy">{number(stats.completedApplications)}/{number(stats.applications)}</b>
                </span>
                <span>Cập nhật lúc {dateTime(data.generatedAtUtc)}</span>
              </div>
            </Panel>

            <Panel>
              <PanelHead
                title="Phân bổ dữ liệu"
                intro={`Tổng hợp số liệu ${RANGE_LABEL[range]}`}
                aside={<MoreLink href="/manager/analytics">Chi tiết</MoreLink>}
              />
              <div className="relative mx-auto my-6 size-44">
                <svg viewBox="0 0 120 120" className="-rotate-90">
                  <circle cx="60" cy="60" r="45" fill="none" stroke="#e2e8f0" strokeWidth="14" />
                  {distribution.items.map((c) => {
                    if (c.pct <= 0) return null
                    const dash = c.pct * 2.827
                    const el = (
                      <circle
                        key={c.label}
                        cx="60"
                        cy="60"
                        r="45"
                        fill="none"
                        stroke={c.color}
                        strokeWidth="14"
                        strokeDasharray={`${dash} 282.7`}
                        strokeDashoffset={-offset}
                      />
                    )
                    offset += dash
                    return el
                  })}
                </svg>
                <div className="absolute inset-0 grid place-content-center text-center">
                  <small className="text-xs font-semibold text-ink-soft">Tổng cộng</small>
                  <b className="font-display text-2xl font-extrabold text-navy">
                    {number(distribution.sum)}
                  </b>
                  <small className="text-xs text-ink-soft">mục dữ liệu</small>
                </div>
              </div>
              <ul className="space-y-3 text-sm">
                {distribution.items.map((c) => (
                  <li key={c.label} className="flex items-center gap-2">
                    <span className="size-2.5 rounded-full" style={{ background: c.color }} />
                    <span className="flex-1 text-navy">{c.label}</span>
                    <span className="text-ink-soft">{number(c.count)}</span>
                    <b className="w-12 text-right text-navy">{c.pct}%</b>
                  </li>
                ))}
              </ul>
            </Panel>
          </div>

          {/* Row 3: Action Queues & Recent Attention Items */}
          <div className="mt-6 grid gap-6 xl:grid-cols-2">
            <Panel>
              <PanelHead
                title="Hàng đợi cần xử lý ngay"
                intro="Các mục đang chờ quản lý kiểm duyệt hoặc xác minh"
              />
              <div className="mt-4 grid gap-3 sm:grid-cols-2">
                {queueItems.map((item) => (
                  <a
                    key={item.title}
                    href={item.href}
                    className="group flex flex-col justify-between rounded-2xl border-2 border-slate-400/75 bg-snow/50 p-4 transition-all hover:border-brand hover:bg-white hover:shadow-md"
                  >
                    <div className="flex items-start justify-between gap-3">
                      <span className={`grid size-10 place-items-center rounded-2xl ${item.tone}`}>
                        {item.icon}
                      </span>
                      <span className="font-display text-2xl font-extrabold text-navy group-hover:text-brand">
                        {number(item.count)}
                      </span>
                    </div>
                    <div className="mt-3">
                      <p className="font-display text-sm font-bold text-navy group-hover:text-brand">
                        {item.title}
                      </p>
                      <p className="mt-0.5 text-xs text-ink-soft">{item.desc}</p>
                    </div>
                  </a>
                ))}
              </div>
            </Panel>

            <Panel>
              <PanelHead
                title="Tác vụ chờ xử lý gần đây"
                intro="Tin tuyển dụng và báo cáo vi phạm chưa xử lý mới nhất"
                aside={<MoreLink href={queueHref}>{queueLabel}</MoreLink>}
              />
              <div className="mt-3 flex flex-wrap gap-1.5" role="tablist" aria-label="Lọc tác vụ chờ xử lý">
                {(
                  [
                    { key: "all", label: `Tất cả (${pendingJobFeedCount + pendingReportFeedCount})` },
                    { key: "jobs", label: `Duyệt tin (${pendingJobFeedCount})` },
                    { key: "reports", label: `Báo cáo (${pendingReportFeedCount})` },
                  ] as const
                ).map((item) => (
                  <button
                    key={item.key}
                    type="button"
                    role="tab"
                    aria-selected={feedFilter === item.key}
                    onClick={() => setFeedFilter(item.key)}
                    className={`rounded-full px-3 py-1 text-xs font-semibold transition-colors cursor-pointer ${
                      feedFilter === item.key
                        ? "bg-brand text-white"
                        : "bg-snow text-ink-soft hover:bg-mist hover:text-navy"
                    }`}
                  >
                    {item.label}
                  </button>
                ))}
              </div>
              {recentFeed.length > 0 ? (
                <ul className="mt-3 divide-y divide-rule">
                  {recentFeed.map((item, i) => (
                    <li key={item.key}>
                      <a
                        href={item.href}
                        className="flex items-center gap-4 rounded-xl px-2 py-3.5 transition-colors hover:bg-snow/70"
                      >
                        <span
                          className={`grid size-10 shrink-0 place-items-center rounded-2xl ${
                            ["bg-sky text-brand", "bg-pink text-[#b4235a]", "bg-butter text-[#8a6a00]", "bg-mint text-[#12793a]"][
                              i % 4
                            ]
                          }`}
                        >
                          <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8">
                            <circle cx="12" cy="12" r="10" />
                            <polyline points="12 6 12 12 16 14" />
                          </svg>
                        </span>
                        <div className="min-w-0 flex-1">
                          <div className="flex items-center gap-2">
                            <span className={`shrink-0 rounded-full px-2 py-0.5 text-[10px] font-bold ${item.badgeTone}`}>
                              {item.badge}
                            </span>
                            <p className="truncate text-sm font-semibold text-navy">{item.title}</p>
                          </div>
                          <p className="mt-0.5 truncate text-xs text-ink-soft">{item.detail}</p>
                        </div>
                        <span className="shrink-0 text-xs text-ink-soft">{dateTime(item.createdAtUtc)}</span>
                      </a>
                    </li>
                  ))}
                </ul>
              ) : (
                <div className="py-12 text-center text-sm text-ink-soft">
                  Không có tác vụ nào đang chờ xử lý trong mục đã chọn.
                </div>
              )}
            </Panel>
          </div>
        </>
      )}
    </ManagerShell>
  )
}
