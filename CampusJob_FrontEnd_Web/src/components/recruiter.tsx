import { useState, type ReactNode } from "react"
import { Button } from "./ui"
import { Modal, areaCls, initials } from "./seeker"
import {
  OFFER_MS,
  ractions,
  actions,
  type CandStatus,
  type Candidate,
  type Criterion,
  type Mod,
  type PostStatus,
  type Posting,
  useStore,
} from "../store"

export const recruiterNav = [
  { key: "dash", label: "Tổng quan", href: "#/r" },
  { key: "jobs", label: "Tin tuyển dụng", href: "#/r/jobs" },
  { key: "candidates", label: "Ứng viên", href: "#/r/candidates" },
  { key: "packages", label: "Gói đăng tin", href: "#/r/packages" },
  { key: "company", label: "Hồ sơ nhà tuyển dụng", href: "#/r/company" },
  { key: "notifications", label: "Thông báo", href: "#/notifications" },
  { key: "account", label: "Tài khoản", href: "#/r/account" },
]

export const candLabel: Record<CandStatus, [string, string]> = {
  PENDING: ["Chờ xử lý", "bg-sky text-brand"],
  OFFERED: ["Đã gửi lời mời", "bg-butter text-[#8a6a00]"],
  ACCEPTED: ["Đã nhận việc", "bg-mint text-[#12793a]"],
  REJECTED: ["Đã từ chối", "bg-pink text-[#b4235a]"],
  COMPLETED: ["Hoàn thành", "bg-lilac text-[#5b34c9]"],
  NO_SHOW: ["Vắng mặt", "bg-mist text-ink-soft"],
}

export const postLabel: Record<PostStatus, [string, string]> = {
  DRAFT: ["Bản nháp", "bg-mist text-ink-soft"],
  OPEN: ["Đang tuyển", "bg-mint text-[#12793a]"],
  CLOSED: ["Đã đóng", "bg-pink text-[#b4235a]"],
}

export const modLabel: Record<Mod, [string, string]> = {
  PENDING: ["Đang kiểm duyệt", "bg-butter text-[#8a6a00]"],
  APPROVED: ["Đã duyệt", "bg-mint text-[#12793a]"],
  CHANGES_REQUESTED: ["Cần chỉnh sửa", "bg-peach text-[#a24b00]"],
  REJECTED: ["Bị từ chối", "bg-pink text-[#b4235a]"],
}

export const Pill = ({ t }: { t?: [string, string] | string | null }) => {
  if (!t) return null
  if (typeof t === "string") {
    const isApproved = t.toLowerCase().includes("duyệt") && !t.toLowerCase().includes("chờ")
    const color = isApproved ? "bg-mint text-[#12793a]" : "bg-butter text-[#8a6a00]"
    return (
      <span className={`whitespace-nowrap rounded-full px-3 py-1 text-xs font-bold ${color}`}>
        {t}
      </span>
    )
  }
  return (
    <span className={`whitespace-nowrap rounded-full px-3 py-1 text-xs font-bold ${t[1] || "bg-sky text-brand"}`}>
      {t[0] || ""}
    </span>
  )
}

export const payOf = (p: Posting) => {
  const f = (n: number) => n.toLocaleString("vi-VN")
  return `${p.min === p.max ? f(p.min) : `${f(p.min)} – ${f(p.max)}`}đ/${p.unit}`
}

const navIcons: Record<string, ReactNode> = {
  dash: <><rect x="4" y="4" width="6" height="6" rx="1" /><rect x="14" y="4" width="6" height="6" rx="1" /><rect x="4" y="14" width="6" height="6" rx="1" /><rect x="14" y="14" width="6" height="6" rx="1" /></>,
  jobs: <><rect x="2" y="7" width="20" height="14" rx="2" /><path d="M16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16" /></>,
  candidates: <><path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2" /><circle cx="9" cy="7" r="4" /><path d="M22 21v-2a4 4 0 0 0-3-3.87" /><path d="M16 3.13a4 4 0 0 1 0 7.75" /></>,
  packages: <><path d="m16.5 9.4-9-5.19M21 16V8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73l7 4a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16z" /><polyline points="3.27 6.96 12 12.01 20.73 6.96" /><line x1="12" y1="22.08" x2="12" y2="12" /></>,
  company: <><path d="M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2" /><circle cx="12" cy="7" r="4" /></>,
  notifications: <><path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9" /><path d="M10.3 21a1.94 1.94 0 0 0 3.4 0" /></>,
  account: <><circle cx="8" cy="15" r="4" /><path d="m11 12 8-8M16 7l2 2M14 9l2 2" /></>,
}

