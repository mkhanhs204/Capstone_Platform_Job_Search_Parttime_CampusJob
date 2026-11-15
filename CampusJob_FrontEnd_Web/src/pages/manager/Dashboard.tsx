import { useState, type ReactNode } from "react"
import { ManagerShell } from "../../components/manager"
import { useStore } from "../../store"

type Range = "today" | "7d" | "30d"

function Panel({ children, className = "" }: { children: ReactNode; className?: string }) {
  return (
    <section className={`rounded-[28px] border-2 border-slate-400/80 bg-white p-6 shadow-[0_14px_34px_-24px_rgba(15,23,42,0.18)] ${className}`}>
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

function LineChart({ values }: { values: number[] }) {
  const min = Math.min(...values) - 2
  const max = Math.max(...values) + 1
  const points = values.map((v, i) => [24 + i * 92, 220 - ((v - min) / (max - min)) * 175])
  const line = points.map(([x, y], i) => `${i ? "L" : "M"}${x},${y}`).join(" ")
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
      <path d={`${line} L576,230 L24,230 Z`} fill="url(#managerTrendFill)" />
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

export default function MDash() {
  const { manager: m, recruiter: r, admin: a } = useStore()
  const [range, setRange] = useState<Range>("7d")

  const pendingJobs =
    r.postings.filter((p) => p.status !== "DRAFT" && p.mod === "PENDING").length +
    m.jobs.filter((j) => j.mod === "PENDING").length
  const pendingReports = m.reports.filter((x) => x.status === "PENDING").length
  const pendingCommunity = m.community.filter((c) => c.vis === "PENDING_REVIEW").length
  const blockedUsers = a.users.filter((u) => u.status === "BLOCKED").length

  const paidPurchases = [...r.purchases, ...m.tx].filter((t) => t.status === "PAID")
  const totalRev = paidPurchases.reduce((s, t) => s + t.price, 0)

  // Chart data
  const trendData =
    range === "today"
      ? [8, 12, 10, 15, 14, 18, 19]
      : range === "7d"
      ? [12, 16, 14, 20, 18, 22, 25]
      : [10, 14, 18, 22, 24, 28, 32]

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
      count: pendingReports,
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
      title: "Nội dung cộng đồng gắn cờ",
      count: pendingCommunity,
      desc: "Bài viết và bình luận bị AI phát hiện nghi vấn",
      href: "/community",
      icon: (
        <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8">
          <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" />
        </svg>
      ),
      tone: "bg-lilac text-[#5b34c9]",
    },
    {
      title: "Tài khoản bị tạm khóa / chặn",
      count: blockedUsers,
      desc: "Giám sát trạng thái hoạt động người dùng",
      href: "/manager/users",
      icon: (
        <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8">
          <circle cx="9" cy="8" r="3" />
          <path d="M3.5 19c.8-3.4 2.7-5 5.5-5s4.7 1.6 5.5 5" />
          <line x1="16" y1="13" x2="22" y2="19" />
          <line x1="22" y1="13" x2="16" y2="19" />
        </svg>
      ),
      tone: "bg-butter text-[#8a6a00]",
    },
  ]

  const categories = [
    { label: "Tin tuyển dụng", count: m.jobs.length + r.postings.length, pct: 45, color: "#1d4ed8" },
    { label: "Báo cáo vi phạm", count: m.reports.length, pct: 25, color: "#ec4899" },
    { label: "Bài viết cộng đồng", count: m.community.length, pct: 20, color: "#8b5cf6" },
    { label: "Đánh giá chất lượng", count: m.reviews.length, pct: 10, color: "#f59e0b" },
  ]
  let offset = 0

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
          className={`whitespace-nowrap rounded-full px-4 py-2 transition-colors ${
            range === r.key ? "bg-brand text-white" : "text-ink-soft hover:text-navy"
          }`}
        >
          {r.label}
        </button>
      ))}
    </div>
  )

  return (
    <ManagerShell
      active="dash"
      title="Tổng quan vận hành"
      intro="Theo dõi các hàng đợi kiểm duyệt, số liệu vận hành và xử lý nội dung trên nền tảng."
      action={rangeSwitch}
    >
      {/* 4 Modern KPI Cards */}
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <Kpi
          title="Tin chờ duyệt"
          value={pendingJobs}
          sub="Cần phê duyệt từ nhà tuyển dụng"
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
              d="M2 30 C30 27 42 24 62 25 S96 20 118 17 S150 15 172 8 S200 9 218 5"
              fill="none"
              stroke="#1d4ed8"
              strokeWidth="3"
              strokeLinecap="round"
            />
          </svg>
        </Kpi>

        <Kpi
          title="Báo cáo vi phạm"
          value={pendingReports}
          sub="Khiếu nại từ sinh viên & tuyển dụng"
          tone="border-rose-400/80 bg-pink/20"
          icon={
            <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8">
              <path d="M4 15s1-1 4-1 5 2 8 2 4-1 4-1V3s-1 1-4 1-5-2-8-2-4 1-4 1z" />
              <line x1="4" y1="22" x2="4" y2="15" />
            </svg>
          }
          badge={
            pendingReports > 0 ? (
              <Badge color="bg-pink text-[#b4235a]">Ưu tiên</Badge>
            ) : (
              <Badge>0 báo cáo</Badge>
            )
          }
        >
          <div className="flex justify-between text-xs text-ink-soft">
            <span>Tỷ lệ giải quyết</span>
            <b className="text-navy">92%</b>
          </div>
          <div className="mt-2 h-2 rounded-full bg-white/80">
            <div className="h-full w-[92%] rounded-full bg-[#b4235a]" />
          </div>
        </Kpi>

        <Kpi
          title="Cộng đồng nghi vấn"
          value={pendingCommunity}
          sub="AI quét từ khóa nhạy cảm"
          tone="border-violet-400/80 bg-lilac"
          icon={
            <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8">
              <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" />
            </svg>
          }
          badge={<Badge color="bg-lilac text-[#5b34c9]">Kiểm duyệt</Badge>}
        >
          <div className="flex h-9 items-end gap-1.5">
            {[40, 25, 38, 55, 30, 48, 80].map((h, i) => (
              <span
                key={i}
                className={`flex-1 rounded-md ${i === 6 ? "bg-[#5b34c9]" : "bg-white/80"}`}
                style={{ height: `${h}%` }}
              />
            ))}
          </div>
        </Kpi>

        <Kpi
          title="Doanh thu gói tin"
          value={totalRev > 0 ? `${(totalRev / 1000).toLocaleString("vi-VN")}k` : "0đ"}
          sub={`${paidPurchases.length} giao dịch thành công`}
          tone="border-amber-500/75 bg-butter"
          icon={
            <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8">
              <line x1="12" y1="1" x2="12" y2="23" />
              <path d="M17 5H9.5a3.5 3.5 0 0 0 0 7h5a3.5 3.5 0 0 1 0 7H6" />
            </svg>
          }
          badge={<Badge color="bg-mint text-[#12793a]">+12,5%</Badge>}
        >
          <div className="flex justify-between rounded-2xl bg-white/70 px-3 py-2 text-xs text-ink-soft">
            <span>Tổng cộng</span>
            <b className="text-navy">{totalRev.toLocaleString("vi-VN")}đ</b>
          </div>
        </Kpi>
      </div>

      {/* Row 2: Charts */}
      <div className="mt-6 grid gap-6 xl:grid-cols-[1fr_320px]">
        <Panel>
          <PanelHead
            title="Xu hướng kiểm duyệt & hoạt động"
            intro={`Lượt xử lý tác vụ theo ${range === "today" ? "hôm nay" : range === "7d" ? "7 ngày qua" : "30 ngày qua"}`}
            aside={
              <span className="flex items-center gap-2 text-xs font-semibold text-ink-soft">
                <i className="h-1 w-4 rounded-full bg-brand" />
                Lượt xử lý hoàn tất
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
              Tốc độ phản hồi trung bình: <b>15 phút/tin tuyển dụng</b>
            </p>
            <p className="ml-6 mt-1 text-xs">
              Tỷ lệ kiểm duyệt đạt tiêu chuẩn cộng đồng: 98,4%
            </p>
          </div>
        </Panel>

        <Panel>
          <PanelHead
            title="Phân bổ nội dung"
            intro="Tỷ trọng dữ liệu vận hành"
            aside={<MoreLink href="/manager/analytics">Chi tiết</MoreLink>}
          />
          <div className="relative mx-auto my-6 size-44">
            <svg viewBox="0 0 120 120" className="-rotate-90">
              {categories.map((c) => {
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
                {categories.reduce((acc, x) => acc + x.count, 0)}
              </b>
              <small className="text-xs text-ink-soft">mục dữ liệu</small>
            </div>
          </div>
          <ul className="space-y-3 text-sm">
            {categories.map((c) => (
              <li key={c.label} className="flex items-center gap-2">
                <span className="size-2.5 rounded-full" style={{ background: c.color }} />
                <span className="flex-1 text-navy">{c.label}</span>
                <span className="text-ink-soft">{c.count}</span>
                <b className="w-12 text-right text-navy">{c.pct}%</b>
              </li>
            ))}
          </ul>
        </Panel>
      </div>

      {/* Row 3: Action Queues & Recent History */}
      <div className="mt-6 grid gap-6 xl:grid-cols-2">
        <Panel>
          <PanelHead
            title="Hàng đợi cần xử lý ngay"
            intro="Các mục đang chờ quản lý đưa ra quyết định duyệt hoặc kết luận"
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
                    {item.count}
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
            title="Lịch sử xử lý gần đây"
            intro="Các quyết định duyệt tin và xử lý vi phạm gần nhất"
            aside={<MoreLink href="/manager/history">Xem tất cả</MoreLink>}
          />
          {m.history && m.history.length > 0 ? (
            <ul className="mt-4 divide-y divide-rule">
              {m.history.slice(0, 5).map((h, i) => (
                <li key={h.id} className="flex items-center gap-4 py-3.5">
                  <span
                    className={`grid size-10 shrink-0 place-items-center rounded-2xl ${
                      ["bg-sky text-brand", "bg-lilac text-[#5b34c9]", "bg-butter text-[#8a6a00]", "bg-mint text-[#12793a]"][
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
                    <p className="truncate text-sm font-semibold text-navy">{h.action}</p>
                    <p className="mt-0.5 truncate text-xs text-ink-soft">{h.detail}</p>
                  </div>
                  <span className="shrink-0 text-xs text-ink-soft">{h.at}</span>
                </li>
              ))}
            </ul>
          ) : (
            <div className="py-12 text-center text-sm text-ink-soft">
              Chưa có lịch sử thao tác nào được ghi nhận.
            </div>
          )}
        </Panel>
      </div>
    </ManagerShell>
  )
}
