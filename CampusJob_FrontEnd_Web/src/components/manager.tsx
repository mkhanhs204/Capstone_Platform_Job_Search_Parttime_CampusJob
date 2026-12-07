import { useEffect, useState, type ReactNode } from "react"

import PortalQuickNav from "./PortalQuickNav"

import { initials } from "./seeker"

import { NotificationDropdown } from "./NotificationDropdown"

import { actions, useStore } from "../store"
import { useBodyScrollLock } from "../utils/useBodyScrollLock"

export const managerNav = [
  { key: "dash", label: "Tổng quan", href: "/manager" },

  { key: "jobs", label: "Kiểm duyệt nội dung", href: "/manager/jobs" },

  { key: "verifications", label: "Xác minh NTD", href: "/manager/verifications" },

  { key: "analytics", label: "Phân tích", href: "/manager/analytics" },

  { key: "reports", label: "Báo cáo vi phạm", href: "/manager/reports" },

  { key: "packages", label: "Gói đăng tin", href: "/manager/packages" },

  { key: "tx", label: "Giao dịch", href: "/manager/tx" },

  { key: "reviews", label: "Đánh giá", href: "/manager/reviews" },

  { key: "notifications", label: "Thông báo", href: "/manager/notifications" },

  { key: "account", label: "Tài khoản", href: "/manager/account" },
]

