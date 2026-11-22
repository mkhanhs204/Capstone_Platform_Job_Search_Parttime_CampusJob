import { useEffect, useRef, useState, type ReactNode } from "react"
import {
  Pill,
  RecruiterShell,
  candLabel,
  modLabel,
} from "../../components/recruiter"
import { Empty, initials } from "../../components/seeker"
import { useStore, ractions } from "../../store"
import {
  recruitersApi,
  type RecruiterDashboardDto,
} from "../../api"
import { getErrorMessage } from "../../api/client"

type Range = "today" | "7d" | "30d"

const isJobOpen = (status: unknown, statusName?: unknown): boolean => {
  if (statusName != null && String(statusName).trim() !== "") {
    return String(statusName).trim().toUpperCase() === "OPEN"
  }
  return status === 1 || String(status).trim().toUpperCase() === "OPEN"
}

function Panel({ children, className = "" }: { children: ReactNode; className?: string }) {
  return (
    <section className={`rounded-[28px] border border-rule bg-white p-6 shadow-sm ${className}`}>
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

function AnimatedNumber({ value, suffix = "" }: { value: number; suffix?: string }) {
  const [display, setDisplay] = useState(0)
  const prevRef = useRef(0)

  useEffect(() => {
    const target = Number.isFinite(value) ? value : 0
    if (typeof window !== "undefined" && window.matchMedia?.("(prefers-reduced-motion: reduce)").matches) {
      prevRef.current = target
      setDisplay(target)
      return
    }
    const startVal = prevRef.current
    const diff = target - startVal
    if (diff === 0) {
      setDisplay(target)
      return
    }
    const duration = 550
    const startTime = performance.now()
    let rafId = 0

    const tick = (now: number) => {
      const elapsed = Math.max(0, Math.min(1, (now - startTime) / duration))
      const eased = 1 - Math.pow(1 - elapsed, 3)
      const current = Math.max(0, Math.round(startVal + diff * eased))
      setDisplay(current)
      if (elapsed < 1) {
        rafId = requestAnimationFrame(tick)
      } else {
        prevRef.current = target
        setDisplay(target)
      }
    }

    rafId = requestAnimationFrame(tick)
    return () => cancelAnimationFrame(rafId)
  }, [value])

  return (
    <span className="tabular-nums">
      {display}
      {suffix}
    </span>
  )
}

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
  sub?: string
  icon: ReactNode
  tone: string
  badge?: ReactNode
  href?: string
  children: ReactNode
}) {
  const inner = (
    <div
      className={`group flex h-full min-h-44 flex-col rounded-[28px] p-5 ${tone} ${
        href ? "transition-all duration-200 hover:-translate-y-1 hover:shadow-md cursor-pointer" : ""
      }`}
    >
      <div className="flex items-start justify-between gap-3">
        <p className="text-sm font-semibold text-navy group-hover:text-brand transition-colors">{title}</p>
        <span className="grid size-9 place-items-center rounded-2xl bg-white/75 text-brand group-hover:bg-white group-hover:shadow-xs transition-all">
          {icon}
        </span>
      </div>
      <div className="mt-2 flex flex-wrap items-center gap-2">
        <p className="font-display text-4xl font-extrabold text-navy">
          {typeof value === "number" ? <AnimatedNumber value={value} /> : value}
        </p>
        {badge}
      </div>
      {sub && <p className="mt-1 text-xs text-ink-soft">{sub}</p>}
      <div className="mt-auto pt-3.5">{children}</div>
    </div>
  )

  return href ? (
    <a href={href} className="block h-full no-underline">
      {inner}
    </a>
  ) : (
    inner
  )
}

function MiniSparkline({ values }: { values: number[] }) {
  const safe = values.length > 1 ? values : [0, ...values]
  const min = Math.min(...safe)
  const max = Math.max(...safe)
  const diff = max - min || 1
  const pts = safe.map((v, i) => [
    4 + (i * 212) / (safe.length - 1),
    28 - ((v - min) / diff) * 22,
  ])
  const d = pts.map(([x, y], i) => `${i ? "L" : "M"}${x},${y}`).join(" ")
  return (
    <svg viewBox="0 0 220 32" className="h-8 w-full overflow-visible" aria-hidden="true">
      <path d={d} fill="none" stroke="#c2410c" strokeOpacity="0.45" strokeWidth="2.5" strokeLinecap="round" strokeLinejoin="round" />
      <circle cx={pts[pts.length - 1][0]} cy={pts[pts.length - 1][1]} r="3.5" fill="#c2410c" />
    </svg>
  )
}

