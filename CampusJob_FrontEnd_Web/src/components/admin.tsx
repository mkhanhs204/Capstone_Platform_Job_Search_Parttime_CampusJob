import { useRef, useState, type ReactNode } from "react"
import SearchClearButton from "./SearchClearButton"

import { initials } from "./seeker"

import type { AcctStatus, SysUser } from "../store"

import { actions, useStore } from "../store"
import { navigate } from "../routing"

export const adminNav = [
  { key: "dash", label: "Tổng quan", href: "/admin" },
  { key: "users", label: "Người dùng", href: "/admin/users" },
  { key: "moderation", label: "Kiểm duyệt nội dung", href: "/admin/moderation" },
  { key: "logs", label: "Nhật ký hệ thống", href: "/admin/logs" },
  { key: "reports", label: "Báo cáo quản trị", href: "/admin/reports" },
  { key: "backups", label: "Sao lưu & khôi phục", href: "/admin/backups" },
  { key: "notifications", label: "Thông báo", href: "#/notifications" },
  { key: "account", label: "Đổi mật khẩu", href: "/admin/account" },
]

export const statusLabel: Record<AcctStatus, [string, string]> = {
  ACTIVE: ["Hoạt động", "bg-mint text-[#12793a]"],

  PENDING_VERIFICATION: ["Chờ xác minh", "bg-butter text-[#8a6a00]"],

  SUSPENDED: ["Tạm khóa", "bg-peach text-[#a24b00]"],

  BLOCKED: ["Đã chặn", "bg-pink text-[#b4235a]"],

  DEACTIVATED: ["Ngừng hoạt động", "bg-mist text-ink-soft"],
}

export const roleLabel: Record<SysUser["role"], string> = {
  JOBSEEKER: "Sinh viên",
  RECRUITER: "Nhà tuyển dụng",
  MANAGER: "Quản lý",
}

const navIcons: Record<string, ReactNode> = {
  dash: (
    <>
      <rect x="4" y="4" width="6" height="6" rx="1" />
      <rect x="14" y="4" width="6" height="6" rx="1" />
      <rect x="4" y="14" width="6" height="6" rx="1" />
      <rect x="14" y="14" width="6" height="6" rx="1" />
    </>
  ),

  users: (
    <>
      <circle cx="9" cy="8" r="3" />
      <path d="M3.5 19c.8-3.4 2.7-5 5.5-5s4.7 1.6 5.5 5M16 11a2.5 2.5 0 0 0 0-5M17 14c2 .4 3.2 2.1 3.5 5" />
    </>
  ),

  moderation: (
    <>
      <path d="M12 3 5 6v5c0 4.8 2.9 8.2 7 10 4.1-1.8 7-5.2 7-10V6l-7-3Z" />
      <path d="m9 12 2 2 4-4" />
    </>
  ),

  logs: (
    <>
      <rect x="4" y="4" width="16" height="16" rx="2" />
      <path d="M8 9h8M8 13h8M8 17h5" />
    </>
  ),

  reports: (
    <>
      <path d="M4 20V10M10 20V4M16 20v-7M22 20H2" />
    </>
  ),

  backups: (
    <>
      <rect x="3" y="4" width="18" height="5" rx="1" />
      <path d="M5 9v10h14V9M10 13h4" />
    </>
  ),

  notifications: (
    <>
      <path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9" />
      <path d="M10.3 21a1.94 1.94 0 0 0 3.4 0" />
    </>
  ),

  account: (
    <>
      <circle cx="8" cy="15" r="4" />
      <path d="m11 12 8-8M16 7l2 2M14 9l2 2" />
    </>
  ),
}

const eyebrow: Record<string, string> = {
  dash: "System health",
  users: "",
  moderation: "",
  logs: "",
  reports: "Analytics",
  backups: "Data continuity",
  notifications: "System notifications",
  account: "Account security",
}

const NavSvg = ({ k, c = "size-[18px]" }: { k: string ; c?: string }) => (
  <svg
    viewBox="0 0 24 24"
    className={c}
    fill="none"
    stroke="currentColor"
    strokeWidth="1.8"
    strokeLinecap="round"
    strokeLinejoin="round"
    aria-hidden="true"
  >
    {navIcons[k]}
  </svg>
)

