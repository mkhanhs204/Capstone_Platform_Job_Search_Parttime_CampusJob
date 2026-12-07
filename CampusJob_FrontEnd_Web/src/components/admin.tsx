import type { ReactNode } from "react"
import PortalQuickNav from "./PortalQuickNav"
import { NotificationDropdown } from "./NotificationDropdown"

import { initials } from "./seeker"

import type { AcctStatus, SysUser } from "../store"

import { actions, useStore } from "../store"
import { AdminToast, showAdminToast } from "./AdminToast"

export { showAdminToast }

export const adminNav = [
  { key: "dash", label: "Tổng quan", href: "/admin" },
  { key: "users", label: "Người dùng", href: "/admin/users" },
  { key: "moderation", label: "Quy tắc AI", href: "/admin/moderation" },
  { key: "candidate-scoring", label: "Chấm ứng viên AI", href: "/admin/candidate-scoring" },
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

  "candidate-scoring": (
    <>
      <path d="M4 6h6m4 0h6M4 12h10m4 0h2M4 18h3m4 0h9" />
      <circle cx="12" cy="6" r="2" />
      <circle cx="16" cy="12" r="2" />
      <circle cx="9" cy="18" r="2" />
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
  dash: "Tổng quan hệ thống",
  users: "Giám sát người dùng",
  moderation: "Quy tắc kiểm duyệt AI",
  "candidate-scoring": "Đánh giá ứng viên",
  logs: "Nhật ký hệ thống",
  reports: "Phân tích & thống kê",
  backups: "An toàn dữ liệu",
  notifications: "Truyền thông đa kênh",
  account: "Tài khoản cá nhân",
}

const NavSvg = ({ k, c = "size-[18px]" }: { k: string; c?: string }) => (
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
    {navIcons[k] ?? <circle cx="12" cy="12" r="8" />}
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
  const { user, unreadNotificationCount } = useStore()
  const unread = unreadNotificationCount

  if (!user || user.role !== "admin") return null

  const current = adminNav.find((n) => n.key === active)
  const sectionLabel = eyebrow[active] ?? "Tổng quan hệ thống"

  const logout = () => {
    actions.requestLogout("/login")
  }

  return (
    <div className="manager-shell flex min-h-screen bg-white">
      <AdminToast />
      <aside className="sticky top-0 hidden h-screen w-64 shrink-0 flex-col border-r border-rule bg-white lg:flex">
        <a href="/home" className="flex items-center gap-3 px-6 py-5">
          <img
            src="/images/campusjob-logo.png"
            alt=""
            aria-hidden="true"
            className="size-10 shrink-0 object-contain"
          />
          <span>
            <b className="block font-display text-lg leading-tight text-navy">
              Campus<span className="text-brand">Job</span>
            </b>
            <small className="text-[10px] font-semibold uppercase tracking-wider text-ink-soft">
              Admin Console
            </small>
          </span>
        </a>
        <p className="px-6 pb-2 pt-3 text-[11px] font-bold uppercase tracking-wider text-ink-soft">
          Quản trị hệ thống
        </p>
        <nav className="flex-1 space-y-1 overflow-y-auto px-3" aria-label="Chức năng quản trị">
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
            <div className="min-w-0">
              <b className="block truncate text-sm text-navy">{user.name}</b>
              <small className="text-xs text-ink-soft">
                Quản trị viên hệ thống
              </small>
            </div>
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
              className="flex w-full items-center gap-2.5 rounded-xl px-2 py-1.5 font-medium text-ink-soft hover:bg-white hover:text-danger cursor-pointer"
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

      <div className="flex min-w-0 flex-1 flex-col bg-white">
        <header className="sticky top-0 z-30 border-b border-rule bg-white/90 backdrop-blur">
          <div className="flex h-16 items-center justify-between gap-3 px-5 lg:px-8">
            <p className="min-w-0 truncate text-sm text-ink-soft">
              <a href="/home" className="hover:text-brand">
                CampusJob
              </a>
              <span className="mx-2">/</span>
              <b className="font-semibold text-navy">
                {current?.key === "account" ? "Đổi mật khẩu" : current?.label}
              </b>
            </p>
            <div className="flex shrink-0 items-center gap-2.5">
              {/* Cụm chuyển nhanh sang Cổng thông tin chung của dự án */}
              <PortalQuickNav
                homeHref="/home"
                jobsHref="/jobs"
                communityHref="/community"
              />
              <NotificationDropdown notificationsUrl="/admin/notifications" />
              <button
                onClick={logout}
                aria-label="Đăng xuất"
                className="grid size-10 place-items-center rounded-full border-2 border-rule text-ink-soft hover:border-danger hover:text-danger lg:hidden cursor-pointer"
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
            className="no-scrollbar flex gap-1.5 overflow-x-auto px-4 pb-3 lg:hidden"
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
        <main className="min-w-0 flex-1 bg-white px-5 py-7 lg:px-8">
          <div className="mx-auto max-w-[1280px]">
            <div className="mb-7 flex flex-wrap items-end justify-between gap-4">
              <div>
                {sectionLabel && (
                  <span className="inline-flex items-center gap-1.5 rounded-md border border-blue-100 bg-blue-50 px-2.5 py-0.5 text-[11px] font-semibold uppercase tracking-wider text-blue-700">
                    {sectionLabel}
                  </span>
                )}
                <h1 className="mt-2 font-display text-2xl font-bold tracking-tight text-slate-900 sm:text-3xl">
                  {title}
                </h1>
                {intro && (
                  <p className="mt-1.5 max-w-2xl text-xs leading-relaxed text-slate-500 sm:text-sm">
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
