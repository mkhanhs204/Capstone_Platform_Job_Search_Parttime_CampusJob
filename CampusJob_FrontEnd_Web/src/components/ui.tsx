import { actions, useStore } from "../store"
import { avatarTone, initials } from "./seeker"
import { NotificationDropdown } from "./NotificationDropdown"
import { useEffect, useId, useState, type InputHTMLAttributes, type ReactNode, type SelectHTMLAttributes, type TextareaHTMLAttributes } from "react"

export function Logo({ light = false }: { light?: boolean; caption?: boolean }) {
  return (
    <a href="#/home" className="inline-flex items-center gap-2" aria-label="CampusJob">
      <svg viewBox="0 0 40 32" className="h-7 w-9" aria-hidden>
        <path d="M20 2 2 10l18 8 18-8z" fill="#1d4ed8" />
        <path d="M9 15v8c0 3 5 6 11 6s11-3 11-6v-8l-11 5z" fill={light ? "#7aa2ff" : "#2f6bff"} />
        <path d="M36 11v11" stroke="#ffd426" strokeWidth="2.5" strokeLinecap="round" />
      </svg>
      <span className={`font-display text-[22px] font-bold tracking-tight ${light ? "text-white" : "text-navy"}`}>
        Campus<span className={light ? "text-sun" : "text-brand"}>Job</span>
      </span>
    </a>
  )
}

const btnBase =
  "inline-flex whitespace-nowrap items-center justify-center gap-2 rounded-full px-6 py-3 text-sm font-semibold transition-all duration-200 disabled:cursor-not-allowed disabled:opacity-60 active:scale-[0.98]"

const variants = {
  primary: "bg-brand text-white shadow-[0_8px_20px_-8px_rgba(29,78,216,.7)] hover:-translate-y-0.5 hover:bg-[#1741b8]",
  accent: "bg-sun text-navy shadow-[0_8px_20px_-8px_rgba(255,212,38,.9)] hover:-translate-y-0.5 hover:bg-[#ffdd4d]",
  ghost: "border-2 border-navy/15 bg-white text-navy hover:border-brand hover:text-brand",
  outline: "border-2 border-brand/30 bg-white text-brand hover:border-brand hover:bg-sky",
  danger: "bg-danger text-white hover:brightness-95",
}

export function Button({
  variant = "primary",
  className = "",
  ...props
}: React.ButtonHTMLAttributes<HTMLButtonElement> & { variant?: keyof typeof variants }) {
  return <button {...props} className={`${btnBase} ${variants[variant]} ${className}`} />
}

export const linkBtn = (variant: "primary" | "ghost" | "accent" = "primary") => `${btnBase} ${variants[variant]}`

const inputCls =
  "w-full rounded-xl border-2 bg-snow px-4 py-3 text-[15px] text-ink transition-colors placeholder:text-ink-soft/55 focus:border-brand focus:bg-white focus:outline-none"

export function Field({
  label,
  error,
  hint,
  right,
  id,
  "aria-describedby": describedBy,
  ...props
}: InputHTMLAttributes<HTMLInputElement> & { label: string; error?: string; hint?: string; right?: ReactNode }) {
  const generatedId = useId()
  const inputId = id ?? generatedId
  const descriptionId = error || hint ? inputId + "-description" : undefined
  return (
    <div className="block">
      <span className="mb-1.5 flex items-center justify-between text-sm font-semibold">
        <label htmlFor={inputId}>{label}</label>
        {right}
      </span>
      <input {...props} id={inputId} aria-invalid={error ? true : props["aria-invalid"]} aria-describedby={[describedBy, descriptionId].filter(Boolean).join(" ") || undefined} className={`${inputCls} ${error ? "border-danger" : "border-rule"}`} />
      {error ? <span id={descriptionId} className="mt-1 block text-xs text-danger">{error}</span> : hint ? <span id={descriptionId} className="mt-1 block text-xs text-ink-soft">{hint}</span> : null}
    </div>
  )
}