const eyebrow: Record<string, string> = {
  dash: "Không gian tuyển dụng",
  jobs: "Quản lý tuyển dụng",
  new: "Đăng tin tuyển dụng",
  candidates: "Hồ sơ ứng viên",
  packages: "Dịch vụ đăng tin",
  company: "Thông tin nhà tuyển dụng",
  notifications: "Cập nhật mới",
  account: "Tài khoản cá nhân",
}

const NavSvg = ({ k, c = "size-[18px]" }: { k: string; c?: string }) => (
  <svg viewBox="0 0 24 24" className={c} fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    {navIcons[k] ?? <circle cx="12" cy="12" r="8" />}
  </svg>
)

export function RecruiterShell({
  active,
  title,
  titleClassName,
  intro,
  children,
  action,
  compact = false,
}: {
  active: string
  title: string
  titleClassName?: string
  intro?: string
  children: ReactNode
  action?: ReactNode
  compact?: boolean
}) {
  const { user, recruiter, unreadNotificationCount } = useStore()
  const unread = unreadNotificationCount
  const [q, setQ] = useState("")

  if (!user) return null

  const current = recruiterNav.find((n) => n.key === active)
  const breadcrumbLabel =
    current?.key === "account"
      ? "Tài khoản"
      : current?.label ?? (active === "new" ? "Đăng tin tuyển dụng" : title)

  const search = (e: React.FormEvent) => {
    e.preventDefault()
    const hit = recruiterNav.find((n) => n.label.toLowerCase().includes(q.trim().toLowerCase()))
    if (q.trim() && hit) {
      window.location.hash = hit.href
      setQ("")
    }
  }

  const logout = () => {
    actions.logout()
    window.location.hash = "#/home"
  }

  const companyName = recruiter.company.name || user.name

  return (
    <div className="flex min-h-screen bg-snow">
      {/* Sidebar */}
      <aside className="sticky top-0 hidden h-screen w-64 shrink-0 flex-col border-r border-rule bg-white lg:flex">
        <a href="#/home" className="flex items-center gap-3 px-6 py-5">
          <span className="grid size-10 place-items-center rounded-2xl bg-navy text-sun">
            <svg viewBox="0 0 40 32" className="h-5 w-6" aria-hidden>
              <path d="M20 2 2 10l18 8 18-8z" fill="currentColor" />
              <path d="M9 15v8c0 3 5 6 11 6s11-3 11-6v-8l-11 5z" fill="#7aa2ff" />
            </svg>
          </span>
          <span>
            <b className="block font-display text-lg leading-tight text-navy">
              Campus<span className="text-brand">Job</span>
            </b>
            <small className="text-[10px] font-semibold uppercase tracking-wider text-ink-soft">
              Recruiter Hub
            </small>
          </span>
        </a>

        <p className="px-6 pb-2 pt-3 text-[11px] font-bold uppercase tracking-wider text-ink-soft">
          Nhà tuyển dụng
        </p>

        <nav className="flex-1 space-y-1 overflow-y-auto px-3" aria-label="Chức năng nhà tuyển dụng">
          {recruiterNav
            .filter((n) => n.key !== "account")
            .map((n) => {
              const on = active === n.key || (active === "new" && n.key === "jobs")
              return (
                <a
                  key={n.key}
                  href={n.href}
                  aria-current={on ? "page" : undefined}
                  className={`relative flex items-center gap-3 rounded-2xl px-4 py-2.5 text-sm font-medium transition-colors ${
                    on
                      ? "bg-brand text-white shadow-[0_8px_20px_-10px_rgba(29,78,216,.8)]"
                      : "text-ink-soft hover:bg-mist hover:text-navy"
                  }`}
                >
                  <NavSvg k={n.key} />
                  <span>{n.label}</span>
                  {n.key === "notifications" && unread > 0 && (
                    <span className={`ml-auto rounded-full px-2 py-0.5 text-[11px] font-bold ${on ? "bg-sun text-navy" : "bg-brand text-white"}`}>
                      {unread}
                    </span>
                  )}
                  {on && n.key !== "notifications" && <span className="absolute right-3 h-4 w-1 rounded-full bg-sun" />}
                </a>
              )
            })}
        </nav>

        {/* Quota Mini Widget in Sidebar */}
        <div className="mx-3 mb-2 rounded-[20px] bg-sky/40 p-3.5 text-xs text-navy">
          <div className="flex items-center justify-between font-semibold">
            <span>Số dư tin đăng</span>
            <a href="#/r/packages" className="font-bold text-brand hover:underline">
              + Mua thêm
            </a>
          </div>
          <div className="mt-2 flex items-center justify-between text-ink-soft">
            <span>Tin thường:</span>
            <b className="text-navy">{recruiter.quota.normal} lượt</b>
          </div>
          <div className="mt-1 flex items-center justify-between text-ink-soft">
            <span>Tin gấp:</span>
            <b className="text-[#a24b00]">{recruiter.quota.urgent} lượt</b>
          </div>
        </div>

        {/* User Card */}
        <div className="m-3 rounded-[22px] bg-snow p-4 ring-1 ring-rule">
          <div className="flex items-center gap-3">
            {user?.avatarUrl ? (
              <img src={user.avatarUrl} alt={companyName} className="size-10 shrink-0 rounded-full object-cover shadow-xs" />
            ) : (
              <span className="grid size-10 shrink-0 place-items-center rounded-full bg-navy font-display text-sm font-bold text-sun">
                {initials(companyName)}
              </span>
            )}
            <div className="min-w-0">
              <b className="block truncate text-sm text-navy">{companyName}</b>
              <small className="flex items-center gap-1 text-xs text-ink-soft">
                {recruiter.company.verified ? (
                  <span className="font-medium text-[#12793a]">✓ Đã xác minh</span>
                ) : (
                  <span>Chưa xác minh</span>
                )}
              </small>
            </div>
          </div>
          <div className="mt-3 space-y-0.5 border-t border-rule pt-3 text-sm">
            <a
              href="#/r/account"
              aria-current={active === "account" ? "page" : undefined}
              className={`flex items-center gap-2.5 rounded-xl px-2 py-1.5 font-medium hover:bg-white ${
                active === "account" ? "text-brand" : "text-ink-soft hover:text-navy"
              }`}
            >
              <NavSvg k="account" c="size-4" />
              Tài khoản
            </a>
            <button
              onClick={logout}
              className="flex w-full items-center gap-2.5 rounded-xl px-2 py-1.5 font-medium text-ink-soft hover:bg-white hover:text-danger"
            >
              <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <path d="M10 5H5v14h5M14 8l4 4-4 4M8 12h10" />
              </svg>
              Đăng xuất
            </button>
          </div>
        </div>
      </aside>

      {/* Main Content Area */}
      <div className="flex min-w-0 flex-1 flex-col">
        {/* Top Navbar */}
        <header className="sticky top-0 z-30 border-b border-rule bg-white/90 backdrop-blur">
          <div className="flex h-16 items-center justify-between gap-4 px-5 lg:px-8">
            <p className="truncate text-sm text-ink-soft">
              <a href="#/home" className="hover:text-brand">CampusJob</a>
              <span className="mx-2">/</span>
              <b className="font-semibold text-navy">{breadcrumbLabel}</b>
            </p>

            <div className="flex items-center gap-2.5">
              {/* Cụm chuyển nhanh sang Cổng thông tin chung của dự án */}
              <div className="hidden items-center gap-1 rounded-full border border-rule bg-snow p-1 text-xs font-semibold text-ink-soft md:flex">
                <a
                  href="#/home"
                  className="rounded-full px-3 py-1.5 transition-colors hover:bg-white hover:text-brand"
                  title="Xem Trang chủ giới thiệu dự án"
                >
                  🌐 Trang chủ
                </a>
                <a
                  href="#/jobs"
                  className="rounded-full px-3 py-1.5 transition-colors hover:bg-white hover:text-brand"
                  title="Xem danh sách việc làm công khai"
                >
                  🔍 Chợ việc làm
                </a>
                <a
                  href="#/community"
                  className="rounded-full px-3 py-1.5 transition-colors hover:bg-white hover:text-brand"
                  title="Truy cập trang Cộng đồng"
                >
                  💬 Cộng đồng
                </a>
              </div>

              <form onSubmit={search} className="relative hidden sm:block">
                <span className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 text-ink-soft">
                  <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" aria-hidden="true">
                    <circle cx="11" cy="11" r="6" />
                    <path d="m16 16 4 4" />
                  </svg>
                </span>
                <input
                  aria-label="Tìm trong console"
                  list="recruiter-nav"
                  value={q}
                  onChange={(e) => setQ(e.target.value)}
                  placeholder="Tìm chức năng..."
                  className="h-10 w-64 rounded-full border-2 border-rule bg-snow pl-10 pr-12 text-sm focus:border-brand focus:bg-white focus:outline-none"
                />
                <kbd className="absolute right-3 top-1/2 -translate-y-1/2 rounded-md bg-white px-1.5 text-[10px] font-semibold text-ink-soft ring-1 ring-rule">
                  ⌘K
                </kbd>
                <datalist id="recruiter-nav">
                  {recruiterNav.map((n) => (
                    <option key={n.key} value={n.label} />
                  ))}
                </datalist>
              </form>

              {/* Chỉ hiện Số dư trên màn hình nhỏ (< lg) khi Sidebar trái đang ẩn */}
              <a
                href="#/notifications"
                title="Thông báo"
                aria-label="Thông báo"
                className="relative grid size-10 place-items-center rounded-full border-2 border-rule text-ink-soft hover:border-brand hover:text-brand"
              >
                <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9" />
                  <path d="M10.3 21a1.94 1.94 0 0 0 3.4 0" />
                </svg>
                {unread > 0 && (
                  <span className="absolute -top-1 -right-1 flex min-w-4 h-4 items-center justify-center rounded-full bg-brand px-1 text-[10px] font-bold text-white shadow-xs">
                    <span className="absolute -inset-0.5 rounded-full bg-brand/50 animate-ping" />
                    <span className="relative z-10">{unread > 99 ? "99+" : unread}</span>
                  </span>
                )}
              </a>

              <a
                href="#/r/packages"
                className="flex items-center gap-1.5 rounded-full bg-snow px-3.5 py-1.5 text-xs font-semibold text-navy hover:bg-mist lg:hidden"
              >
                <span>Số dư:</span>
                <b className="text-brand">{recruiter.quota.normal} thường</b>
                <span>·</span>
                <b className="text-[#a24b00]">{recruiter.quota.urgent} khẩn</b>
              </a>

              <button
                onClick={logout}
                aria-label="Đăng xuất"
                className="grid size-10 place-items-center rounded-full border-2 border-rule text-ink-soft hover:border-danger hover:text-danger lg:hidden"
              >
                <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <path d="M10 5H5v14h5M14 8l4 4-4 4M8 12h10" />
                </svg>
              </button>
            </div>
          </div>

          {/* Mobile Navigation */}
          <nav className="flex gap-1 overflow-x-auto px-4 pb-3 lg:hidden" aria-label="Chức năng nhà tuyển dụng">
            {recruiterNav.map((n) => (
              <a
                key={n.key}
                href={n.href}
                aria-current={active === n.key ? "page" : undefined}
                className={`flex shrink-0 items-center gap-2 whitespace-nowrap rounded-full px-4 py-2 text-sm font-medium ${
                  active === n.key ? "bg-brand text-white" : "bg-snow text-ink-soft"
                }`}
              >
                <NavSvg k={n.key} c="size-4" />
                {n.label}
              </a>
            ))}
          </nav>
        </header>

        {/* Content Canvas */}
        <main className={`min-w-0 flex-1 px-5 lg:px-8 ${compact ? "py-4" : "py-7"}`}>
          <div className="mx-auto max-w-[1280px]">
            <div className={`${compact ? "mb-3.5" : "mb-7"} flex flex-wrap items-end justify-between gap-3`}>
              <div>
                <p className="text-[11px] font-bold uppercase tracking-[0.14em] text-brand">
                  {eyebrow[active] ?? "Nhà tuyển dụng"}
                </p>
                <h1
                  className={`mt-1 font-display font-extrabold tracking-tight ${
                    titleClassName || "text-navy"
                  } ${compact ? "text-2xl sm:text-3xl" : "text-3xl sm:text-4xl"}`}
                >
                  {title}
                </h1>
                {intro && (
                  <p className={`text-ink-soft ${compact ? "mt-1 text-xs" : "mt-2 max-w-2xl"}`}>
                    {intro}
                  </p>
                )}
              </div>
              {action}
            </div>
            {children}
          </div>
        </main>
      </div>
    </div>
  )
}