function LineChart({ values, labels }: { values: number[]; labels?: string[] }) {
  const safeValues = values.length ? values.map((v) => (Number.isFinite(v) ? v : 0)) : [0]
  const min = Math.min(...safeValues) - 1
  const max = Math.max(...safeValues) + 1
  const diff = max - min || 1
  const count = safeValues.length
  const points = safeValues.map((v, i) => [
    count > 1 ? 24 + (i * 552) / (count - 1) : 300,
    220 - ((v - min) / diff) * 175,
  ])
  const line = points.map(([x, y], i) => `${i ? "L" : "M"}${x},${y}`).join(" ")
  const xLabels =
    labels && labels.length === count
      ? labels
      : count === 7
      ? ["T2", "T3", "T4", "T5", "T6", "T7", "CN"]
      : safeValues.map((_, i) => `#${i + 1}`)
  const firstX = points[0][0]
  const lastX = points[points.length - 1][0]

  const pathRef = useRef<SVGPathElement | null>(null)
  const [pathLength, setPathLength] = useState(0)
  const [drawn, setDrawn] = useState(false)
  const [hoveredIdx, setHoveredIdx] = useState<number | null>(null)
  const valuesKey = `${safeValues.join(",")}|${(labels ?? []).join(",")}`

  useEffect(() => {
    setDrawn(false)
    setHoveredIdx(null)
    const el = pathRef.current
    if (!el) return
    const len = el.getTotalLength ? el.getTotalLength() : 600
    setPathLength(len)
    const raf = requestAnimationFrame(() => {
      requestAnimationFrame(() => setDrawn(true))
    })
    return () => cancelAnimationFrame(raf)
  }, [valuesKey])

  const hoveredPoint = hoveredIdx !== null ? points[hoveredIdx] : null

  return (
    <div className="relative h-full w-full" onMouseLeave={() => setHoveredIdx(null)}>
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
        {hoveredPoint && (
          <line
            x1={hoveredPoint[0]}
            x2={hoveredPoint[0]}
            y1="25"
            y2="230"
            stroke="#93c5fd"
            strokeWidth="1.5"
            strokeDasharray="3 3"
          />
        )}
        {count > 1 && (
          <path
            d={`${line} L${lastX},230 L${firstX},230 Z`}
            fill="url(#recruiterTrendFill)"
            style={{
              opacity: drawn ? 1 : 0,
              transition: "opacity 500ms ease-out",
            }}
          />
        )}
        <path
          ref={pathRef}
          d={line}
          fill="none"
          stroke="#1d4ed8"
          strokeWidth="3.5"
          strokeLinecap="round"
          strokeLinejoin="round"
          style={
            pathLength > 0
              ? {
                  strokeDasharray: pathLength,
                  strokeDashoffset: drawn ? 0 : pathLength,
                  transition: drawn ? "stroke-dashoffset 650ms cubic-bezier(0.22, 1, 0.36, 1)" : "none",
                }
              : undefined
          }
        />
        {points.map(([x, y], i) => {
          const isHovered = hoveredIdx === i
          const isLast = i === points.length - 1
          return (
            <circle
              key={i}
              cx={x}
              cy={y}
              r={isHovered ? 8 : isLast ? 6.5 : 4}
              fill={isHovered || isLast ? "#ffd426" : "white"}
              stroke={isHovered || isLast ? "#0a1a4a" : "#1d4ed8"}
              strokeWidth="2.5"
              style={{
                opacity: drawn ? 1 : 0,
                transition: `opacity 350ms ease-out ${Math.min(450, i * 25)}ms, r 150ms ease-out`,
              }}
            />
          )
        })}
        {xLabels.map((d, i) => {
          const showLabel =
            count <= 10 || i === 0 || i === count - 1 || i % Math.ceil(count / 6) === 0
          if (!showLabel) return null
          return (
            <text
              key={`${d}-${i}`}
              x={points[i][0]}
              y="248"
              textAnchor="middle"
              className={`text-[12px] font-semibold transition-colors ${
                hoveredIdx === i ? "fill-brand font-bold" : "fill-[#4b5a85]"
              }`}
            >
              {d}
            </text>
          )
        })}
        {/* Hit zones cho hover tooltip */}
        {points.map(([x], i) => {
          const stepW = count > 1 ? 552 / (count - 1) : 120
          return (
            <rect
              key={`hit-${i}`}
              x={x - stepW / 2}
              y="15"
              width={stepW}
              height="220"
              fill="transparent"
              className="cursor-crosshair"
              onMouseEnter={() => setHoveredIdx(i)}
            />
          )
        })}
      </svg>

      {hoveredPoint && hoveredIdx !== null && (
        <div
          className="pointer-events-none absolute top-1 z-10 -translate-x-1/2 rounded-xl border border-rule bg-white/95 px-3 py-1.5 text-xs shadow-md backdrop-blur-sm"
          style={{ left: `${(hoveredPoint[0] / 600) * 100}%` }}
        >
          <span className="font-semibold text-ink-soft">{xLabels[hoveredIdx]}: </span>
          <b className="font-display text-navy">{safeValues[hoveredIdx]} hồ sơ</b>
        </div>
      )}
    </div>
  )
}