export function PasswordField({
  label,
  error,
  hint,
  id,
  "aria-describedby": describedBy,
  disabled,
  className = "",
  extra,
  ...props
}: InputHTMLAttributes<HTMLInputElement> & {
  label: string
  error?: string
  hint?: string
  extra?: ReactNode
}) {
  const [show, setShow] = useState(false)
  const generatedId = useId()
  const inputId = id ?? generatedId
  const descriptionId = error || hint ? inputId + "-description" : undefined

  return (
    <div className="block">
      <span className="mb-1.5 flex items-center justify-between text-sm font-semibold">
        <label htmlFor={inputId}>{label}</label>
        {extra}
      </span>
      <div className="relative">
        <input
          {...props}
          id={inputId}
          disabled={disabled}
          type={show ? "text" : "password"}
          aria-invalid={error ? true : props["aria-invalid"]}
          aria-describedby={
            [describedBy, descriptionId].filter(Boolean).join(" ") || undefined
          }
          className={`${inputCls} pr-11 ${error ? "border-danger" : "border-rule"} ${className}`}
        />
        <button
          type="button"
          tabIndex={-1}
          disabled={disabled}
          aria-label={show ? "Ẩn mật khẩu" : "Hiện mật khẩu"}
          title={show ? "Ẩn mật khẩu" : "Hiện mật khẩu"}
          onClick={() => setShow(!show)}
          className="absolute right-3.5 top-1/2 -translate-y-1/2 rounded-lg p-1 text-ink-soft hover:bg-mist hover:text-navy transition-colors cursor-pointer disabled:opacity-40"
        >
          {show ? (
            <svg
              className="size-5"
              fill="none"
              viewBox="0 0 24 24"
              stroke="currentColor"
              strokeWidth={1.8}
              aria-hidden="true"
            >
              <path
                strokeLinecap="round"
                strokeLinejoin="round"
                d="M3.98 8.223A10.477 10.477 0 001.934 12C3.226 16.338 7.244 19.5 12 19.5c.993 0 1.953-.138 2.863-.395M6.228 6.228A10.45 10.45 0 0112 4.5c4.756 0 8.773 3.162 10.065 7.498a10.523 10.523 0 01-4.293 5.774M6.228 6.228L3 3m3.228 3.228l3.65 3.65m7.894 7.894L21 21m-3.228-3.228l-3.65-3.65m0 0a3 3 0 10-4.243-4.243m4.242 4.242L9.88 9.88"
              />
            </svg>
          ) : (
            <svg
              className="size-5"
              fill="none"
              viewBox="0 0 24 24"
              stroke="currentColor"
              strokeWidth={1.8}
              aria-hidden="true"
            >
              <path
                strokeLinecap="round"
                strokeLinejoin="round"
                d="M2.036 12.322a1.012 1.012 0 010-.639C3.423 7.51 7.36 4.5 12 4.5c4.638 0 8.573 3.007 9.963 7.178.07.207.07.431 0 .639C20.577 16.49 16.64 19.5 12 19.5c-4.638 0-8.573-3.007-9.963-7.178z"
              />
              <path
                strokeLinecap="round"
                strokeLinejoin="round"
                d="M15 12a3 3 0 11-6 0 3 3 0 016 0z"
              />
            </svg>
          )}
        </button>
      </div>
      {error ? (
        <span id={descriptionId} className="mt-1 block text-xs text-danger">
          {error}
        </span>
      ) : hint ? (
        <span id={descriptionId} className="mt-1 block text-xs text-ink-soft">
          {hint}
        </span>
      ) : null}
    </div>
  )
}