export function AdminShell({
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
  const { user, notifs } = useStore()
  const unread = notifs.filter((n) => !n.read).length
  const [q, setQ] = useState("")
  const [searchError, setSearchError] = useState("")
  const consoleSearchRef = useRef<HTMLInputElement>(null)

  if (!user || user.role !== "admin") return null

  const current = adminNav.find((n) => n.key === active)
  const sectionLabel = eyebrow[active] ?? "CampusJob admin"

  const search = (e: React.FormEvent) => {
    e.preventDefault()

    const hit = adminNav.find((n) =>
      n.label.toLowerCase().includes(q.trim().toLowerCase()),
    )

    if (q.trim() && hit) {
      navigate(hit.href)
      setQ("")
      setSearchError("")
    } else setSearchError(q.trim() ? "Không tìm thấy chức năng phù hợp." : "Vui lòng nhập tên chức năng.")
  }

  const logout = () => {
    void actions.logout()
  }

  return (
    <div className="flex min-h-screen bg-snow">
      <aside className="sticky top-0 hidden h-screen w-64 shrink-0 flex-col border-r border-rule bg-white lg:flex">
        <a href="/admin" className="flex items-center gap-3 px-6 py-5">
          <span className="grid size-10 place-items-center rounded-2xl bg-navy text-sun">
            <svg viewBox="0 0 40 32" className="h-5 w-6" aria-hidden>
              <path d="M20 2 2 10l18 8 18-8z" fill="currentColor" />
              <path
                d="M9 15v8c0 3 5 6 11 6s11-3 11-6v-8l-11 5z"
                fill="#7aa2ff"
              />
            </svg>
          </span>
          <span>
            <b className="block font-display text-lg leading-tight text-navy">
              Campus<span className="text-brand">Job</span>
            </b>
            <small className="text-[10px] font-semibold uppercase tracking-wider text-ink-soft">
              System admin
            </small>
          </span>
        </a>
        <p className="px-6 pb-2 pt-3 text-[11px] font-bold uppercase tracking-wider text-ink-soft">
          Quản trị hệ thống
        </p>
        <nav className="flex-1 space-y-1 px-3" aria-label="Chức năng quản trị">
          {adminNav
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
                    <span
                      className={`ml-auto rounded-full px-2 py-0.5 text-[11px] font-bold ${
                        on ? "bg-sun text-navy" : "bg-brand text-white"
                      }`}
                    >
                      {unread}
                    </span>
                  )}
                  {on && n.key !== "notifications" && (
                    <span className="absolute right-3 h-4 w-1 rounded-full bg-sun" />
                  )}
                </a>
              )
            })}
        </nav>
        <div className="m-3 rounded-[22px] bg-snow p-4 ring-1 ring-rule">
          <div className="flex items-center gap-3">
            <span className="grid size-10 shrink-0 place-items-center rounded-full bg-navy font-display text-sm font-bold text-sun">
              {initials(user.name)}
            </span>
            <span className="min-w-0">
              <b className="block truncate text-sm text-navy">{user.name}</b>
              <small className="text-xs text-ink-soft">
                Quản trị viên hệ thống
              </small>
            </span>
          </div>
          <div className="mt-3 space-y-0.5 border-t border-rule pt-3 text-sm">
            <a
              href="/admin/account"
              aria-current={active === "account" ? "page" : undefined}
              className={`flex items-center gap-2.5 rounded-xl px-2 py-1.5 font-medium hover:bg-white ${
                active === "account"
                  ? "text-brand"
                  : "text-ink-soft hover:text-navy"
              }`}
            >
              <NavSvg k="account" c="size-4" />
              Đổi mật khẩu
            </a>
            <button
              onClick={logout}
              className="flex w-full items-center gap-2.5 rounded-xl px-2 py-1.5 font-medium text-ink-soft hover:bg-white hover:text-danger"
            >
              <svg
                viewBox="0 0 24 24"
                className="size-4"
                fill="none"
                stroke="currentColor"
                strokeWidth="1.8"
                strokeLinecap="round"
                strokeLinejoin="round"
                aria-hidden="true"
              >
                <path d="M10 5H5v14h5M14 8l4 4-4 4M8 12h10" />
              </svg>
              Đăng xuất
            </button>
          </div>
        </div>
      </aside>

      <div className="flex min-w-0 flex-1 flex-col">
        <header className="sticky top-0 z-30 border-b border-rule bg-white/90 backdrop-blur">
          <div className="flex h-16 items-center justify-between gap-4 px-5 lg:px-8">
            <p className="truncate text-sm text-ink-soft">
              <a href="/admin" className="hover:text-brand">
                CampusJob
              </a>
              <span className="mx-2">/</span>
              <b className="font-semibold text-navy">
                {current?.key === "account" ? "Đổi mật khẩu" : current?.label}
              </b>
            </p>
            <div className="flex items-center gap-2">
              <form onSubmit={search} className="relative hidden sm:block">
                <span className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 text-ink-soft">
                  <svg
                    viewBox="0 0 24 24"
                    className="size-4"
                    fill="none"
                    stroke="currentColor"
                    strokeWidth="1.9"
                    strokeLinecap="round"
                    aria-hidden="true"
                  >
                    <circle cx="11" cy="11" r="6" />
                    <path d="m16 16 4 4" />
                  </svg>
                </span>
                <input
                  ref={consoleSearchRef}
                  aria-label="Tìm trong console"
                  maxLength={100}
                  aria-invalid={!!searchError}
                  aria-describedby={searchError ? "admin-search-error" : undefined}
                  list="admin-nav"
                  value={q}
                  onChange={(e) => { setQ(e.target.value); setSearchError("") }}
                  placeholder="Tìm trong console…"
                  className="h-10 w-64 rounded-full border-2 border-rule bg-snow pl-10 pr-12 text-sm focus:border-brand focus:bg-white focus:outline-none"
                />
                {q ? (
                  <SearchClearButton
                    label="Xóa tìm kiếm trong console"
                    onClear={() => {
                      setQ("")
                      setSearchError("")
                      consoleSearchRef.current?.focus()
                    }}
                  />
                ) : (
                  <kbd className="absolute right-3 top-1/2 -translate-y-1/2 rounded-md bg-white px-1.5 text-[10px] font-semibold text-ink-soft ring-1 ring-rule">
                    ⌘K
                  </kbd>
                )}
                <datalist id="admin-nav">
                  {adminNav.map((n) => (
                    <option key={n.key} value={n.label} />
                  ))}
                </datalist>
                {searchError && <p id="admin-search-error" role="alert" className="absolute right-0 top-full mt-1 w-64 rounded-xl border border-danger/30 bg-white p-2 text-xs text-danger shadow-lg">{searchError}</p>}
              </form>
              <a
                href="#/notifications"
                title="Thông báo"
                aria-label="Thông báo"
                className="relative grid size-10 place-items-center rounded-full border-2 border-rule text-navy hover:border-brand hover:text-brand"
              >
                <svg
                  viewBox="0 0 24 24"
                  className="size-5"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="1.8"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  aria-hidden="true"
                >
                  <path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9" />
                  <path d="M10.3 21a1.94 1.94 0 0 0 3.4 0" />
                </svg>
                {unread > 0 && (
                  <span className="absolute -top-1 -right-1 flex min-w-4 h-4 items-center justify-center rounded-full bg-brand px-1 text-[10px] font-bold text-white">
                    {unread > 99 ? "99+" : unread}
                  </span>
                )}
              </a>
              <button
                onClick={logout}
                aria-label="Đăng xuất"
                className="grid size-10 place-items-center rounded-full border-2 border-rule text-ink-soft hover:border-danger hover:text-danger lg:hidden"
              >
                <svg
                  viewBox="0 0 24 24"
                  className="size-4"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="1.8"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  aria-hidden="true"
                >
                  <path d="M10 5H5v14h5M14 8l4 4-4 4M8 12h10" />
                </svg>
              </button>
            </div>
          </div>
          <nav
            className="flex gap-1 overflow-x-auto px-4 pb-3 lg:hidden"
            aria-label="Chức năng quản trị"
          >
            {adminNav.map((n) => (
              <a
                key={n.key}
                href={n.href}
                aria-current={active === n.key ? "page" : undefined}
                className={`flex shrink-0 items-center gap-2 whitespace-nowrap rounded-full px-4 py-2 text-sm font-medium ${
                  active === n.key
                    ? "bg-brand text-white"
                    : "bg-snow text-ink-soft"
                }`}
              >
                <NavSvg k={n.key} c="size-4" />
                {n.label}
              </a>
            ))}
          </nav>
        </header>
        <main className="min-w-0 flex-1 px-5 py-7 lg:px-8">
          <div className="mx-auto max-w-[1280px]">
            <div className="mb-7 flex flex-wrap items-end justify-between gap-4">
              <div>
                {sectionLabel && (
                  <p className="text-[11px] font-bold uppercase tracking-[0.14em] text-brand">
                    {sectionLabel}
                  </p>
                )}
                <h1 className="mt-1.5 font-display text-3xl font-extrabold tracking-tight text-navy sm:text-4xl">
                  {title}
                </h1>
                {intro && (
                  <p className="mt-2 max-w-2xl text-ink-soft">{intro}</p>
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