interface PendingCandidateView {
  applicationId: number
  jobId: number
  jobTitle: string
  fullName: string
  avatarUrl?: string | null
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
  const [serverPendingCands, setServerPendingCands] = useState<PendingCandidateView[]>([])
  const [serverPendingTotalCount, setServerPendingTotalCount] = useState<number>(0)
  const [dashboardError, setDashboardError] = useState<string>("")
  const [loading, setLoading] = useState(false)

  const loadDashboardData = async (selectedRange: Range) => {
    setLoading(true)
    setDashboardError("")
    try {
      ractions.fetchQuota().catch(() => {})
      const d = await recruitersApi.getDashboard(selectedRange)
      if (d) {
        setDashboardData(d)
        setServerPendingTotalCount(d.pendingApplicationsCount)
        if (d.recentPendingCandidates) {
          setServerPendingCands(d.recentPendingCandidates)
        }
      }
    } catch (err) {
      setDashboardError(
        getErrorMessage(err) || "Không thể tải dữ liệu bảng điều khiển từ hệ thống. Vui lòng thử lại.",
      )
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    void loadDashboardData(range)
  }, [range])

  // Real backend metrics (never fallback silently to fake mock data)
  const hasServerData = Boolean(dashboardData)
  const openJobsCount = dashboardData?.openJobsCount ?? 0
  const totalJobsCount = dashboardData?.totalJobsCount ?? 0

  const pendingCandsCount = dashboardData?.pendingApplicationsCount ?? serverPendingTotalCount

  const normalQuota = dashboardData?.quota?.normalPostsRemaining ?? (r?.quota?.normal ?? 0)
  const urgentQuota = dashboardData?.quota?.urgentPostsRemaining ?? (r?.quota?.urgent ?? 0)
  const lowQuota = hasServerData && (normalQuota < 2 || urgentQuota === 0)

  // Trend data from real backend (filtered by selected range)
  const rawTrends = dashboardData?.weeklyTrends ?? []
  const trendData =
    rawTrends.length > 0
      ? rawTrends.map((t) => t.count)
      : [0, 0, 0, 0, 0, 0, 0]

  const trendLabels =
    rawTrends.length > 0
      ? rawTrends.map((t, idx) => (t as { dayLabel?: string }).dayLabel || `#${idx + 1}`)
      : undefined

  const maxTrendVal = Math.max(...trendData, 0)
  const peakIdx = trendData.indexOf(maxTrendVal)
  const peakLabel =
    trendLabels?.[peakIdx] ??
    (["T2", "T3", "T4", "T5", "T6", "T7", "CN"][peakIdx] || "gần đây")