export function Select({ label, children, error, hint, id, ...props }: SelectHTMLAttributes<HTMLSelectElement> & { label: string; children: ReactNode; error?: string; hint?: string }) {
  const generatedId = useId()
  const inputId = id ?? generatedId
  return (
    <div className="block">
      <label htmlFor={inputId} className="mb-1.5 block text-sm font-semibold">{label}</label>
      <select {...props} id={inputId} aria-invalid={error ? true : props["aria-invalid"]} aria-describedby={[props["aria-describedby"], error || hint ? inputId + "-description" : undefined].filter(Boolean).join(" ") || undefined} className={`${inputCls} ${error ? "border-danger" : "border-rule"}`}>
        {children}
      </select>
      {(error || hint) && <p id={inputId + "-description"} className={"mt-1 text-xs " + (error ? "text-danger" : "text-ink-soft")}>{error || hint}</p>}
    </div>
  )
}

export function TextareaField({ label, error, hint, id, ...props }: TextareaHTMLAttributes<HTMLTextAreaElement> & { label: string; error?: string; hint?: string }) {
  const generatedId = useId()
  const inputId = id ?? generatedId
  return (
    <div className="block">
      <label htmlFor={inputId} className="mb-1.5 block text-sm font-semibold">{label}</label>
      <textarea {...props} id={inputId} aria-invalid={error ? true : props["aria-invalid"]} aria-describedby={[props["aria-describedby"], error || hint ? inputId + "-description" : undefined].filter(Boolean).join(" ") || undefined} className={`${inputCls} ${error ? "border-danger" : "border-rule"}`} />
      {(error || hint) && <p id={inputId + "-description"} className={"mt-1 text-xs " + (error ? "text-danger" : "text-ink-soft")}>{error || hint}</p>}
    </div>
  )
}

const seekerNav = [
  { label: "Tìm việc", href: "#/jobs", match: ["jobs", "job"], icon: "briefcase" },
  { label: "Lịch cá nhân", href: "#/schedule", match: ["schedule"], icon: "calendar" },
  { label: "Việc của tôi", href: "#/applications", match: ["applications"], icon: "bookmark" },
  { label: "Cộng đồng", href: "/community", match: ["community"], icon: "community" },
]

function NavIcon({ icon }: { icon?: string }) {
  if (icon === "home") {
    return (
      <svg viewBox="0 0 24 24" className="size-4 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
        <path d="m3 10 9-7 9 7M5 9v12h14V9M9 21v-8h6v8" />
      </svg>
    )
  }
  if (icon === "briefcase") {
    return (
      <svg viewBox="0 0 24 24" className="size-4 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
        <rect width="18" height="14" x="3" y="7" rx="2" />
        <path d="M8 7V5a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2" />
        <circle cx="12" cy="14" r="1" />
      </svg>
    )
  }
  if (icon === "calendar") {
    return (
      <svg viewBox="0 0 24 24" className="size-4 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
        <rect width="18" height="18" x="3" y="4" rx="2" />
        <path d="M16 2v4M8 2v4M3 10h18" />
      </svg>
    )
  }
  if (icon === "bookmark") {
    return (
      <svg viewBox="0 0 24 24" className="size-4 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
        <path d="m19 21-7-4-7 4V5a2 2 0 0 1 2-2h10a2 2 0 0 1 2 2v16z" />
      </svg>
    )
  }
  if (icon === "community") {
    return (
      <svg viewBox="0 0 24 24" className="size-4 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
        <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" />
      </svg>
    )
  }
  if (icon === "clipboard-check") {
    return (
      <svg viewBox="0 0 24 24" className="size-4 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
        <path d="M16 4h2a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2h2" />
        <rect x="8" y="2" width="8" height="4" rx="1" ry="1" />
        <path d="m9 14 2 2 4-4" />
      </svg>
    )
  }
  if (icon === "flag") {
    return (
      <svg viewBox="0 0 24 24" className="size-4 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
        <path d="M4 15s1-1 4-1 5 2 8 2 4-1 4-1V3s-1 1-4 1-5-2-8-2-4 1-4 1z" />
        <line x1="4" y1="22" x2="4" y2="15" />
      </svg>
    )
  }
  return null
}

const adminHeaderNav = [
  { label: "Tìm việc", href: "#/jobs", match: ["jobs", "job"], icon: "briefcase" },
  { label: "Cộng đồng", href: "/community", match: ["community"], icon: "community" },
]

