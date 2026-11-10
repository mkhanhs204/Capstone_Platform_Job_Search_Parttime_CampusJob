import { useState, type ReactNode } from "react"
import { initials, Modal, areaCls } from "./seeker"
import { Button } from "./ui"
import { actions, useStore } from "../store"

export const managerNav = [
  { key: "dash", label: "Tổng quan", href: "#/m" },
  { key: "jobs", label: "Kiểm duyệt tin", href: "#/m/jobs" },
  { key: "analytics", label: "Phân tích", href: "#/m/analytics" },
  { key: "reports", label: "Báo cáo vi phạm", href: "#/m/reports" },
  { key: "community", label: "Cộng đồng", href: "/community" },
  { key: "users", label: "Giám sát người dùng", href: "#/m/users" },
  { key: "packages", label: "Gói đăng tin", href: "#/m/packages" },
  { key: "tx", label: "Giao dịch", href: "#/m/tx" },
  { key: "reviews", label: "Đánh giá", href: "#/m/reviews" },
  { key: "history", label: "Lịch sử xử lý", href: "#/m/history" },
  { key: "notifications", label: "Thông báo", href: "#/notifications" },
  { key: "account", label: "Tài khoản", href: "#/m/account" },
]

const navIcons: Record<string, ReactNode> = {
  dash: <><rect x="4" y="4" width="6" height="6" rx="1" /><rect x="14" y="4" width="6" height="6" rx="1" /><rect x="4" y="14" width="6" height="6" rx="1" /><rect x="14" y="14" width="6" height="6" rx="1" /></>,
  jobs: <><path d="M9 5H7a2 2 0 0 0-2 2v12a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V7a2 2 0 0 0-2-2h-2" /><rect x="9" y="3" width="6" height="4" rx="1" /><path d="m9 14 2 2 4-4" /></>,
  analytics: <><path d="M4 20V10M10 20V4M16 20v-7M22 20H2" /></>,
  reports: <><path d="M4 15s1-1 4-1 5 2 8 2 4-1 4-1V3s-1 1-4 1-5-2-8-2-4 1-4 1z" /><line x1="4" y1="22" x2="4" y2="15" /></>,
  community: <><path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" /></>,
  users: <><circle cx="9" cy="8" r="3" /><path d="M3.5 19c.8-3.4 2.7-5 5.5-5s4.7 1.6 5.5 5M16 11a2.5 2.5 0 0 0 0-5M17 14c2 .4 3.2 2.1 3.5 5" /></>,
  packages: <><path d="m16.5 9.4-9-5.19M21 16V8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73l7 4a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16z" /><polyline points="3.27 6.96 12 12.01 20.73 6.96" /><line x1="12" y1="22.08" x2="12" y2="12" /></>,
  tx: <><rect x="2" y="5" width="20" height="14" rx="2" /><line x1="2" y1="10" x2="22" y2="10" /></>,
  reviews: <><polygon points="12 2 15.09 8.26 22 9.27 17 14.14 18.18 21.02 12 17.77 5.82 21.02 7 14.14 2 9.27 8.91 8.26 12 2" /></>,
  history: <><circle cx="12" cy="12" r="10" /><polyline points="12 6 12 12 16 14" /></>,
  notifications: <><path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9" /><path d="M10.3 21a1.94 1.94 0 0 0 3.4 0" /></>,
  account: <><circle cx="8" cy="15" r="4" /><path d="m11 12 8-8M16 7l2 2M14 9l2 2" /></>,
}

const eyebrow: Record<string, string> = {
  dash: "Vận hành hệ thống",
  jobs: "Kiểm duyệt nội dung",
  analytics: "Số liệu & xu hướng",
  reports: "Xử lý khiếu nại",
  community: "Không gian sinh viên",
  users: "Giám sát tài khoản",
  packages: "Dịch vụ nhà tuyển dụng",
  tx: "Giao dịch gói tin",
  reviews: "Đánh giá chất lượng",
  history: "Nhật ký kiểm duyệt",
  notifications: "Cập nhật mới",
  account: "Tài khoản cá nhân",
}

const NavSvg = ({ k, c = "size-[18px]" }: { k: string; c?: string }) => (
  <svg viewBox="0 0 24 24" className={c} fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    {navIcons[k] ?? <circle cx="12" cy="12" r="8" />}
  </svg>
)