  // Status breakdown of candidates
  const totalCandsCount = dashboardData?.totalApplicationsCount ?? 0

  const cPending = dashboardData?.pendingApplicationsCount ?? 0

  const cOffered = dashboardData?.offeredApplicationsCount ?? 0

  const cConfirmedOnly = dashboardData?.confirmedApplicationsCount ?? 0

  const cCompleted = dashboardData?.completedApplicationsCount ?? 0

  const cAccepted = cConfirmedOnly + cCompleted

  const cRejected = dashboardData?.rejectedApplicationsCount ?? 0

  const approvalRate =
    totalCandsCount > 0 ? Math.round((cAccepted / totalCandsCount) * 100) : 0

  const donutTotal = Math.max(1, cPending + cOffered + cAccepted + cRejected)

  const candStats = [
    { label: "Chờ duyệt", count: cPending, pct: Math.round((cPending / donutTotal) * 100) || 0, color: "#3b82f6" },
    { label: "Đã gửi lời mời", count: cOffered, pct: Math.round((cOffered / donutTotal) * 100) || 0, color: "#f59e0b" },
    { label: "Đã chốt ca", count: cAccepted, pct: Math.round((cAccepted / donutTotal) * 100) || 0, color: "#10b981" },
    { label: "Đã từ chối", count: cRejected, pct: Math.round((cRejected / donutTotal) * 100) || 0, color: "#ef4444" },
  ]
  const rangeLabel = range === "today" ? "Hôm nay" : range === "7d" ? "7 ngày qua" : "30 ngày qua"
  const [donutReady, setDonutReady] = useState(false)
  const [hoveredStatIdx, setHoveredStatIdx] = useState<number | null>(null)
  useEffect(() => {
    const raf = requestAnimationFrame(() => setDonutReady(true))
    return () => cancelAnimationFrame(raf)
  }, [])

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
      {dashboardError && (
        <div
          role="alert"
          className="mb-5 flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-danger/30 bg-danger/10 px-5 py-3.5 text-sm font-medium text-danger"
        >
          <span>⚠️ {dashboardError}</span>
          <button
            type="button"
            onClick={() => void loadDashboardData(range)}
            className="rounded-xl bg-danger px-3.5 py-1.5 text-xs font-bold text-white transition hover:opacity-90 cursor-pointer"
          >
            Thử lại
          </button>
        </div>
      )}

      {/* 4 Modern KPI Cards */}
      <div className={`grid gap-4 sm:grid-cols-2 lg:grid-cols-4 transition-opacity duration-200 ${loading ? "opacity-70" : "opacity-100"}`}>
        <Kpi
          href="#/r/jobs?status=Open"
          title="Tin đang tuyển"
          value={openJobsCount}
          tone="bg-sky"
          icon={
            <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8">
              <rect x="2" y="7" width="20" height="14" rx="2" />
              <path d="M16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16" />
            </svg>
          }
          badge={
            <Badge color="bg-white/85 text-[#12793a]">
              <span className="inline-flex items-center gap-1.5">
                {openJobsCount > 0 && (
                  <span className="relative flex size-2">
                    <span className="absolute inline-flex h-full w-full animate-ping rounded-full bg-emerald-500 opacity-75" />
                    <span className="relative inline-flex size-2 rounded-full bg-emerald-600" />
                  </span>
                )}
                Đang hoạt động
              </span>
            </Badge>
          }
        >
          <div className="flex justify-between rounded-2xl bg-white/75 px-3 py-2 text-xs text-ink-soft">
            <span>Tổng tin đã tạo</span>
            <b className="text-navy"><AnimatedNumber value={totalJobsCount} /> tin</b>
          </div>
        </Kpi>