const adminAccountLinks = [
  { label: "Truy cập trang quản trị", href: "/admin" },
]

const publicPortalNav = [
  { label: "Tìm việc", href: "#/jobs", match: ["jobs", "job"], icon: "briefcase" },
  { label: "Cộng đồng", href: "/community", match: ["community"], icon: "community" },
]

const managerHeaderNav = [
  { label: "Tìm việc", href: "#/jobs", match: ["jobs", "job"], icon: "briefcase" },
  { label: "Cộng đồng", href: "/community", match: ["community"], icon: "community" },
  { label: "Kiểm duyệt tin", href: "#/m/jobs", match: ["m/jobs"], icon: "clipboard-check" },
  { label: "Báo cáo vi phạm", href: "#/m/reports", match: ["m/reports", "reports"], icon: "flag" },
]

export function Header({ route }: { route: string }) {
  const [open, setOpen] = useState(false)
  const [menu, setMenu] = useState(false)
  const { user, unreadNotificationCount } = useStore()
  const isAdmin = user?.role === "admin"
  const unread = unreadNotificationCount
  const activeNav = user?.role === "recruiter" ? publicPortalNav : user?.role === "manager" ? managerHeaderNav : seekerNav
  const headerNav = isAdmin ? adminHeaderNav : activeNav

  return (
    <header className="sticky top-0 z-40 border-b border-rule/70 bg-white/85 backdrop-blur-xl">
      <div className="mx-auto flex h-[72px] max-w-6xl items-center gap-6 px-5">
        <Logo />
        <nav aria-label="Điều hướng chính" className="ml-2 hidden items-center gap-1.5 text-sm lg:flex">
          {headerNav.map((n) => {
            const active = n.match.includes(route)
            const iconName = (n as { icon?: string }).icon
            return (
              <a
                key={n.label}
                href={n.href}
                aria-current={active ? "page" : undefined}
                className={`flex items-center gap-2 whitespace-nowrap rounded-full px-4 py-2 font-medium transition-colors duration-100 ${
                  active
                    ? "bg-[#1877F2] text-white font-semibold shadow-xs"
                    : "text-slate-600 hover:bg-slate-100 hover:text-slate-900"
                }`}
              >
                <NavIcon icon={iconName} />
                <span>{n.label}</span>
              </a>
            )
          })}
        </nav>
        {user ? (
          <div className="relative ml-auto hidden items-center gap-2.5 md:flex">
            {user.role === "recruiter" && (
              <a
                href="#/r"
                title="Truy cập Quản lý tuyển dụng"
                className="group inline-flex shrink-0 items-center gap-2 whitespace-nowrap rounded-full bg-gradient-to-r from-[#0d2149] to-brand px-4 py-2 text-xs font-bold text-white shadow-sm transition-all hover:shadow-md hover:brightness-110 active:scale-95"
              >
                <svg
                  className="size-3.5 shrink-0 text-white/90 transition-transform group-hover:scale-110"
                  viewBox="0 0 24 24"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2.2"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  aria-hidden="true"
                >
                  <rect width="16" height="20" x="4" y="2" rx="2" ry="2" />
                  <path d="M9 22v-4h6v4" />
                  <path d="M8 6h.01M16 6h.01M12 6h.01M12 10h.01M12 14h.01M16 10h.01M16 14h.01M8 10h.01M8 14h.01" />
                </svg>
                <span>Quản lý tuyển dụng</span>
                <svg
                  className="size-3 shrink-0 text-white/80 transition-transform group-hover:translate-x-0.5"
                  viewBox="0 0 24 24"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2.5"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  aria-hidden="true"
                >
                  <path d="M5 12h14M12 5l7 7-7 7" />
                </svg>
              </a>
            )}
            {user.role === "manager" && (
              <a
                href="#/m"
                title="Truy cập Bảng quản lý"
                className="group inline-flex shrink-0 items-center gap-2 whitespace-nowrap rounded-full bg-gradient-to-r from-[#0d2149] to-brand px-4 py-2 text-xs font-bold text-white shadow-sm transition-all hover:shadow-md hover:brightness-110 active:scale-95"
              >
                <svg
                  className="size-3.5 shrink-0 text-white/90 transition-transform group-hover:scale-110"
                  viewBox="0 0 24 24"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2.2"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  aria-hidden="true"
                >
                  <rect width="7" height="9" x="3" y="3" rx="1" />
                  <rect width="7" height="5" x="14" y="3" rx="1" />
                  <rect width="7" height="9" x="14" y="12" rx="1" />
                  <rect width="7" height="5" x="3" y="16" rx="1" />
                </svg>
                <span>Bảng quản lý</span>
                <svg
                  className="size-3 shrink-0 text-white/80 transition-transform group-hover:translate-x-0.5"
                  viewBox="0 0 24 24"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2.5"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  aria-hidden="true"
                >
                  <path d="M5 12h14M12 5l7 7-7 7" />
                </svg>
              </a>
            )}
            {user.role === "admin" && (
              <a
                href="/admin"
                title="Truy cập Trang quản trị"
                className="group inline-flex shrink-0 items-center gap-2 whitespace-nowrap rounded-full bg-gradient-to-r from-[#0d2149] to-brand px-4 py-2 text-xs font-bold text-white shadow-sm transition-all hover:shadow-md hover:brightness-110 active:scale-95"
              >
                <svg
                  className="size-3.5 shrink-0 text-white/90 transition-transform group-hover:scale-110"
                  viewBox="0 0 24 24"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2.2"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  aria-hidden="true"
                >
                  <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z" />
                </svg>
                <span>Trang quản trị</span>
                <svg
                  className="size-3 shrink-0 text-white/80 transition-transform group-hover:translate-x-0.5"
                  viewBox="0 0 24 24"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2.5"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  aria-hidden="true"
                >
                  <path d="M5 12h14M12 5l7 7-7 7" />
                </svg>
              </a>
            )}
            <NotificationDropdown notificationsUrl={isAdmin ? "/admin/notifications" : "#/notifications"} />
            <div className="relative">
              <button
                onClick={() => setMenu(!menu)}
                aria-expanded={menu}
                aria-label="Menu tài khoản"
                className="flex items-center gap-1.5 rounded-full border border-slate-200 py-1 pl-1 pr-2.5 text-sm font-semibold transition hover:border-[#1877F2] cursor-pointer bg-white shadow-2xs"
              >
                {user.avatarUrl ? (
                  <span className="relative size-8 shrink-0">
                    <img src={user.avatarUrl} alt={user.name} className="size-8 rounded-full object-cover" />
                    {unread > 0 && <span className="absolute -right-1 -top-1 size-3 rounded-full border-2 border-white bg-red-500" />}
                  </span>
                ) : (
                  <span className={`relative grid size-8 place-items-center rounded-full font-display text-xs font-bold ${avatarTone(user.name)}`}>
                    {initials(user.name)}
                    {unread > 0 && <span className="absolute -right-1 -top-1 size-3 rounded-full border-2 border-white bg-red-500" />}
                  </span>
                )}
                <span>{isAdmin ? "Quản trị viên" : user.name.split(" ").pop()}</span>
                <svg viewBox="0 0 24 24" className="size-3.5 text-slate-500" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <path d="m6 9 6 6 6-6" />
                </svg>
              </button>
              {menu && (
                <div className="absolute right-0 top-12 w-56 rounded-2xl border border-rule bg-white p-2 text-sm shadow-xl z-50 animate-in fade-in zoom-in-95 duration-100" onClick={() => setMenu(false)}>
                  {(user.role === "manager"
                    ? [["Tổng quan", "#/m"], ["Cộng đồng", "/community"], ["Kiểm duyệt tin", "#/m/jobs"], ["Báo cáo vi phạm", "#/m/reports"], ["Giao dịch", "#/m/tx"], [`Thông báo${unread ? ` (${unread})` : ""}`, "#/notifications"], ["Tài khoản", "#/m/account"]]
                    : user.role === "admin"
                    ? adminAccountLinks.map(({ label, href }) => [label, href])
                    : user.role === "recruiter"
                    ? [["Bảng điều khiển", "#/r"], ["Tin tuyển dụng", "#/r/jobs"], ["Ứng viên", "#/r/candidates"], ["Gói đăng tin", "#/r/packages"], ["Hồ sơ nhà tuyển dụng", "#/r/company"], [`Thông báo${unread ? ` (${unread})` : ""}`, "#/notifications"], ["Tài khoản", "#/r/account"]]
                    : [["Hồ sơ của tôi", "#/me"], ["Tiêu chí tìm việc", "#/preferences"], [`Thông báo${unread ? ` (${unread})` : ""}`, "#/notifications"], ["Tài khoản", "#/account"]]
                  ).map(([l, h]) => (
                    <a key={l} href={h} className="block rounded-xl px-3 py-2 hover:bg-mist transition">{l}</a>
                  ))}
                  <button onClick={() => { actions.logout(); window.location.hash = "#/home" }} className="mt-1 block w-full rounded-xl border-t border-rule px-3 py-2 pt-3 text-left font-semibold text-danger hover:bg-mist cursor-pointer transition">Đăng xuất</button>
                </div>
              )}
            </div>
          </div>
        ) : (
          <div className="ml-auto hidden items-center gap-2 md:flex">
            <a href="#/login" className={`${btnBase} !px-5 !py-2 ${variants.ghost} ${route === "login" ? "!border-brand !text-brand" : ""}`}>
              Đăng nhập
            </a>
            <a href="#/register" className={`${btnBase} !px-5 !py-2 ${variants.primary}`}>
              Đăng ký
            </a>
          </div>
        )}
        <button className="ml-auto rounded-full border-2 border-rule px-4 py-1.5 text-sm font-semibold lg:hidden" onClick={() => setOpen(!open)} aria-expanded={open}>
          {open ? "Đóng" : "Menu"}
        </button>
      </div>
      {open && (
        <div className="space-y-1 border-t border-rule bg-white px-5 pb-4 pt-2 text-sm font-medium lg:hidden" onClick={() => setOpen(false)}>
          {[
            ...(isAdmin ? adminHeaderNav : activeNav),
            ...(user
              ? user.role === "manager"
                ? [
                    { label: "Tổng quan", href: "#/m" },
                    { label: "Kiểm duyệt tin", href: "#/m/jobs" },
                    { label: "Báo cáo vi phạm", href: "#/m/reports" },
                    { label: `Thông báo${unread ? ` (${unread})` : ""}`, href: "#/notifications" },
                    { label: "Tài khoản", href: "#/m/account" },
                  ]
                : user.role === "admin"
                ? adminAccountLinks
                : user.role === "recruiter"
                ? [
                    { label: "Bảng điều khiển", href: "#/r" },
                    { label: "Tin tuyển dụng", href: "#/r/jobs" },
                    { label: "Gói đăng tin", href: "#/r/packages" },
                    { label: `Thông báo${unread ? ` (${unread})` : ""}`, href: "#/notifications" },
                    { label: "Tài khoản", href: "#/r/account" },
                  ]
                : [
                    { label: "Hồ sơ của tôi", href: "#/me" },
                    { label: "Tiêu chí tìm việc", href: "#/preferences" },
                    { label: `Thông báo${unread ? ` (${unread})` : ""}`, href: "#/notifications" },
                    { label: "Tài khoản", href: "#/account" },
                  ]
              : [
                  { label: "Đăng nhập", href: "#/login" },
                  { label: "Đăng ký", href: "#/register" },
                ]),
          ].map((l) => (
            <a key={l.label} href={l.href} className="block py-2.5">
              {l.label}
            </a>
          ))}
          {user && (
            <button onClick={() => { actions.logout(); window.location.hash = "#/home" }} className="block w-full border-t border-rule py-2.5 text-left font-semibold text-danger">
              Đăng xuất
            </button>
          )}
        </div>
      )}
    </header>
  )
}