export function Stars({
  value,
  onChange,
  size = "md",
}: {
  value: number
  onChange?: (n: number) => void
  size?: "sm" | "md" | "lg" | "xl"
}) {
  const sizeCls =
    size === "sm"
      ? "text-base leading-none"
      : size === "lg"
      ? "text-3xl leading-none"
      : size === "xl"
      ? "text-4xl leading-none"
      : "text-2xl leading-none"

  const gapCls =
    size === "sm" ? "gap-0.5" : size === "lg" ? "gap-1.5" : size === "xl" ? "gap-2" : "gap-1"

  return (
    <div
      className={`flex items-center ${gapCls}`}
      role={onChange ? "radiogroup" : "img"}
      aria-label={`${value} trên 5 sao`}
    >
      {[1, 2, 3, 4, 5].map((n) => (
        <button
          key={n}
          type="button"
          disabled={!onChange}
          role={onChange ? "radio" : undefined}
          aria-checked={value === n}
          aria-label={`${n} sao`}
          onClick={() => onChange?.(n)}
          className={`${sizeCls} ${n <= value ? "text-[#f5b400]" : "text-rule"} ${
            onChange ? "hover:scale-115 cursor-pointer transition-transform" : "cursor-default"
          }`}
        >
          ★
        </button>
      ))}
    </div>
  )
}