        <Kpi
          href="#/r/candidates?status=Pending"
          title="Hồ sơ chờ xử lý"
          value={pendingCandsCount}
          tone="bg-butter"
          icon={
            <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8">
              <path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2" />
              <circle cx="9" cy="7" r="4" />
            </svg>
          }
          badge={
            pendingCandsCount > 0 ? (
              <Badge color="bg-white/85 text-[#8a6a00]">
                <span className="inline-flex items-center gap-1.5">
                  <span className="relative flex size-2">
                    <span className="absolute inline-flex h-full w-full animate-ping rounded-full bg-amber-500 opacity-75" />
                    <span className="relative inline-flex size-2 rounded-full bg-amber-600" />
                  </span>
                  Cần duyệt
                </span>
              </Badge>
            ) : (
              <Badge color="bg-white/85 text-ink-soft">Đã xử lý hết</Badge>
            )
          }
        >
          <div className="flex justify-between rounded-2xl bg-white/75 px-3 py-2 text-xs text-ink-soft">
            <span>Đang mời ({rangeLabel.toLowerCase()})</span>
            <b className="text-navy"><AnimatedNumber value={cOffered} /> hồ sơ</b>
          </div>
        </Kpi>

        <Kpi
          href="#/r/candidates?status=Confirmed"
          title="Đã chốt ca / Nhận việc"
          value={cAccepted}
          sub={`${cConfirmedOnly} đang chốt · ${cCompleted} hoàn thành`}
          tone="bg-mint"
          icon={
            <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8">
              <polyline points="20 6 9 17 4 12" />
            </svg>
          }
          badge={<Badge color="bg-white/85 text-[#12793a]">{rangeLabel}</Badge>}
        >
          <div className="space-y-1.5">
            <div className="flex justify-between text-xs text-ink-soft">
              <span>Tỷ lệ chốt việc</span>
              <b className="text-navy"><AnimatedNumber value={approvalRate} suffix="%" /></b>
            </div>
            <div className="h-2 rounded-full bg-white/80 overflow-hidden">
              <div
                className="h-full rounded-full bg-[#12793a] transition-all duration-500 ease-out"
                style={{ width: `${Math.min(100, Math.max(approvalRate, approvalRate > 0 ? 6 : 0))}%` }}
              />
            </div>
          </div>
        </Kpi>

        <Kpi
          href="#/r/candidates"
          title="Tổng hồ sơ đã nhận"
          value={dashboardData?.totalApplicationsCount ?? 0}
          tone="bg-peach"
          icon={
            <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8">
              <path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z" />
              <polyline points="14 2 14 8 20 8" />
            </svg>
          }
          badge={<Badge color="bg-white/85 text-[#a24b00]">{rangeLabel}</Badge>}
        >
          <MiniSparkline values={trendData} />
        </Kpi>
      </div>