export function ManagerShell({
  active,
  title,
  intro,
  children,
  action,
}: {
  active: string
  title: string
  intro?: string
  children: ReactNode
  action?: ReactNode
}) {
  const { user, unreadNotificationCount } = useStore()
  const unread = unreadNotificationCount
  const [q, setQ] = useState("")

  if (!user) return null

  const current = managerNav.find((n) => n.key === active)

  const search = (e: React.FormEvent) => {
    e.preventDefault()
    const hit = managerNav.find((n) => n.label.toLowerCase().includes(q.trim().toLowerCase()))
    if (q.trim() && hit) {
      window.location.hash = hit.href
      setQ("")
    }
  }

  const logout = () => {
    actions.logout()
    window.location.hash = "#/home"
  }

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
              Manager Console
            </small>
          </span>
        </a>

        <p className="px-6 pb-2 pt-3 text-[11px] font-bold uppercase tracking-wider text-ink-soft">
          Vận hành & Kiểm duyệt
        </p>

        <nav className="flex-1 space-y-1 overflow-y-auto px-3" aria-label="Chức năng quản lý">
          {managerNav
            .filter((n) => n.key !== "account")
            .map((n) => {
              const on = active === n.key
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

        {/* User Card */}
        <div className="m-3 rounded-[22px] bg-snow p-4 ring-1 ring-rule">
          <div className="flex items-center gap-3">
            <span className="grid size-10 shrink-0 place-items-center rounded-full bg-navy font-display text-sm font-bold text-sun">
              {initials(user.name)}
            </span>
            <div className="min-w-0">
              <b className="block truncate text-sm text-navy">{user.name}</b>
              <small className="text-xs text-ink-soft">Quản lý vận hành</small>
            </div>
          </div>
          <div className="mt-3 space-y-0.5 border-t border-rule pt-3 text-sm">
            <a
              href="#/m/account"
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
              <b className="font-semibold text-navy">
                {current?.key === "account" ? "Tài khoản" : current?.label}
              </b>
            </p>

            <div className="flex items-center gap-2">
              <form onSubmit={search} className="relative hidden sm:block">
                <span className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 text-ink-soft">
                  <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" aria-hidden="true">
                    <circle cx="11" cy="11" r="6" />
                    <path d="m16 16 4 4" />
                  </svg>
                </span>
                <input
                  aria-label="Tìm trong console"
                  list="manager-nav"
                  value={q}
                  onChange={(e) => setQ(e.target.value)}
                  placeholder="Tìm chức năng..."
                  className="h-10 w-64 rounded-full border-2 border-rule bg-snow pl-10 pr-12 text-sm focus:border-brand focus:bg-white focus:outline-none"
                />
                <kbd className="absolute right-3 top-1/2 -translate-y-1/2 rounded-md bg-white px-1.5 text-[10px] font-semibold text-ink-soft ring-1 ring-rule">
                  ⌘K
                </kbd>
                <datalist id="manager-nav">
                  {managerNav.map((n) => (
                    <option key={n.key} value={n.label} />
                  ))}
                </datalist>
              </form>

              <a
                href="#/notifications"
                title="Thông báo"
                aria-label="Thông báo"
                className="relative grid size-10 place-items-center rounded-full border-2 border-rule text-navy hover:border-brand hover:text-brand"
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
          <nav className="flex gap-1 overflow-x-auto px-4 pb-3 lg:hidden" aria-label="Chức năng quản lý">
            {managerNav.map((n) => (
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
        <main className="min-w-0 flex-1 px-5 py-7 lg:px-8">
          <div className="mx-auto max-w-[1280px]">
            <div className="mb-7 flex flex-wrap items-end justify-between gap-4">
              <div>
                <p className="text-[11px] font-bold uppercase tracking-[0.14em] text-brand">
                  {eyebrow[active] ?? "Vận hành hệ thống"}
                </p>
                <h1 className="mt-1.5 font-display text-3xl font-extrabold tracking-tight text-navy sm:text-4xl">
                  {title}
                </h1>
                {intro && <p className="mt-2 max-w-2xl text-ink-soft">{intro}</p>}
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

export function ReasonModal({
  title,
  label = "Lý do",
  required = true,
  confirm = "Xác nhận",
  danger,
  onClose,
  onSubmit,
  children,
}: {
  title: string
  label?: string
  required?: boolean
  confirm?: string
  danger?: boolean
  onClose: () => void
  onSubmit: (reason: string) => void
  children?: ReactNode
}) {
  const [v, setV] = useState("")
  const [err, setErr] = useState("")
  const go = () => {
    if (required && !v.trim()) return setErr("Vui lòng nhập lý do.")
    onSubmit(v.trim())
    onClose()
  }
  return (
    <Modal title={title} onClose={onClose}>
      {children}
      <label className="mt-3 block">
        <span className="mb-1.5 block text-sm font-semibold">
          {label}
          {required ? " *" : ""}
        </span>
        <textarea
          rows={3}
          value={v}
          onChange={(e) => setV(e.target.value)}
          className={areaCls}
        />
      </label>
      {err && <p role="alert" className="mt-2 text-xs text-danger">{err}</p>}
      <div className="mt-5 flex justify-end gap-3">
        <Button variant="ghost" onClick={onClose}>
          Hủy
        </Button>
        <Button className={danger ? "!bg-danger" : ""} onClick={go}>
          {confirm}
        </Button>
      </div>
    </Modal>
  )
}