export function offerLeft(c: Candidate) {
  if (c.status !== "OFFERED" || !c.offerAt) return null
  const ms = c.offerAt + OFFER_MS - Date.now()
  if (ms <= 0) return "Lời mời đã hết hạn"
  return `Còn ${Math.floor(ms / 3600000)} giờ ${Math.floor((ms % 3600000) / 60000)} phút để phản hồi`
}

export function matchAI(c: Candidate, crit: Criterion[]) {
  const hay = `${c.skills.join(" ")} ${c.intro} ${c.major}`.toLowerCase()
  const rows = crit.map((k) => ({ k, ok: hay.includes(k.value.toLowerCase()) }))
  const match = !crit.length || (rows.every((r) => r.ok || !r.k.required) && rows.some((r) => r.ok))
  return { match, rows }
}

export function CandidateModal({ id, onClose }: { id: number; onClose: () => void }) {
  const { recruiter } = useStore()
  const c = recruiter.cands.find((x) => x.id === id)
  const [rating, setRating] = useState(5)
  const [comment, setComment] = useState("")
  const [confirm, setConfirm] = useState<"" | "reject" | "noshow">("")
  if (!c) return null
  const job = recruiter.postings.find((p) => p.id === c.jobId)
  const left = offerLeft(c)
  const set = (status: CandStatus, extra: Partial<Candidate> = {}) => {
    ractions.cand(c.id, { status, ...extra })
    setConfirm("")
  }

  return (
    <Modal title="Hồ sơ ứng viên" onClose={onClose}>
      <div className="flex items-center gap-4">
        <span className="grid size-14 place-items-center rounded-2xl bg-sun font-display text-xl font-bold text-navy">
          {initials(c.name)}
        </span>
        <div className="min-w-0">
          <p className="font-display text-xl font-bold text-navy">{c.name}</p>
          <p className="text-sm text-ink-soft">
            {c.school} · {c.major} · Năm {c.year}
          </p>
        </div>
        <span className="ml-auto">
          <Pill t={candLabel[c.status]} />
        </span>
      </div>
      <p className="mt-4 text-sm text-ink-soft">
        Ứng tuyển:{" "}
        <a href={`#/r/job/${c.jobId}`} onClick={onClose} className="font-semibold text-brand hover:underline">
          {job?.title}
        </a>{" "}
        · {c.applied}
      </p>
      <p className="mt-4 rounded-2xl bg-snow p-4 text-sm leading-relaxed">{c.intro}</p>
      <div className="mt-4 flex flex-wrap gap-2">
        {c.skills.map((s) => (
          <span key={s} className="rounded-full bg-sky px-3 py-1 text-xs font-semibold text-brand">
            {s}
          </span>
        ))}
      </div>
      <dl className="mt-4 grid gap-2 text-sm sm:grid-cols-2">
        <div>
          <dt className="text-ink-soft">Email</dt>
          <dd className="font-medium">{c.email}</dd>
        </div>
        <div>
          <dt className="text-ink-soft">Điện thoại</dt>
          <dd className="font-medium">{c.phone}</dd>
        </div>
        <div>
          <dt className="text-ink-soft">CV đính kèm</dt>
          <dd className="font-medium">{c.cv}</dd>
        </div>
      </dl>

      {c.review && (
        <div className="mt-4 rounded-2xl bg-lilac/60 p-4 text-sm">
          <Stars value={c.review.rating} />
          {c.review.comment && <p className="mt-1">{c.review.comment}</p>}
        </div>
      )}

      {left && (
        <p className="mt-4 rounded-2xl bg-butter px-4 py-2.5 text-sm font-semibold text-[#8a6a00]">
          {left}
        </p>
      )}

      {c.status === "COMPLETED" && !c.review && (
        <div className="mt-5 border-t border-rule pt-5">
          <p className="mb-2 text-sm font-semibold">Đánh giá ứng viên (chỉ một lần)</p>
          <Stars value={rating} onChange={setRating} />
          <textarea
            value={comment}
            onChange={(e) => setComment(e.target.value)}
            rows={3}
            placeholder="Nhận xét về thái độ, sự đúng giờ…"
            className={`${areaCls} mt-3`}
          />
          <div className="mt-3">
            <Button
              onClick={() =>
                ractions.cand(c.id, { review: { rating, comment: comment.trim() } })
              }
            >
              Gửi đánh giá
            </Button>
          </div>
        </div>
      )}

      {confirm && (
        <p className="mt-5 rounded-2xl bg-pink px-4 py-3 text-sm font-semibold text-[#b4235a]">
          {confirm === "reject"
            ? "Từ chối hồ sơ này? Ứng viên sẽ được thông báo."
            : "Báo ứng viên vắng mặt? Thao tác này được ghi nhận vào hồ sơ của họ."}
        </p>
      )}

      <div className="mt-6 flex flex-wrap justify-end gap-3">
        {confirm ? (
          <>
            <Button variant="ghost" onClick={() => setConfirm("")}>
              Quay lại
            </Button>
            <Button onClick={() => set(confirm === "reject" ? "REJECTED" : "NO_SHOW")}>
              Xác nhận
            </Button>
          </>
        ) : (
          <>
            {(c.status === "PENDING" || c.status === "OFFERED") && (
              <Button variant="ghost" onClick={() => setConfirm("reject")}>
                Từ chối
              </Button>
            )}
            {c.status === "PENDING" && (
              <Button onClick={() => set("OFFERED", { offerAt: Date.now() })}>
                Gửi lời mời làm việc
              </Button>
            )}
            {c.status === "OFFERED" && (
              <Button variant="ghost" onClick={() => set("ACCEPTED")}>
                Ứng viên chấp nhận (demo)
              </Button>
            )}
            {c.status === "ACCEPTED" && (
              <>
                <Button variant="ghost" onClick={() => setConfirm("noshow")}>
                  Báo vắng mặt
                </Button>
                <Button onClick={() => set("COMPLETED")}>
                  Xác nhận hoàn thành công việc
                </Button>
              </>
            )}
          </>
        )}
      </div>
    </Modal>
  )
}