export function Footer() {
  const cols = [
    { t: "Khám phá việc làm", l: [["Việc làm mới", "#/jobs"], ["Việc làm theo quận", "#/jobs"], ["Việc làm gia sư", "#/jobs?q=gia+s%C6%B0"], ["Việc làm F&B", "#/jobs?q=ph%E1%BB%A5c+v%E1%BB%A5"]] },
    { t: "Dành cho ứng viên & NTD", l: [["Hướng dẫn viết hồ sơ", "#/info/cv"], ["Cộng đồng", "/community"], ["Đăng ký ứng viên", "#/register?as=seeker"], ["Đăng ký tuyển dụng", "#/register?as=recruiter"]] },
    { t: "Hỗ trợ & pháp lý", l: [["Trung tâm trợ giúp", "#/info/help"], ["Điều khoản sử dụng", "#/info/terms"], ["Chính sách bảo mật", "#/info/privacy"], ["Khiếu nại & Báo cáo", "#/info/complaint"]] },
  ]
  const socials = [
    { label: "Facebook", color: "#1877F2", path: "M24 12.07C24 5.41 18.63 0 12 0S0 5.4 0 12.07C0 18.1 4.39 23.1 10.13 24v-8.44H7.08v-3.49h3.04V9.41c0-3.02 1.8-4.7 4.54-4.7 1.31 0 2.68.24 2.68.24v2.97h-1.5c-1.5 0-1.96.93-1.96 1.89v2.26h3.32l-.53 3.5h-2.8V24C19.62 23.1 24 18.1 24 12.07Z" },
    { label: "TikTok", color: "#111827", path: "M19.59 6.69a4.83 4.83 0 0 1-3.77-4.25V2h-3.45v13.67a2.89 2.89 0 0 1-5.2 1.74 2.89 2.89 0 0 1 2.31-4.64c.3 0 .58.04.86.12V9.4a6.34 6.34 0 0 0-1-.08A6.34 6.34 0 0 0 3 15.66a6.34 6.34 0 0 0 10.86 4.43A6.3 6.3 0 0 0 15.82 15.66V8.69a8.16 8.16 0 0 0 4.77 1.52V6.77a4.85 4.85 0 0 1-1-.08Z" },
    { label: "YouTube", color: "#FF0000", path: "M23.5 6.19a3.02 3.02 0 0 0-2.12-2.14C19.5 3.55 12 3.55 12 3.55s-7.5 0-9.38.5A3.02 3.02 0 0 0 .5 6.19C0 8.08 0 12 0 12s0 3.92.5 5.81a3.02 3.02 0 0 0 2.12 2.14c1.88.5 9.38.5 9.38.5s7.5 0 9.38-.5a3.02 3.02 0 0 0 2.12-2.14C24 15.92 24 12 24 12s0-3.92-.5-5.81ZM9.55 15.57V8.43L15.82 12l-6.27 3.57Z" },
    { label: "Discord", color: "#5865F2", path: "M20.32 4.37a19.8 19.8 0 0 0-4.89-1.52.07.07 0 0 0-.08.04c-.21.38-.44.87-.61 1.25a18.27 18.27 0 0 0-5.49 0 12.64 12.64 0 0 0-.62-1.25.08.08 0 0 0-.08-.04 19.74 19.74 0 0 0-4.88 1.52.07.07 0 0 0-.04.03C.53 9.05-.32 13.58.1 18.06a.08.08 0 0 0 .03.06 19.9 19.9 0 0 0 5.99 3.03.08.08 0 0 0 .08-.03c.46-.63.87-1.3 1.23-1.99a.08.08 0 0 0-.04-.11 13.1 13.1 0 0 1-1.87-.89.08.08 0 0 1-.01-.13l.37-.29a.07.07 0 0 1 .08-.01c3.93 1.79 8.18 1.79 12.06 0a.07.07 0 0 1 .08.01l.37.29a.08.08 0 0 1-.01.13c-.6.35-1.22.65-1.87.89a.08.08 0 0 0-.04.11c.36.7.78 1.36 1.23 1.99a.08.08 0 0 0 .08.03 19.84 19.84 0 0 0 6-3.03.08.08 0 0 0 .03-.06c.5-5.18-.84-9.67-3.55-13.66a.06.06 0 0 0-.03-.03ZM8.02 15.33c-1.18 0-2.16-1.08-2.16-2.42 0-1.33.96-2.42 2.16-2.42 1.21 0 2.18 1.1 2.16 2.42 0 1.34-.96 2.42-2.16 2.42Zm7.97 0c-1.18 0-2.15-1.08-2.15-2.42 0-1.33.95-2.42 2.15-2.42 1.21 0 2.18 1.1 2.16 2.42 0 1.34-.95 2.42-2.16 2.42Z" },
  ]
  return (
    <footer className="mt-auto border-t border-rule/70 bg-white text-ink-soft">
      <div className="mx-auto grid max-w-6xl gap-10 px-5 py-12 md:grid-cols-[1.3fr_1fr_1fr_1fr_1fr]">
        <div>
          <Logo />
          <p className="mt-3 max-w-[220px] text-sm leading-relaxed">Nền tảng kết nối việc làm part-time dành cho sinh viên.</p>
          <p className="mt-4 text-[13px] leading-6">
            hotro@campusjob.vn
            <br />
            Hotline 1900 6820 (8:00 – 18:00)
          </p>
        </div>
        {cols.map((c) => (
          <div key={c.t}>
            <h4 className="mb-3.5 text-sm font-bold text-navy">{c.t}</h4>
            <ul className="space-y-2 text-[13px]">
              {c.l.map(([x, h]) => (
                <li key={x}>
                  <a href={h} className="transition-colors hover:text-brand">
                    {x}
                  </a>
                </li>
              ))}
            </ul>
          </div>
        ))}
        <div>
          <h4 className="mb-3.5 text-sm font-bold text-navy">Kết nối với chúng tôi</h4>
          <div className="flex items-center gap-3">
            {socials.map((s) => (
              <span
                key={s.label}
                title={s.label}
                aria-label={s.label}
                className="grid size-9 place-items-center rounded-full bg-snow transition-transform hover:-translate-y-0.5"
              >
                <svg viewBox="0 0 24 24" className="size-[18px]" fill={s.color} aria-hidden="true">
                  <path d={s.path} />
                </svg>
              </span>
            ))}
          </div>
        </div>
      </div>
      <div className="border-t border-rule/70">
        <div className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-2 px-5 py-4 text-xs text-ink-soft/80">
          <span>© 2026 CampusJob. Bản quyền thuộc về Hệ thống Hỗ trợ Việc làm Sinh viên.</span>
          <span>Phiên bản v2.4</span>
        </div>
      </div>
    </footer>
  )
}

export function AuthLayout({ left, children }: { left: ReactNode; children: ReactNode }) {
  return (
    <div className="wash relative flex-1 overflow-hidden">
      <div className="mx-auto grid w-full max-w-6xl items-start gap-12 px-5 py-14 lg:grid-cols-[1.05fr_1fr] lg:py-20">
        <section className="[&_h1]:font-extrabold [&_h1]:text-navy">{left}</section>
        <section className="relative rounded-[28px] border border-white bg-white p-7 shadow-[0_30px_80px_-30px_rgba(29,78,216,.45)] sm:p-9">
          <span className="floaty absolute -right-3 -top-5 hidden rotate-6 rounded-lg bg-sun px-3 py-1.5 font-hand text-sm text-navy shadow-md sm:block" style={{ ["--r" as string]: "6deg" }}>
            Cùng lớp, cơ hội lớn hơn
          </span>
          {children}
        </section>
      </div>
    </div>
  )
}

export function NoteBar({ children }: { children: ReactNode }) {
  return <p className="rounded-2xl bg-sky px-4 py-3 text-sm leading-relaxed text-ink-soft">{children}</p>
}
