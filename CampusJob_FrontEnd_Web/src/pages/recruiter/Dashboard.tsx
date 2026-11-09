import { useEffect, useState, type ReactNode } from "react"
import {
  Pill,
  RecruiterShell,
  candLabel,
  modLabel,
} from "../../components/recruiter"
import { Empty } from "../../components/seeker"
import { useStore, ractions } from "../../store"
import {
  getAiModerationBadge,
  normalizeApplicationStatus,
  recruitersApi,
  type RecruiterJobSummaryDto,
  type JobCandidateItemDto,
  type RecruiterDashboardDto,
} from "../../api"

type Range = "today" | "7d" | "30d"

const isJobOpen = (status: unknown): boolean =>
  status === 1 || String(status).toUpperCase() === "OPEN"

function Panel({ children, className = "" }: { children: ReactNode; className?: string }) {
  return (
    <section className={`rounded-[28px] bg-white p-6 shadow-[0_20px_50px_-30px_rgba(29,78,216,.45)] ${className}`}>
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
  href,
  children,
}: {
  title: string
  value: string | number
  sub: string
  icon: ReactNode
  tone: string
  badge?: ReactNode
  href?: string
  children: ReactNode
}) {
  const inner = (
    <div
      className={`group flex min-h-44 flex-col rounded-[28px] p-5 ${tone} ${
        href ? "transition-all duration-200 hover:-translate-y-1 hover:shadow-md cursor-pointer" : ""
      }`}
    >
      <div className="flex items-start justify-between gap-3">
        <p className="text-sm font-semibold text-navy group-hover:text-brand transition-colors">{title}</p>
        <span className="grid size-9 place-items-center rounded-2xl bg-white/70 text-brand group-hover:bg-white group-hover:shadow-xs transition-all">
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

  return href ? (
    <a href={href} className="block no-underline">
      {inner}
    </a>
  ) : (
    inner
  )
}

function LineChart({ values }: { values: number[] }) {
  const safeValues = values.length ? values.map((v) => (Number.isFinite(v) ? v : 0)) : [0]
  const min = Math.min(...safeValues) - 1
  const max = Math.max(...safeValues) + 1
  const diff = max - min || 1
  const points = safeValues.map((v, i) => [24 + i * 92, 220 - ((v - min) / diff) * 175])
  const line = points.map(([x, y], i) => `${i ? "L" : "M"}${x},${y}`).join(" ")
  return (
    <svg viewBox="0 0 600 250" className="h-full w-full overflow-visible" role="img" aria-label="Biểu đồ hồ sơ ứng tuyển">
      <defs>
        <linearGradient id="recruiterTrendFill" x1="0" x2="0" y1="0" y2="1">
          <stop offset="0" stopColor="#1d4ed8" stopOpacity=".22" />
          <stop offset="1" stopColor="#1d4ed8" stopOpacity="0" />
        </linearGradient>
      </defs>
      {[45, 95, 145, 195].map((y) => (
        <line key={y} x1="20" x2="580" y1={y} y2={y} stroke="#d9e3f7" strokeDasharray="4 6" />
      ))}
      <path d={`${line} L576,230 L24,230 Z`} fill="url(#recruiterTrendFill)" />
      <path d={line} fill="none" stroke="#1d4ed8" strokeWidth="3.5" strokeLinecap="round" strokeLinejoin="round" />
      {points.map(([x, y], i) => (
        <circle
          key={i}
          cx={x}
          cy={y}
          r={i === points.length - 1 ? 7 : 4}
          fill={i === points.length - 1 ? "#ffd426" : "white"}
          stroke={i === points.length - 1 ? "#0a1a4a" : "#1d4ed8"}
          strokeWidth="2.5"
        />
      ))}
      {["T2", "T3", "T4", "T5", "T6", "T7", "CN"].map((d, i) => (
        <text key={d} x={24 + i * 92} y="248" textAnchor="middle" className="fill-[#4b5a85] text-[12px] font-semibold">
          {d}
        </text>
      ))}
    </svg>
  )
}

interface PendingCandidateView {
  applicationId: number
  jobId: number
  jobTitle: string
  fullName: string
  appliedAtUtc: string
  aiScreeningStatus?: string | null
  matchedCriteriaCount: number
  totalCriteriaCount: number
}

export default function Dashboard() {
  const { recruiter: r, user } = useStore()
  const [range, setRange] = useState<Range>("7d")

  // Real backend state
  const [dashboardData, setDashboardData] = useState<RecruiterDashboardDto | null>(null)
  const [serverJobs, setServerJobs] = useState<RecruiterJobSummaryDto[]>([])
  const [serverPendingCands, setServerPendingCands] = useState<PendingCandidateView[]>([])
  const [serverPendingTotalCount, setServerPendingTotalCount] = useState<number>(0)
  const [loading, setLoading] = useState(false)

  const loadDashboardData = async () => {
    setLoading(true)
    try {
      // 1. Fetch quota into global store
      ractions.fetchQuota().catch(() => {})

      // 2. Fetch unified recruiter dashboard in ONE single API call (removes N+1 queries)
      const [dashRes, jobsRes] = await Promise.allSettled([
        recruitersApi.getDashboard(),
        recruitersApi.getMyJobs({ pageNumber: 1, pageSize: 5 }),
      ])

      if (dashRes.status === "fulfilled" && dashRes.value) {
        const d = dashRes.value
        setDashboardData(d)
        setServerPendingTotalCount(d.pendingApplicationsCount)
        if (d.recentPendingCandidates) {
          setServerPendingCands(d.recentPendingCandidates)
        }
      }

      if (jobsRes.status === "fulfilled" && jobsRes.value?.items) {
        setServerJobs(jobsRes.value.items)
      }
    } catch (err) {
      console.warn("Could not load backend dashboard data, relying on local state:", err)
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    loadDashboardData()
  }, [])

  // Unified metrics (prioritizing real backend data, fallback to mock store)
  const hasServerData = Boolean(dashboardData || serverJobs.length > 0)
  const openJobsCount = dashboardData
    ? dashboardData.openJobsCount
    : hasServerData
    ? serverJobs.filter((p) => isJobOpen(p.status)).length
    : r.postings.filter((p) => isJobOpen(p.status)).length

  const pendingCandsCount = dashboardData
    ? dashboardData.pendingApplicationsCount
    : hasServerData
    ? serverPendingTotalCount
    : r.cands.filter((c) => c.status === "PENDING").length

  const normalQuota = dashboardData?.quota?.normalPostsRemaining ?? (r?.quota?.normal ?? 0)
  const urgentQuota = dashboardData?.quota?.urgentPostsRemaining ?? (r?.quota?.urgent ?? 0)
  const lowQuota = normalQuota < 2

  // Trend data from real backend or fallback mock
  const trendData =
    dashboardData?.weeklyTrends && dashboardData.weeklyTrends.length > 0
      ? dashboardData.weeklyTrends.map((t) => t.count)
      : range === "today"
      ? [2, 3, 5, 4, 6, 7, 8]
      : range === "7d"
      ? [4, 6, 5, 8, 7, 10, 12]
      : [3, 5, 8, 9, 12, 14, 16]

  // Status breakdown of candidates
  const totalCandsCount = dashboardData
    ? dashboardData.totalApplicationsCount || 1
    : hasServerData
    ? serverJobs.reduce((acc, j) => acc + (j.totalApplications || 0), 0) || 1
    : r.cands.length || 1

  const cPending = dashboardData
    ? dashboardData.pendingApplicationsCount
    : r.cands.filter((c) => c.status === "PENDING").length

  const cOffered = dashboardData
    ? dashboardData.offeredApplicationsCount
    : r.cands.filter((c) => c.status === "OFFERED").length

  const cAccepted = dashboardData
    ? dashboardData.confirmedApplicationsCount + dashboardData.completedApplicationsCount
    : r.cands.filter((c) => c.status === "ACCEPTED" || c.status === "COMPLETED").length

  const cRejected = dashboardData
    ? dashboardData.rejectedApplicationsCount
    : Math.max(0, totalCandsCount - cPending - cOffered - cAccepted)

  const approvalRate =
    dashboardData
      ? (totalCandsCount > 0 ? Math.round((cAccepted / totalCandsCount) * 100) : 0)
      : (totalCandsCount > 1 ? Math.round((cAccepted / totalCandsCount) * 100) : 88)

  const candStats = [
    { label: "Chờ duyệt", count: cPending, pct: Math.round((cPending / totalCandsCount) * 100) || 0, color: "#3b82f6" },
    { label: "Đã gửi lời mời", count: cOffered, pct: Math.round((cOffered / totalCandsCount) * 100) || 0, color: "#f59e0b" },
    { label: "Đã chốt ca", count: cAccepted, pct: Math.round((cAccepted / totalCandsCount) * 100) || 0, color: "#10b981" },
    { label: "Đã từ chối", count: cRejected, pct: Math.round((cRejected / totalCandsCount) * 100) || 0, color: "#ef4444" },
  ]
  let offset = 0

  const userDisplayName = user?.name ? user.name.split(" ").pop() : "bạn"

  const headerActions = (
    <div className="flex flex-wrap items-center gap-2">
      <div
        role="radiogroup"
        aria-label="Khoảng thời gian"
        className="flex gap-1 rounded-full bg-white p-1 text-sm font-semibold shadow-[0_10px_30px_-20px_rgba(29,78,216,.6)]"
      >
        {(
          [
            { key: "today", label: "Hôm nay" },
            { key: "7d", label: "7 ngày qua" },
            { key: "30d", label: "30 ngày qua" },
          ] as const
        ).map((item) => (
          <button
            key={item.key}
            type="button"
            role="radio"
            aria-checked={range === item.key}
            onClick={() => setRange(item.key)}
            className={`whitespace-nowrap rounded-full px-4 py-2 transition-colors ${
              range === item.key ? "bg-brand text-white" : "text-ink-soft hover:text-navy"
            }`}
          >
            {item.label}
          </button>
        ))}
      </div>
      <a
        href="#/r/new"
        className="rounded-full bg-sun px-5 py-2.5 text-sm font-bold text-navy shadow-sm transition hover:bg-sun/90"
      >
        + Đăng tin mới
      </a>
    </div>
  )

  return (
    <RecruiterShell
      active="dash"
      title={`Chào ${userDisplayName}`}
      intro="Theo dõi tình hình đăng tin, hồ sơ ứng viên và số dư lượt đăng của doanh nghiệp bạn."
      action={headerActions}
    >
      {/* 4 Modern KPI Cards */}
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <Kpi
          href="#/r/jobs"
          title="Tin đang tuyển"
          value={openJobsCount}
          sub="Đang mở nhận hồ sơ ứng viên"
          tone="bg-sky"
          icon={
            <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8">
              <rect x="2" y="7" width="20" height="14" rx="2" />
              <path d="M16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16" />
            </svg>
          }
          badge={<Badge color="bg-mint text-[#12793a]">Đang hoạt động</Badge>}
        >
          <svg viewBox="0 0 220 34" className="h-9 w-full">
            <path
              d="M2 30 C30 27 42 24 62 25 S96 20 118 17 S150 15 172 8 S200 9 218 5"
              fill="none"
              stroke="#1d4ed8"
              strokeWidth="3"
              strokeLinecap="round"
            />
          </svg>
        </Kpi>

        <Kpi
          href="#/r/candidates"
          title="Hồ sơ chờ xử lý"
          value={pendingCandsCount}
          sub="Ứng viên mới nộp gần đây"
          tone="bg-butter"
          icon={
            <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8">
              <path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2" />
              <circle cx="9" cy="7" r="4" />
            </svg>
          }
          badge={
            pendingCandsCount > 0 ? (
              <Badge color="bg-butter text-[#8a6a00]">Cần xem xét</Badge>
            ) : (
              <Badge>0 hồ sơ</Badge>
            )
          }
        >
          <div className="flex justify-between text-xs text-ink-soft">
            <span>Tỷ lệ chốt ca</span>
            <b className="text-navy">{approvalRate}%</b>
          </div>
          <div className="mt-2 h-2 rounded-full bg-white/80 overflow-hidden">
            <div
              className="h-full rounded-full bg-[#8a6a00] transition-all duration-300"
              style={{ width: `${Math.min(100, Math.max(approvalRate, 4))}%` }}
            />
          </div>
        </Kpi>

        <Kpi
          href="#/r/packages"
          title="Lượt tin thường"
          value={normalQuota}
          sub="Dùng cho tin đăng tiêu chuẩn"
          tone="bg-mint"
          icon={
            <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8">
              <polyline points="20 6 9 17 4 12" />
            </svg>
          }
          badge={<Badge color="bg-mint text-[#12793a]">Số dư</Badge>}
        >
          <div className="flex justify-between rounded-2xl bg-white/70 px-3 py-2 text-xs text-ink-soft">
            <span>Hiệu lực</span>
            <b className="text-navy">Không thời hạn</b>
          </div>
        </Kpi>

        <Kpi
          href="#/r/packages"
          title="Lượt tin gấp"
          value={urgentQuota}
          sub="Ưu tiên tuyển gấp hàng đầu"
          tone="bg-rose-50/70 border border-rose-100"
          icon={
            <svg viewBox="0 0 24 24" className="size-4 fill-rose-600 text-rose-600" aria-hidden="true">
              <path
                fillRule="evenodd"
                d="M12.963 2.286a.75.75 0 0 0-1.071-.136 9.742 9.742 0 0 0-3.539 6.176 7.547 7.547 0 0 1-1.708-1.349.75.75 0 0 0-1.227.671C5.642 12.188 7.375 17 12 17c.338 0 .67-.025.996-.073a5.556 5.556 0 0 1-.806-2.427c-.035-.357.2-.676.549-.738a5.215 5.215 0 0 0 2.91-1.745c.243-.298.24-.73-.02-.999a4.42 4.42 0 0 1-1.042-1.928.75.75 0 0 0-.91-.565c-.389.096-.78.147-1.177.153a7.587 7.587 0 0 1 1.707-4.144.75.75 0 0 0-.244-1.248Z"
                clipRule="evenodd"
              />
              <path d="M15.82 8.76a.75.75 0 0 0-.974.225 6.22 6.22 0 0 0-.756 1.637.75.75 0 0 0 1.25.755c.343-.377.625-.806.837-1.272a.75.75 0 0 0-.357-1.345Z" />
              <path
                fillRule="evenodd"
                d="M12 18.5c-3.59 0-6.5-2.91-6.5-6.5 0-1.26.36-2.43.98-3.42C5.55 10.37 5 12.38 5 14.5 5 18.64 8.13 22 12 22s7-3.36 7-7.5c0-1.22-.29-2.38-.81-3.4-.64 1.13-1.6 2.06-2.77 2.68.05.24.08.48.08.72 0 3.59-2.91 6.5-6.5 6.5Z"
                clipRule="evenodd"
              />
            </svg>
          }
          badge={<Badge color="bg-rose-100 text-rose-700">Ưu tiên cao</Badge>}
        >
          <div className="flex justify-between rounded-2xl bg-white/70 px-3 py-2 text-xs text-ink-soft">
            <span>Hiển thị</span>
            <b className="text-navy">Gắn nhãn Tuyển gấp</b>
          </div>
        </Kpi>
      </div>

      {/* Quota Warning Alert */}
      {lowQuota && (
        <div className="mt-6 flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-sun bg-sun/30 px-5 py-4 text-sm font-semibold text-navy shadow-sm">
          <div className="flex items-center gap-2.5">
            <span className="grid size-7 place-items-center rounded-full bg-sun text-navy font-bold">
              !
            </span>
            <span>
              Số lượt đăng tin thường của bạn sắp hết (còn {normalQuota} lượt). Hãy mua thêm gói để tin tuyển dụng không bị gián đoạn.
            </span>
          </div>
          <a
            href="#/r/packages"
            className="rounded-xl bg-navy px-4 py-2 text-xs font-bold text-white transition hover:bg-brand"
          >
            Mua thêm gói đăng tin →
          </a>
        </div>
      )}

      {/* Row 2: Charts */}
      <div className="mt-6 grid gap-6 xl:grid-cols-[1fr_320px]">
        <Panel>
          <PanelHead
            title="Xu hướng ứng tuyển tuần qua"
            intro={`Lượng ứng viên nộp hồ sơ theo ${range === "today" ? "hôm nay" : range === "7d" ? "7 ngày qua" : "30 ngày qua"}`}
            aside={
              <span className="flex items-center gap-2 text-xs font-semibold text-ink-soft">
                <i className="h-1 w-4 rounded-full bg-brand" />
                Hồ sơ ứng tuyển
              </span>
            }
          />
          <div className="mt-5 h-64">
            <LineChart values={trendData} />
          </div>
          <div className="mt-4 rounded-2xl bg-snow px-4 py-3 text-sm text-ink-soft">
            <p className="flex items-center gap-2 font-medium text-navy">
              <svg viewBox="0 0 24 24" className="size-4 text-brand" fill="none" stroke="currentColor" strokeWidth="2">
                <polyline points="20 6 9 17 4 12" />
              </svg>
              Cao điểm ứng tuyển nhiều nhất vào <b>Thứ 7 & Chủ nhật</b>
            </p>
            <p className="ml-6 mt-1 text-xs">
              Mẹo: Đăng tin trước cuối tuần giúp tiếp cận được nhiều sinh viên đang tìm ca làm thêm.
            </p>
          </div>
        </Panel>

        <Panel>
          <PanelHead
            title="Trạng thái ứng viên"
            intro="Tỷ lệ phân bổ hồ sơ"
            aside={<MoreLink href="#/r/candidates">Chi tiết</MoreLink>}
          />
          <div className="relative mx-auto my-6 size-44">
            <svg viewBox="0 0 120 120" className="-rotate-90">
              {candStats.map((item) => {
                const dash = item.pct * 2.827
                const el = (
                  <circle
                    key={item.label}
                    cx="60"
                    cy="60"
                    r="45"
                    fill="none"
                    stroke={item.color}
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
              <small className="text-xs font-semibold text-ink-soft">Tổng số</small>
              <b className="font-display text-2xl font-extrabold text-navy">
                {totalCandsCount}
              </b>
              <small className="text-xs text-ink-soft">ứng viên</small>
            </div>
          </div>
          <ul className="space-y-3 text-sm">
            {candStats.map((item) => (
              <li key={item.label} className="flex items-center gap-2">
                <span className="size-2.5 rounded-full" style={{ background: item.color }} />
                <span className="flex-1 text-navy">{item.label}</span>
                <span className="text-ink-soft">{item.count}</span>
                <b className="w-12 text-right text-navy">{item.pct}%</b>
              </li>
            ))}
          </ul>
        </Panel>
      </div>

      {/* Row 3: Candidates queue & Active postings */}
      <div className="mt-6 grid gap-6 xl:grid-cols-2">
        <Panel>
          <PanelHead
            title="Hồ sơ ứng viên cần xử lý"
            intro="Các ứng viên đang chờ phản hồi phỏng vấn hoặc quyết định tuyển dụng"
            aside={<MoreLink href="#/r/candidates">Xem tất cả</MoreLink>}
          />

          {hasServerData ? (
            serverPendingCands.length ? (
              <ul className="mt-4 divide-y divide-rule">
                {serverPendingCands.map((c) => (
                  <li key={c.applicationId}>
                    <a
                      href={`#/r/candidate/${c.jobId}/${c.applicationId}`}
                      className="flex w-full items-center justify-between gap-3 py-3.5 text-left transition hover:text-brand"
                    >
                      <div className="min-w-0">
                        <div className="flex items-center gap-2">
                          <p className="truncate font-display text-sm font-bold text-navy">
                            {c.fullName}
                          </p>
                          {c.aiScreeningStatus === "COMPLETED" && (
                            <span className="rounded-full bg-emerald-50 px-2 py-0.5 text-[10px] font-bold text-emerald-700 border border-emerald-200">
                              Khớp {c.matchedCriteriaCount}/{c.totalCriteriaCount} AI
                            </span>
                          )}
                        </div>
                        <p className="mt-0.5 truncate text-xs text-ink-soft">
                          {c.jobTitle} · Ứng tuyển:{" "}
                          {c.appliedAtUtc
                            ? new Date(c.appliedAtUtc).toLocaleDateString("vi-VN", {
                                day: "2-digit",
                                month: "2-digit",
                                year: "numeric",
                              })
                            : "Hôm nay"}
                        </p>
                      </div>
                      <Pill t="Chờ duyệt" />
                    </a>
                  </li>
                ))}
              </ul>
            ) : (
              <div className="py-12 text-center text-sm text-ink-soft">
                Hiện tại không có hồ sơ nào đang chờ duyệt.
              </div>
            )
          ) : (
            /* Fallback to mock store if server data is unavailable */
            r.cands.filter((c) => c.status === "PENDING").length ? (
              <ul className="mt-4 divide-y divide-rule">
                {r.cands
                  .filter((c) => c.status === "PENDING")
                  .slice(0, 5)
                  .map((c) => (
                    <li key={c.id}>
                      <a
                        href={`#/r/candidate/${c.jobId}/${c.id}`}
                        className="flex w-full items-center justify-between gap-3 py-3.5 text-left transition hover:text-brand"
                      >
                        <div className="min-w-0">
                          <p className="truncate font-display text-sm font-bold text-navy">
                            {c.name}
                          </p>
                          <p className="mt-0.5 truncate text-xs text-ink-soft">
                            {r.postings.find((p) => p.id === c.jobId)?.title} · Ứng tuyển: {c.applied}
                          </p>
                        </div>
                        <Pill t={candLabel[c.status] || ["Chờ duyệt", "bg-sky text-brand"]} />
                      </a>
                    </li>
                  ))}
              </ul>
            ) : (
              <div className="py-12 text-center text-sm text-ink-soft">
                Hiện tại không có hồ sơ nào đang chờ duyệt.
              </div>
            )
          )}
        </Panel>

        <Panel>
          <PanelHead
            title="Tin tuyển dụng đang mở"
            intro="Các vị trí đang hoạt động trên cổng tìm việc"
            aside={<MoreLink href="#/r/jobs">Quản lý tin</MoreLink>}
          />
          {hasServerData ? (
            serverJobs.filter((j) => isJobOpen(j.status)).length ? (
              <ul className="mt-4 divide-y divide-rule">
                {serverJobs
                  .filter((j) => isJobOpen(j.status))
                  .slice(0, 5)
                  .map((p) => (
                    <li key={p.id} className="flex items-center justify-between gap-3 py-3.5">
                      <a href={`#/r/job/${p.id}`} className="min-w-0 hover:text-brand">
                        <p className="truncate font-display text-sm font-bold text-navy">
                          {p.title}
                        </p>
                        <p className="mt-0.5 text-xs text-ink-soft">
                          {p.totalApplications ?? 0} ứng viên đã nộp · {p.totalShifts ?? 0} ca làm ({p.totalVacancies ?? 0} chỉ tiêu)
                        </p>
                      </a>
                      <Pill t={getAiModerationBadge(p.aiModerationStatus)} />
                    </li>
                  ))}
              </ul>
            ) : (
              <div className="py-8">
                <Empty
                  title="Chưa có tin tuyển dụng nào đang mở"
                  text="Tạo tin tuyển dụng đầu tiên để tiếp cận hàng nghìn sinh viên năng động."
                  href="#/r/new"
                  cta="Đăng tin ngay →"
                />
              </div>
            )
          ) : (
            /* Fallback to mock store */
            r.postings.filter((p) => isJobOpen(p.status)).length ? (
              <ul className="mt-4 divide-y divide-rule">
                {r.postings
                  .filter((p) => isJobOpen(p.status))
                  .slice(0, 5)
                  .map((p) => (
                    <li key={p.id} className="flex items-center justify-between gap-3 py-3.5">
                      <a href={`#/r/job/${p.id}`} className="min-w-0 hover:text-brand">
                        <p className="truncate font-display text-sm font-bold text-navy">
                          {p.title}
                        </p>
                        <p className="mt-0.5 text-xs text-ink-soft">
                          {r.cands.filter((c) => c.jobId === p.id).length} ứng viên đã nộp · Hạn: {p.deadline}
                        </p>
                      </a>
                      <Pill t={modLabel[p.mod] || ["Đang kiểm duyệt", "bg-butter text-[#8a6a00]"]} />
                    </li>
                  ))}
              </ul>
            ) : (
              <div className="py-8">
                <Empty
                  title="Chưa có tin tuyển dụng nào đang mở"
                  text="Tạo tin tuyển dụng đầu tiên để tiếp cận hàng nghìn sinh viên năng động."
                  href="#/r/new"
                  cta="Đăng tin ngay →"
                />
              </div>
            )
          )}
        </Panel>
      </div>
    </RecruiterShell>
  )
}