const navIcons: Record<string, ReactNode> = {
  dash: (
    <>
      <rect x="4" y="4" width="6" height="6" rx="1" />
      <rect x="14" y="4" width="6" height="6" rx="1" />
      <rect x="4" y="14" width="6" height="6" rx="1" />
      <rect x="14" y="14" width="6" height="6" rx="1" />
    </>
  ),

  jobs: (
    <>
      <path d="M9 5H7a2 2 0 0 0-2 2v12a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V7a2 2 0 0 0-2-2h-2" />
      <rect x="9" y="3" width="6" height="4" rx="1" />
      <path d="m9 14 2 2 4-4" />
    </>
  ),

  verifications: (
    <>
      <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z" />
      <path d="m9 12 2 2 4-4" />
    </>
  ),

  analytics: (
    <>
      <path d="M4 20V10M10 20V4M16 20v-7M22 20H2" />
    </>
  ),

  reports: (
    <>
      <path d="M4 15s1-1 4-1 5 2 8 2 4-1 4-1V3s-1 1-4 1-5-2-8-2-4 1-4 1z" />
      <line x1="4" y1="22" x2="4" y2="15" />
    </>
  ),

  users: (
    <>
      <circle cx="9" cy="8" r="3" />
      <path d="M3.5 19c.8-3.4 2.7-5 5.5-5s4.7 1.6 5.5 5M16 11a2.5 2.5 0 0 0 0-5M17 14c2 .4 3.2 2.1 3.5 5" />
    </>
  ),

  packages: (
    <>
      <path d="m16.5 9.4-9-5.19M21 16V8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73l7 4a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16z" />
      <polyline points="3.27 6.96 12 12.01 20.73 6.96" />
      <line x1="12" y1="22.08" x2="12" y2="12" />
    </>
  ),

  tx: (
    <>
      <rect x="2" y="5" width="20" height="14" rx="2" />
      <line x1="2" y1="10" x2="22" y2="10" />
    </>
  ),

  reviews: (
    <>
      <polygon points="12 2 15.09 8.26 22 9.27 17 14.14 18.18 21.02 12 17.77 5.82 21.02 7 14.14 2 9.27 8.91 8.26 12 2" />
    </>
  ),

  history: (
    <>
      <circle cx="12" cy="12" r="10" />
      <polyline points="12 6 12 12 16 14" />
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
  dash: "Vận hành hệ thống",

  jobs: "Kiểm duyệt nội dung",

  verifications: "Thẩm định hồ sơ",

  analytics: "Số liệu & xu hướng",

  reports: "Xử lý khiếu nại",

  users: "Giám sát tài khoản",

  packages: "Dịch vụ nhà tuyển dụng",

  tx: "Giao dịch gói tin",

  reviews: "Đánh giá chất lượng",

  history: "Nhật ký kiểm duyệt",

  notifications: "Cập nhật mới",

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

export function ManagerShell({
  active,

  title,

  intro,

  children,

  action,

  bgClass = "bg-white",

  compactHeader = false,
}: {
  active: string

  title?: string

  intro?: string

  children: ReactNode

  action?: ReactNode

  bgClass?: string

  compactHeader?: boolean
}) {
  const { user, unreadNotificationCount } = useStore()

  const unread = unreadNotificationCount

  if (!user) return null

  const current = managerNav.find((n) => n.key === active)

  const logout = () => {
    actions.requestLogout("/home")
  }

  return (
    <div className={`manager-shell flex min-h-screen ${bgClass}`}>
      {/* Sidebar */}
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
              Manager Console
            </small>
          </span>
        </a>

        <p className="px-6 pb-2 pt-3 text-[11px] font-bold uppercase tracking-wider text-ink-soft">
          Vận hành & Kiểm duyệt
        </p>

        <nav
          className="flex-1 space-y-1 overflow-y-auto px-3"
          aria-label="Chức năng quản lý"
        >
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
              href="/manager/account"
              aria-current={active === "account" ? "page" : undefined}
              className={`flex items-center gap-2.5 rounded-xl px-2 py-1.5 font-medium hover:bg-white ${
                active === "account"
                  ? "text-brand"
                  : "text-ink-soft hover:text-navy"
              }`}
            >
              <NavSvg k="account" c="size-4" />
              Tài khoản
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

      {/* Main Content Area */}
      <div className={`flex min-w-0 flex-1 flex-col ${bgClass}`}>
        {/* Top Navbar */}
        <header className="sticky top-0 z-30 border-b border-rule bg-white/90 backdrop-blur">
          <div className="flex h-16 items-center justify-between gap-3 px-5 lg:px-8">
            <p className="min-w-0 truncate text-sm text-ink-soft">
              <a href="/home" className="hover:text-brand">
                CampusJob
              </a>
              <span className="mx-2">/</span>
              <b className="font-semibold text-navy">
                {current?.key === "account" ? "Tài khoản" : current?.label}
              </b>
            </p>

            <div className="flex shrink-0 items-center gap-2.5">
              {/* Cụm chuyển nhanh sang Cổng thông tin chung của dự án */}
              <PortalQuickNav />

              <NotificationDropdown notificationsUrl="/manager/notifications" />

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

          {/* Mobile Navigation */}
          <nav
            className="no-scrollbar flex gap-1.5 overflow-x-auto px-4 pb-3 lg:hidden"
            aria-label="Chức năng quản lý"
          >
            {managerNav.map((n) => (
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

        {/* Content Canvas */}
        <main
          className={`min-w-0 flex-1 px-5 ${
            compactHeader ? "py-4 lg:px-7" : "py-7 lg:px-8"
          } ${bgClass}`}
        >
          <div className="mx-auto max-w-[1280px]">
            {title && (
              <div
                className={`flex flex-wrap items-end justify-between gap-3 ${
                  compactHeader ? "mb-4" : "mb-7 gap-4"
                }`}
              >
                <div>
                  <span className="inline-flex items-center gap-1.5 rounded-md border border-blue-100 bg-blue-50 px-2.5 py-0.5 text-[11px] font-semibold uppercase tracking-wider text-blue-700">
                    {eyebrow[active] ?? "Vận hành hệ thống"}
                  </span>
                  <h1
                    className={`font-display font-bold tracking-tight text-slate-900 ${
                      compactHeader
                        ? "mt-1.5 text-2xl sm:text-[26px]"
                        : "mt-2 text-2xl sm:text-3xl"
                    }`}
                  >
                    {title}
                  </h1>
                  {intro && (
                    <p
                      className={`max-w-2xl text-xs leading-relaxed text-slate-500 sm:text-sm ${
                        compactHeader ? "mt-1" : "mt-1.5"
                      }`}
                    >
                      {intro}
                    </p>
                  )}
                </div>
                {action}
              </div>
            )}
            {children}
          </div>
        </main>
      </div>
    </div>
  )
}

export function ReasonModal({
  title,
  subtitle,
  label = "Lý do",
  placeholder,
  required = true,
  confirm = "Xác nhận",
  danger,
  maxLength = 500,
  quickReasons,
  onClose,
  onSubmit,
  children,
}: {
  title: string
  subtitle?: string
  label?: string
  placeholder?: string
  required?: boolean
  confirm?: string
  danger?: boolean
  maxLength?: number
  quickReasons?: string[]
  onClose: () => void
  onSubmit: (reason: string) => void
  children?: ReactNode
}) {
  const [v, setV] = useState("")
  const [err, setErr] = useState("")

  useBodyScrollLock(true)

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === "Escape") onClose()
    }
    window.addEventListener("keydown", onKey)
    return () => window.removeEventListener("keydown", onKey)
  }, [onClose])

  const go = () => {
    const trimmed = v.trim()
    if (required && !trimmed) {
      setErr("Vui lòng nhập nội dung trước khi xác nhận.")
      return
    }
    onSubmit(trimmed)
    onClose()
  }

  const pickQuickReason = (text: string) => {
    setV((prev) => {
      const clean = prev.trim()
      if (!clean) return text
      if (clean.includes(text)) return prev
      const combined = `${clean}; ${text}`
      return combined.length <= maxLength ? combined : prev
    })
    if (err) setErr("")
  }

  const resolvedPlaceholder =
    placeholder ??
    (danger
      ? "Nhập lý do cụ thể để hệ thống gửi thông báo tới người dùng..."
      : "Nhập chi tiết nội dung cần chỉnh sửa...")

  return (
    <div
      className="fixed inset-0 z-50 grid place-items-center overscroll-contain bg-slate-900/45 p-4 backdrop-blur-[3px]"
      role="dialog"
      aria-modal="true"
      aria-label={title}
      onMouseDown={(e) => e.target === e.currentTarget && onClose()}
    >
      <div className="w-full max-w-[500px] overflow-hidden rounded-2xl bg-white shadow-[0_24px_64px_-16px_rgba(15,23,42,0.28)] ring-1 ring-slate-200/80">
        {/* Top Accent Line */}
        <span
          aria-hidden="true"
          className={`block h-[3px] w-full bg-gradient-to-r ${
            danger
              ? "from-rose-500 via-red-500 to-rose-400"
              : "from-brand via-blue-500 to-sky-400"
          }`}
        />

        {/* Header */}
        <div className="flex items-start justify-between gap-3 border-b border-slate-100 px-6 py-4">
          <div className="flex min-w-0 items-center gap-3">
            <span
              className={`grid size-10 shrink-0 place-items-center rounded-xl ring-1 ${
                danger
                  ? "bg-rose-50 text-rose-600 ring-rose-200/80"
                  : "bg-blue-50 text-brand ring-blue-200/80"
              }`}
            >
              {danger ? (
                <svg
                  viewBox="0 0 24 24"
                  className="size-5"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  aria-hidden="true"
                >
                  <circle cx="12" cy="12" r="9" />
                  <path d="m15 9-6 6" />
                  <path d="m9 9 6 6" />
                </svg>
              ) : (
                <svg
                  viewBox="0 0 24 24"
                  className="size-5"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  aria-hidden="true"
                >
                  <path d="M12 20h9" />
                  <path d="M16.5 3.5a2.12 2.12 0 0 1 3 3L7 19l-4 1 1-4Z" />
                </svg>
              )}
            </span>
            <div className="min-w-0">
              <h2 className="truncate font-display text-[17px] font-bold leading-snug text-slate-900">
                {title}
              </h2>
              {subtitle && (
                <p className="mt-0.5 truncate text-xs font-medium text-slate-500">
                  {subtitle}
                </p>
              )}
            </div>
          </div>

          <button
            type="button"
            onClick={onClose}
            className="grid size-8 shrink-0 place-items-center rounded-full text-slate-400 transition hover:bg-slate-100 hover:text-slate-700 cursor-pointer"
            aria-label="Đóng"
          >
            <svg
              viewBox="0 0 20 20"
              className="size-4"
              fill="none"
              stroke="currentColor"
              strokeWidth="2"
              strokeLinecap="round"
            >
              <path d="M5 5l10 10M15 5L5 15" />
            </svg>
          </button>
        </div>

        {/* Body */}
        <div className="space-y-4 px-6 py-5">
          {children}

          {quickReasons && quickReasons.length > 0 && (
            <div className="space-y-1.5">
              <span className="block text-[11px] font-semibold uppercase tracking-wider text-slate-400">
                Gợi ý nhanh
              </span>
              <div className="flex flex-wrap gap-1.5">
                {quickReasons.map((item) => {
                  const active = v.includes(item)
                  return (
                    <button
                      key={item}
                      type="button"
                      onClick={() => pickQuickReason(item)}
                      className={`rounded-lg border px-2.5 py-1 text-xs font-medium transition cursor-pointer ${
                        active
                          ? danger
                            ? "border-rose-300 bg-rose-50 text-rose-700"
                            : "border-blue-300 bg-blue-50 text-brand"
                          : "border-slate-200/90 bg-slate-50/70 text-slate-600 hover:border-slate-300 hover:bg-white hover:text-slate-900"
                      }`}
                    >
                      + {item}
                    </button>
                  )
                })}
              </div>
            </div>
          )}

          <div>
            <div className="mb-1.5 flex items-center justify-between gap-2">
              <label
                htmlFor="reason-modal-textarea"
                className="text-xs font-semibold text-slate-700"
              >
                {label}
                {required && <span className="ml-0.5 text-rose-500">*</span>}
              </label>
              <span className="text-[11px] font-medium tabular-nums text-slate-400">
                {v.length}/{maxLength}
              </span>
            </div>
            <textarea
              id="reason-modal-textarea"
              rows={4}
              maxLength={maxLength}
              autoFocus
              value={v}
              placeholder={resolvedPlaceholder}
              onChange={(e) => {
                setV(e.target.value)
                if (err) setErr("")
              }}
              onKeyDown={(e) => {
                if ((e.ctrlKey || e.metaKey) && e.key === "Enter") {
                  e.preventDefault()
                  go()
                }
              }}
              className={`w-full resize-none rounded-xl border bg-slate-50/50 px-3.5 py-2.5 text-sm leading-relaxed text-slate-900 placeholder:text-slate-400 transition focus:bg-white focus:outline-none focus:ring-4 ${
                err
                  ? "border-rose-300 focus:border-rose-500 focus:ring-rose-500/10"
                  : danger
                    ? "border-slate-200/90 hover:border-slate-300 focus:border-rose-400 focus:ring-rose-500/10"
                    : "border-slate-200/90 hover:border-slate-300 focus:border-brand focus:ring-brand/10"
              }`}
            />
            {err && (
              <p
                role="alert"
                className="mt-1.5 flex items-center gap-1.5 text-xs font-medium text-rose-600"
              >
                <svg
                  viewBox="0 0 20 20"
                  className="size-3.5 shrink-0"
                  fill="currentColor"
                  aria-hidden="true"
                >
                  <path
                    fillRule="evenodd"
                    d="M18 10a8 8 0 1 1-16 0 8 8 0 0 1 16 0Zm-8-5a.75.75 0 0 1 .75.75v4.5a.75.75 0 0 1-1.5 0v-4.5A.75.75 0 0 1 10 5Zm0 10a1 1 0 1 0 0-2 1 1 0 0 0 0 2Z"
                    clipRule="evenodd"
                  />
                </svg>
                <span>{err}</span>
              </p>
            )}
          </div>
        </div>

        {/* Footer */}
        <div className="flex items-center justify-end gap-2.5 border-t border-slate-100 bg-slate-50/70 px-6 py-3.5">
          <button
            type="button"
            onClick={onClose}
            className="inline-flex items-center justify-center rounded-xl border border-slate-200 bg-white px-4 py-2 text-xs font-semibold text-slate-700 shadow-2xs transition hover:border-slate-300 hover:bg-slate-50 hover:text-slate-900 cursor-pointer"
          >
            Hủy
          </button>
          <button
            type="button"
            onClick={go}
            className={`inline-flex items-center justify-center gap-1.5 rounded-xl px-4 py-2 text-xs font-semibold text-white shadow-sm transition active:scale-[0.98] cursor-pointer ${
              danger
                ? "bg-rose-600 shadow-rose-600/20 hover:bg-rose-700"
                : "bg-brand shadow-brand/20 hover:bg-[#1741b8]"
            }`}
          >
            {confirm}
          </button>
        </div>
      </div>
    </div>
  )
}

export function ConfirmModal({
  title,
  subtitle,
  description,
  confirm = "Xác nhận",
  cancel = "Hủy",
  tone = "primary",
  loading = false,
  onClose,
  onConfirm,
}: {
  title: string
  subtitle?: string
  description: ReactNode
  confirm?: string
  cancel?: string
  tone?: "primary" | "success" | "warning" | "danger"
  loading?: boolean
  onClose: () => void
  onConfirm: () => void | Promise<void>
}) {
  useBodyScrollLock(true)

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === "Escape" && !loading) onClose()
    }
    window.addEventListener("keydown", onKey)
    return () => window.removeEventListener("keydown", onKey)
  }, [loading, onClose])

  const palette = {
    primary: {
      bar: "from-brand via-blue-500 to-sky-400",
      iconBg: "bg-blue-50 text-brand ring-blue-200/80",
      btn: "bg-brand shadow-brand/20 hover:bg-[#1741b8]",
    },
    success: {
      bar: "from-emerald-500 via-teal-500 to-emerald-400",
      iconBg: "bg-emerald-50 text-emerald-600 ring-emerald-200/80",
      btn: "bg-emerald-600 shadow-emerald-600/20 hover:bg-emerald-700",
    },
    warning: {
      bar: "from-amber-500 via-orange-400 to-amber-400",
      iconBg: "bg-amber-50 text-amber-600 ring-amber-200/80",
      btn: "bg-amber-600 shadow-amber-600/20 hover:bg-amber-700",
    },
    danger: {
      bar: "from-rose-500 via-red-500 to-rose-400",
      iconBg: "bg-rose-50 text-rose-600 ring-rose-200/80",
      btn: "bg-rose-600 shadow-rose-600/20 hover:bg-rose-700",
    },
  }[tone]

  return (
    <div
      className="fixed inset-0 z-[70] grid place-items-center overscroll-contain bg-slate-900/50 p-4 backdrop-blur-[3px]"
      role="dialog"
      aria-modal="true"
      aria-label={title}
      onMouseDown={(e) => {
        if (e.target === e.currentTarget && !loading) onClose()
      }}
    >
      <div className="w-full max-w-[440px] overflow-hidden rounded-2xl bg-white shadow-[0_24px_64px_-16px_rgba(15,23,42,0.3)] ring-1 ring-slate-200/80">
        <span
          aria-hidden="true"
          className={`block h-[3px] w-full bg-gradient-to-r ${palette.bar}`}
        />

        <div className="flex items-start justify-between gap-3 border-b border-slate-100 px-6 py-4">
          <div className="flex min-w-0 items-center gap-3">
            <span
              className={`grid size-10 shrink-0 place-items-center rounded-xl ring-1 ${palette.iconBg}`}
            >
              {tone === "danger" || tone === "warning" ? (
                <svg
                  viewBox="0 0 24 24"
                  className="size-5"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  aria-hidden="true"
                >
                  <path d="M12 9v4" />
                  <path d="M12 17h.01" />
                  <path d="M10.29 3.86 1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0Z" />
                </svg>
              ) : (
                <svg
                  viewBox="0 0 24 24"
                  className="size-5"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2.2"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  aria-hidden="true"
                >
                  <path d="M22 11.08V12a10 10 0 1 1-5.93-9.14" />
                  <path d="m9 11 3 3L22 4" />
                </svg>
              )}
            </span>
            <div className="min-w-0">
              <h2 className="truncate font-display text-[17px] font-bold leading-snug text-slate-900">
                {title}
              </h2>
              {subtitle && (
                <p className="mt-0.5 truncate text-xs font-medium text-slate-500">
                  {subtitle}
                </p>
              )}
            </div>
          </div>

          <button
            type="button"
            disabled={loading}
            onClick={onClose}
            className="grid size-8 shrink-0 place-items-center rounded-full text-slate-400 transition hover:bg-slate-100 hover:text-slate-700 disabled:opacity-40 cursor-pointer"
            aria-label="Đóng"
          >
            <svg
              viewBox="0 0 20 20"
              className="size-4"
              fill="none"
              stroke="currentColor"
              strokeWidth="2"
              strokeLinecap="round"
            >
              <path d="M5 5l10 10M15 5L5 15" />
            </svg>
          </button>
        </div>

        <div className="px-6 py-5 text-sm leading-relaxed text-slate-600">
          {description}
        </div>

        <div className="flex items-center justify-end gap-2.5 border-t border-slate-100 bg-slate-50/70 px-6 py-3.5">
          <button
            type="button"
            disabled={loading}
            onClick={onClose}
            className="inline-flex items-center justify-center rounded-xl border border-slate-200 bg-white px-4 py-2 text-xs font-semibold text-slate-700 shadow-2xs transition hover:border-slate-300 hover:bg-slate-50 hover:text-slate-900 disabled:opacity-50 cursor-pointer"
          >
            {cancel}
          </button>
          <button
            type="button"
            disabled={loading}
            onClick={() => void onConfirm()}
            className={`inline-flex items-center justify-center gap-1.5 rounded-xl px-4 py-2 text-xs font-semibold text-white shadow-sm transition active:scale-[0.98] disabled:opacity-60 cursor-pointer ${palette.btn}`}
          >
            {loading && (
              <span className="size-3.5 animate-spin rounded-full border-2 border-white border-t-transparent" />
            )}
            <span>{loading ? "Đang xử lý..." : confirm}</span>
          </button>
        </div>
      </div>
    </div>
  )
}