      {/* Quota Warning Alert */}
      {lowQuota && (
        <div className="mt-6 flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-sun bg-sun/30 px-5 py-4 text-sm font-semibold text-navy shadow-sm">
          <div className="flex items-center gap-2.5">
            <span className="grid size-7 shrink-0 place-items-center rounded-full bg-sun text-navy font-bold">
              !
            </span>
            <span>
              {normalQuota === 0
                ? "Bạn đã hết lượt đăng tin thường (còn 0 lượt)."
                : normalQuota === 1
                ? "Số lượt đăng tin thường của bạn sắp hết (còn 1 lượt)."
                : "Bạn đã hết lượt đăng tin gấp (còn 0 lượt)."}{" "}
              {normalQuota < 2 && urgentQuota === 0 ? "Lượt tin gấp hiện cũng còn 0 lượt. " : ""}
              Hãy mua thêm gói để việc tuyển dụng không bị gián đoạn.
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
      <div className={`mt-6 grid gap-6 xl:grid-cols-[1fr_320px] transition-opacity duration-200 ${loading ? "opacity-70" : "opacity-100"}`}>
        <Panel>
          <PanelHead
            title={`Xu hướng ứng tuyển ${rangeLabel.toLowerCase()}`}
            intro={`Lượng ứng viên nộp hồ sơ theo ${range === "today" ? "các khung giờ hôm nay" : range === "7d" ? "7 ngày qua" : "30 ngày qua"}`}
            aside={
              <span className="flex items-center gap-2 text-xs font-semibold text-ink-soft">
                <i className="h-1 w-4 rounded-full bg-brand" />
                Hồ sơ ứng tuyển
              </span>
            }
          />
          <div className="mt-5 h-64">
            {loading && !dashboardData ? (
              <div className="h-full w-full animate-pulse rounded-2xl bg-snow" />
            ) : (
              <LineChart values={trendData} labels={trendLabels} />
            )}
          </div>
          <div className="mt-4 rounded-2xl bg-snow px-4 py-3 text-sm text-ink-soft">
            <p className="flex items-center gap-2 font-medium text-navy">
              <svg viewBox="0 0 24 24" className="size-4 text-brand" fill="none" stroke="currentColor" strokeWidth="2">
                <polyline points="20 6 9 17 4 12" />
              </svg>
              {maxTrendVal > 0 ? (
                <>Cao điểm ứng tuyển gần nhất: <b>{peakLabel}</b> ({maxTrendVal} hồ sơ)</>
              ) : (
                <>Chưa có hồ sơ ứng tuyển mới trong khoảng thời gian đã chọn</>
              )}
            </p>
          </div>
        </Panel>

        <Panel>
          <PanelHead
            title="Trạng thái ứng viên"
            intro={`Phân bổ trong ${rangeLabel.toLowerCase()}`}
            aside={<MoreLink href="#/r/candidates">Chi tiết</MoreLink>}
          />
          <div className="relative mx-auto my-6 size-44" onMouseLeave={() => setHoveredStatIdx(null)}>
            <svg viewBox="0 0 120 120" className="-rotate-90" role="img" aria-label="Biểu đồ tỷ lệ trạng thái ứng viên">
              <circle cx="60" cy="60" r="45" fill="none" stroke="#eef3fc" strokeWidth="14" />
              {(() => {
                let offset = 0
                return candStats.map((item, idx) => {
                  const dash = donutReady ? item.pct * 2.827 : 0
                  const currentOffset = offset
                  offset += dash
                  const isHovered = hoveredStatIdx === idx
                  const dimmed = hoveredStatIdx !== null && !isHovered
                  return (
                    <circle
                      key={item.label}
                      cx="60"
                      cy="60"
                      r="45"
                      fill="none"
                      stroke={item.color}
                      strokeWidth={isHovered ? 18 : 14}
                      strokeDasharray={`${dash} 282.7`}
                      strokeDashoffset={-currentOffset}
                      className="cursor-pointer"
                      onMouseEnter={() => setHoveredStatIdx(idx)}
                      style={{
                        opacity: dimmed ? 0.35 : 1,
                        transition:
                          "stroke-dasharray 600ms cubic-bezier(0.22, 1, 0.36, 1), stroke-dashoffset 600ms cubic-bezier(0.22, 1, 0.36, 1), stroke-width 180ms ease, opacity 180ms ease",
                      }}
                    />
                  )
                })
              })()}
            </svg>
            <div className="pointer-events-none absolute inset-0 grid place-content-center text-center px-4">
              {hoveredStatIdx !== null && candStats[hoveredStatIdx] ? (
                <>
                  <small className="text-[11px] font-semibold text-ink-soft truncate">
                    {candStats[hoveredStatIdx].label}
                  </small>
                  <b className="font-display text-2xl font-extrabold text-navy">
                    {candStats[hoveredStatIdx].count}
                  </b>
                  <small className="text-xs font-bold text-brand">
                    {candStats[hoveredStatIdx].pct}%
                  </small>
                </>
              ) : (
                <>
                  <small className="text-xs font-semibold text-ink-soft">Tổng số</small>
                  <b className="font-display text-2xl font-extrabold text-navy">
                    <AnimatedNumber value={dashboardData ? cPending + cOffered + cAccepted + cRejected : totalCandsCount} />
                  </b>
                  <small className="text-xs text-ink-soft">ứng viên</small>
                </>
              )}
            </div>
          </div>
          <ul className="space-y-1.5 text-sm" onMouseLeave={() => setHoveredStatIdx(null)}>
            {candStats.map((item, idx) => (
              <li
                key={item.label}
                onMouseEnter={() => setHoveredStatIdx(idx)}
                className={`flex items-center gap-2 rounded-xl px-2.5 py-1.5 transition-colors cursor-pointer ${
                  hoveredStatIdx === idx ? "bg-snow" : ""
                }`}
              >
                <span className="size-2.5 rounded-full" style={{ background: item.color }} />
                <span className="flex-1 text-navy">{item.label}</span>
                <span className="text-ink-soft tabular-nums">
                  <AnimatedNumber value={item.count} />
                </span>
                <b className="w-12 text-right text-navy tabular-nums">
                  <AnimatedNumber value={item.pct} suffix="%" />
                </b>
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
            intro="Các hồ sơ mới nộp đang chờ bạn xem xét và gửi lời mời"
            aside={<MoreLink href="#/r/candidates">Xem tất cả</MoreLink>}
          />

          {loading && !dashboardData ? (
            <div className="mt-4 space-y-3">
              {[1, 2, 3].map((idx) => (
                <div key={idx} className="h-12 rounded-2xl bg-snow animate-pulse" />
              ))}
            </div>
          ) : hasServerData ? (
            serverPendingCands.length ? (
              <ul className="mt-4 divide-y divide-rule">
                {serverPendingCands.map((c) => (
                  <li key={c.applicationId}>
                    <a
                      href={`#/r/candidate/${c.jobId}/${c.applicationId}`}
                      className="flex w-full items-center justify-between gap-3 py-3 text-left transition hover:text-brand"
                    >
                      <div className="flex items-center gap-3 min-w-0">
                        {c.avatarUrl ? (
                          <img
                            src={c.avatarUrl}
                            alt={c.fullName}
                            className="size-9 shrink-0 rounded-full object-cover border border-rule"
                          />
                        ) : (
                          <span className="grid size-9 shrink-0 place-items-center rounded-full bg-sky font-display text-xs font-bold text-brand">
                            {initials(c.fullName)}
                          </span>
                        )}
                        <div className="min-w-0">
                          <div className="flex items-center gap-2">
                            <p className="truncate font-display text-sm font-bold text-navy">
                              {c.fullName}
                            </p>
                            {c.aiScreeningStatus === "COMPLETED" && (
                              <span className="shrink-0 rounded-full bg-emerald-50 px-2 py-0.5 text-[10px] font-bold text-emerald-700 border border-emerald-200">
                                {c.matchedCriteriaCount}/{c.totalCriteriaCount} AI
                              </span>
                            )}
                          </div>
                          <p className="mt-0.5 truncate text-xs text-ink-soft">
                            {c.jobTitle} ·{" "}
                            {c.appliedAtUtc
                              ? new Date(c.appliedAtUtc).toLocaleDateString("vi-VN", {
                                  day: "2-digit",
                                  month: "2-digit",
                                })
                              : "Hôm nay"}
                          </p>
                        </div>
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
            (dashboardData?.recentJobs ?? []).filter((j) => isJobOpen(j.status, j.statusName)).length ? (
              <ul className="mt-4 divide-y divide-rule">
                {(dashboardData?.recentJobs ?? [])
                  .filter((j) => isJobOpen(j.status, j.statusName))
                  .slice(0, 5)
                  .map((p) => (
                    <li key={p.id} className="flex items-center justify-between gap-3 py-3.5">
                      <a href={`#/r/job/${p.id}`} className="min-w-0 hover:text-brand">
                        <p className="truncate font-display text-sm font-bold text-navy">
                          {p.title}
                        </p>
                        <p className="mt-0.5 text-xs text-ink-soft">
                          {p.totalApplications ?? 0} ứng viên đã nộp{p.shiftsCount > 0 ? ` · ${p.shiftsCount} ca làm` : ""}
                        </p>
                      </a>
                      <Pill t={["Đang tuyển", "bg-mint text-[#12793a]"]} />
                    </li>
                  ))}
              </ul>
            ) : (
              <div className="py-8">
                <Empty
                  title="Chưa có tin tuyển dụng nào đang mở"
                  text="Tạo tin tuyển dụng đầu tiên để tiếp cận hàng nghìn ứng viên phù hợp."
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
                  text="Tạo tin tuyển dụng đầu tiên để tiếp cận hàng nghìn ứng viên phù hợp."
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
