import { useRef, useState, type ReactNode } from "react"
import SearchClearButton from "./SearchClearButton"

import { avatarTone, initials } from "./seeker"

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
{ key: "notifications", label: "Thông báo hệ thống", href: "/admin/notifications" },
  { key: "account", label: "Đổi mật khẩu", href: "/admin/account" },
]

export const statusLabel: Record<AcctStatus, [string, string]> = {
  ACTIVE: ["Hoạt động", "bg-[#DCFCE7] text-[#166534]"],

  PENDING_VERIFICATION: ["Chờ xác minh", "bg-[#FEF3C7] text-[#92400E]"],

  SUSPENDED: ["Tạm khóa", "bg-[#FEF3C7] text-[#92400E]"],

  BLOCKED: ["Đã chặn", "bg-[#FEE2E2] text-[#B91C1C]"],

  DEACTIVATED: ["Vô hiệu", "bg-[#F1F5F9] text-[#475569]"],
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
  dash: "SYSTEM HEALTH",
  users: "",
  moderation: "",
  logs: "",
reports: "PHÂN TÍCH & THỐNG KÊ",
  backups: "AN TOÀN DỮ LIỆU",
  notifications: "TRUYỀN THÔNG ĐA KÊNH",
  account: "BẢO MẬT TÀI KHOẢN",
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
    <div className="theme-pro flex min-h-screen bg-snow">
      <aside className="sticky top-0 hidden h-screen w-64 shrink-0 flex-col border-r border-[#E2E8F0] bg-white lg:flex">
        <a href="/admin" className="flex items-center gap-3 px-5 py-5">
          <span className="grid size-9 place-items-center rounded-lg bg-[#2563EB] text-white">
            <svg viewBox="0 0 40 32" className="h-4 w-5" aria-hidden>
              <path d="M20 2 2 10l18 8 18-8z" fill="currentColor" />
              <path
                d="M9 15v8c0 3 5 6 11 6s11-3 11-6v-8l-11 5z"
                fill="#9aa3b5"
              />
            </svg>
          </span>
          <span>
            <b className="block font-display text-[15px] font-semibold leading-tight text-navy">
              CampusJob
            </b>
            <small className="text-[11px] font-medium text-ink-soft">
              Admin console
            </small>
          </span>
        </a>
        <p className="px-5 pb-2 pt-3 text-[11px] font-semibold uppercase tracking-[0.08em] text-[#64748B]">
          Quản trị hệ thống
        </p>
        <nav className="flex-1 space-y-0.5 px-3" aria-label="Chức năng quản trị">
          {adminNav
            .filter((n) => n.key !== "account")
            .map((n) => {
              const on = active === n.key

              return (
                <a
                  key={n.key}
                  href={n.href}
                  aria-current={on ? "page" : undefined}
                  className={`relative flex items-center gap-3 rounded-lg px-3 py-2 text-sm transition-colors ${
                    on
                      ? "bg-[#EFF6FF] font-semibold text-[#1D4ED8]"
                      : "font-medium text-[#64748B] hover:bg-[#F8FAFC] hover:text-[#111827]"
                  }`}
                >
{on && (
                    <span className="absolute -left-3 top-1/2 h-5 w-[3px] -translate-y-1/2 rounded-r bg-brand" />
                  )}
                  <span className={on ? "text-brand" : ""}><NavSvg k={n.key} /></span>
                  {n.label}
                </a>
              )
            })}
        </nav>
        <div className="m-3 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3.5">
          <div className="flex items-center gap-3">
            <span className={`grid size-9 shrink-0 place-items-center rounded-full text-xs font-bold ${avatarTone(user.name)}`}>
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
              href="/#/home"
              className="flex items-center gap-2.5 rounded-xl px-2 py-1.5 font-medium text-ink-soft hover:bg-white hover:text-navy"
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
                <path d="m3 10 9-7 9 7M5 9v12h14V9M9 21v-8h6v8" />
              </svg>
              Về trang chủ
            </a>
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
        <header className="sticky top-0 z-30 border-b border-rule bg-snow/85 backdrop-blur">
          <div className="flex h-16 items-center justify-between gap-4 px-5 lg:px-8">
            <p className="truncate text-sm text-[#64748B]">
              <a href="/admin" className="font-medium text-[#64748B] hover:text-[#2563EB]">
                CampusJob
              </a>
              <span className="mx-2 text-[#94A3B8]">/</span>
              <b className="font-bold text-[#0F172A]">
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
                  className="h-10 w-72 rounded-full border border-[#E2E8F0] bg-[#F8FAFC] pl-10 pr-12 text-sm text-[#111827] placeholder:text-[#64748B] focus:border-[#2563EB] focus:bg-white focus:outline-none focus:ring-2 focus:ring-[#2563EB]/15"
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
                  <kbd className="absolute right-3.5 top-1/2 -translate-y-1/2 rounded-md border border-[#E2E8F0] bg-white px-1.5 py-0.5 text-[10px] font-semibold text-[#64748B]">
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
                href="/admin/notifications"
                title="Thông báo"
                aria-label="Thông báo"
                className="relative grid size-10 place-items-center rounded-full border border-[#E2E8F0] bg-white text-[#334155] shadow-xs hover:bg-[#F8FAFC] transition-colors"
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
{unread > 0 ? (
                  <span className="absolute -top-1 -right-1 flex min-w-4 h-4 items-center justify-center rounded-full bg-brand px-1 text-[10px] font-bold text-white">
                    {unread > 99 ? "99+" : unread}
                  </span>
                ) : (
                  <span className="absolute right-2.5 top-2.5 size-2 rounded-full bg-[#F59E0B] ring-2 ring-white" />
                )}
              </a>
              <button
                onClick={logout}
                aria-label="Đăng xuất"
                className="grid size-9 place-items-center rounded-lg border border-rule bg-white text-ink-soft hover:text-danger lg:hidden"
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
                    ? "bg-[#2563EB] text-white"
                    : "border border-rule bg-white text-ink-soft"
                }`}
              >
                <NavSvg k={n.key} c="size-4" />
                {n.label}
              </a>
            ))}
          </nav>
        </header>
        <main className="min-w-0 flex-1 px-5 py-8 lg:px-10">
          <div className="mx-auto max-w-[1280px]">
            <div className="mb-7 flex flex-wrap items-end justify-between gap-4">
              <div>
                {sectionLabel && (
                  <p className="text-[11px] font-bold uppercase tracking-widest text-[#2563EB]">
                    {sectionLabel}
                  </p>
                )}
                <h1 className="mt-1 font-display text-3xl font-extrabold tracking-tight text-[#0F172A] sm:text-4xl">
                  {title}
                </h1>
                {intro && (
                  <p className="mt-1.5 max-w-2xl text-sm font-medium text-[#64748B]">{intro}</p>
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
