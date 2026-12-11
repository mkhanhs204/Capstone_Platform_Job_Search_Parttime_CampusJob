import { actions, useStore } from "../store"
import { SafeAvatar, avatarTone, initials } from "./seeker"
import { NotificationDropdown } from "./NotificationDropdown"
import { useEffect, useId, useRef, useState, type InputHTMLAttributes, type ReactNode, type SelectHTMLAttributes, type TextareaHTMLAttributes } from "react"

export function Logo({ light = false }: { light?: boolean; caption?: boolean }) {
  return (
    <a href="/home" className="inline-flex items-center gap-2.5" aria-label="CampusJob">
      <img
        src="/images/campusjob-logo.png"
        alt=""
        aria-hidden="true"
        className={`size-9 shrink-0 object-contain ${light ? "rounded-xl bg-white p-1 shadow-xs" : ""}`}
      />
      <span className={`font-display text-[22px] font-bold tracking-tight ${light ? "text-white" : "text-navy"}`}>
        Campus<span className={light ? "text-sun" : "text-brand"}>Job</span>
      </span>
    </a>
  )
}

const btnBase =
  "inline-flex cursor-pointer whitespace-nowrap items-center justify-center gap-2 rounded-full px-6 py-3 text-sm font-semibold transition-all duration-200 disabled:cursor-not-allowed disabled:opacity-60 active:scale-[0.98]"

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
  "w-full rounded-xl border-2 bg-snow px-4 py-3 text-[15px] text-ink transition-colors placeholder:text-ink-soft/55 focus:border-brand focus:bg-white focus:outline-none disabled:cursor-not-allowed disabled:border-slate-200/90 disabled:bg-slate-100/85 disabled:text-ink-soft"

export function Field({
  label,
  error,
  hint,
  right,
  id,
  "aria-describedby": describedBy,
  className = "",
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
      <input {...props} id={inputId} aria-invalid={error ? true : props["aria-invalid"]} aria-describedby={[describedBy, descriptionId].filter(Boolean).join(" ") || undefined} className={`${inputCls} ${error ? "border-danger" : "border-rule"} ${className}`} />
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

const guestNav = [
  { label: "Tìm việc", href: "/jobs", match: ["jobs", "job"], icon: "briefcase" },
  { label: "Cộng đồng", href: "/community", match: ["community"], icon: "community" },
  { label: "Nhà tuyển dụng", href: "/for-recruiters", match: ["for-recruiters"], icon: "building" },
]

const seekerNav = [
  { label: "Tìm việc", href: "/jobs", match: ["jobs", "job"], icon: "briefcase" },
  { label: "Lịch cá nhân", href: "/schedule", match: ["schedule"], icon: "calendar" },
  { label: "Việc của tôi", href: "/applications", match: ["applications"], icon: "bookmark" },
  { label: "Cộng đồng", href: "/community", match: ["community"], icon: "community" },
  { label: "Nhà tuyển dụng", href: "/for-recruiters", match: ["for-recruiters"], icon: "building" },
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
  if (icon === "building") {
    return (
      <svg viewBox="0 0 24 24" className="size-4 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
        <rect width="16" height="20" x="4" y="2" rx="2" ry="2" />
        <path d="M9 22v-4h6v4M8 6h.01M16 6h.01M12 6h.01M12 10h.01M12 14h.01M16 10h.01M16 14h.01M8 10h.01M8 14h.01" />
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
  { label: "Tìm việc", href: "/jobs", match: ["jobs", "job"], icon: "briefcase" },
  { label: "Cộng đồng", href: "/community", match: ["community"], icon: "community" },
]

const adminMobileLinks = [
  { label: "Trang quản trị", href: "/admin" },
  { label: "Thông báo hệ thống", href: "/admin/notifications" },
  { label: "Đổi mật khẩu", href: "/admin/account" },
]

interface AccountMenuItem {
  label: string
  href: string
  icon: "bell" | "log" | "key" | "wallet" | "briefcase" | "users" | "package" | "building" | "user" | "sliders"
  badge?: number
}

function AccountMenuIcon({ icon }: { icon: AccountMenuItem["icon"] | "logout" }) {
  const cls = "size-4 shrink-0"
  switch (icon) {
    case "bell":
      return (
        <svg viewBox="0 0 24 24" className={cls} fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9" />
          <path d="M10.3 21a1.94 1.94 0 0 0 3.4 0" />
        </svg>
      )
    case "log":
      return (
        <svg viewBox="0 0 24 24" className={cls} fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <rect x="4" y="4" width="16" height="16" rx="2" />
          <path d="M8 9h8M8 13h8M8 17h5" />
        </svg>
      )
    case "key":
      return (
        <svg viewBox="0 0 24 24" className={cls} fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <circle cx="8" cy="15" r="4" />
          <path d="m11 12 8-8M16 7l2 2M14 9l2 2" />
        </svg>
      )
    case "wallet":
      return (
        <svg viewBox="0 0 24 24" className={cls} fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <rect x="2" y="5" width="20" height="14" rx="2" />
          <line x1="2" y1="10" x2="22" y2="10" />
        </svg>
      )
    case "briefcase":
      return <NavIcon icon="briefcase" />
    case "users":
      return (
        <svg viewBox="0 0 24 24" className={cls} fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2" />
          <circle cx="9" cy="7" r="4" />
          <path d="M22 21v-2a4 4 0 0 0-3-3.87M16 3.13a4 4 0 0 1 0 7.75" />
        </svg>
      )
    case "package":
      return (
        <svg viewBox="0 0 24 24" className={cls} fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <path d="m16.5 9.4-9-5.19M21 16V8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73l7 4a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16z" />
          <polyline points="3.27 6.96 12 12.01 20.73 6.96" />
          <line x1="12" y1="22.08" x2="12" y2="12" />
        </svg>
      )
    case "building":
      return (
        <svg viewBox="0 0 24 24" className={cls} fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <rect width="16" height="20" x="4" y="2" rx="2" ry="2" />
          <path d="M9 22v-4h6v4M8 6h.01M16 6h.01M12 6h.01M12 10h.01M12 14h.01M16 10h.01M16 14h.01M8 10h.01M8 14h.01" />
        </svg>
      )
    case "sliders":
      return (
        <svg viewBox="0 0 24 24" className={cls} fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <line x1="4" y1="21" x2="4" y2="14" />
          <line x1="4" y1="10" x2="4" y2="3" />
          <line x1="12" y1="21" x2="12" y2="12" />
          <line x1="12" y1="8" x2="12" y2="3" />
          <line x1="20" y1="21" x2="20" y2="16" />
          <line x1="20" y1="12" x2="20" y2="3" />
          <line x1="2" y1="14" x2="6" y2="14" />
          <line x1="10" y1="8" x2="14" y2="8" />
          <line x1="18" y1="16" x2="22" y2="16" />
        </svg>
      )
    case "logout":
      return (
        <svg viewBox="0 0 24 24" className={cls} fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4" />
          <polyline points="16 17 21 12 16 7" />
          <line x1="21" y1="12" x2="9" y2="12" />
        </svg>
      )
    case "user":
    default:
      return (
        <svg viewBox="0 0 24 24" className={cls} fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <path d="M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2" />
          <circle cx="12" cy="7" r="4" />
        </svg>
      )
  }
}

const ROLE_CONSOLE_CTA: Record<
  "recruiter" | "manager" | "admin",
  { href: string; label: string; title: string; icon: ReactNode }
> = {
  recruiter: {
    href: "/r",
    label: "Quản lý tuyển dụng",
    title: "Truy cập Quản lý tuyển dụng",
    icon: (
      <>
        <rect width="16" height="20" x="4" y="2" rx="2" ry="2" />
        <path d="M9 22v-4h6v4" />
        <path d="M8 6h.01M16 6h.01M12 6h.01M12 10h.01M12 14h.01M16 10h.01M16 14h.01M8 10h.01M8 14h.01" />
      </>
    ),
  },
  manager: {
    href: "/manager",
    label: "Bảng quản lý",
    title: "Truy cập Bảng quản lý",
    icon: (
      <>
        <rect width="7" height="9" x="3" y="3" rx="1" />
        <rect width="7" height="5" x="14" y="3" rx="1" />
        <rect width="7" height="9" x="14" y="12" rx="1" />
        <rect width="7" height="5" x="3" y="16" rx="1" />
      </>
    ),
  },
  admin: {
    href: "/admin",
    label: "Trang quản trị",
    title: "Truy cập Trang quản trị",
    icon: <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z" />,
  },
}

const ROLE_LABEL: Record<string, string> = {
  admin: "Quản trị viên",
  manager: "Quản lý vận hành",
  recruiter: "Nhà tuyển dụng",
  seeker: "Ứng viên",
}

function getAccountMenuItems(role: string, unread: number): AccountMenuItem[] {
  if (role === "admin") {
    return [
      { label: "Thông báo hệ thống", href: "/admin/notifications", icon: "bell", badge: unread },
      { label: "Nhật ký hệ thống", href: "/admin/logs", icon: "log" },
      { label: "Đổi mật khẩu", href: "/admin/account", icon: "key" },
    ]
  }
  if (role === "manager") {
    return [
      { label: "Thông báo", href: "/manager/notifications", icon: "bell", badge: unread },
      { label: "Giao dịch", href: "/manager/tx", icon: "wallet" },
      { label: "Tài khoản", href: "/manager/account", icon: "key" },
    ]
  }
  if (role === "recruiter") {
    return [
      { label: "Tin tuyển dụng", href: "/r/jobs", icon: "briefcase" },
      { label: "Ứng viên", href: "/r/candidates", icon: "users" },
      { label: "Gói đăng tin", href: "/r/packages", icon: "package" },
      { label: "Hồ sơ nhà tuyển dụng", href: "/r/company", icon: "building" },
      { label: "Thông báo", href: "/notifications", icon: "bell", badge: unread },
      { label: "Tài khoản", href: "/r/account", icon: "key" },
    ]
  }
  return [
    { label: "Hồ sơ của tôi", href: "/me", icon: "user" },
    { label: "Tiêu chí tìm việc", href: "/preferences", icon: "sliders" },
    { label: "Thông báo", href: "/notifications", icon: "bell", badge: unread },
    { label: "Tài khoản", href: "/account", icon: "key" },
  ]
}

const publicPortalNav = [
  { label: "Tìm việc", href: "/jobs", match: ["jobs", "job"], icon: "briefcase" },
  { label: "Cộng đồng", href: "/community", match: ["community"], icon: "community" },
  { label: "Dịch vụ tuyển dụng", href: "/for-recruiters", match: ["for-recruiters"], icon: "building" },
]

const managerHeaderNav = [
  { label: "Tìm việc", href: "/jobs", match: ["jobs", "job"], icon: "briefcase" },
  { label: "Cộng đồng", href: "/community", match: ["community"], icon: "community" },
  { label: "Kiểm duyệt tin", href: "/manager/jobs", match: ["manager/jobs"], icon: "clipboard-check" },
  { label: "Báo cáo vi phạm", href: "/manager/reports", match: ["manager/reports", "reports"], icon: "flag" },
]

function shortDisplayName(name: string): string {
  const cleaned = (name || "").replace(/\([^)]*\)/g, " ").replace(/\s+/g, " ").trim()
  const parts = cleaned.split(" ").filter(Boolean)
  return parts[parts.length - 1] || name
}

function AccountAvatar({ name, avatarUrl, size = "size-8" }: { name: string; avatarUrl?: string | null; size?: string }) {
  return (
    <SafeAvatar
      src={avatarUrl}
      alt={name}
      className={`${size} shrink-0 rounded-full object-cover`}
      fallback={
        <span className={`grid ${size} shrink-0 place-items-center rounded-full font-display text-xs font-bold ${avatarTone(name)}`}>
          {initials(name)}
        </span>
      }
    />
  )
}

export function Header({ route }: { route: string }) {
  const [open, setOpen] = useState(false)
  const [menu, setMenu] = useState(false)
  const menuRef = useRef<HTMLDivElement>(null)
  const { user, unreadNotificationCount } = useStore()
  const roleKey = user?.role ?? "seeker"
  const isAdmin = roleKey === "admin"
  const unread = unreadNotificationCount
  const activeNav = !user
    ? guestNav
    : roleKey === "recruiter"
      ? publicPortalNav
      : roleKey === "manager"
        ? managerHeaderNav
        : roleKey === "seeker"
          ? seekerNav
          : guestNav
  const headerNav = isAdmin ? adminHeaderNav : activeNav
  const consoleCta =
    roleKey === "admin" || roleKey === "manager" || roleKey === "recruiter"
      ? ROLE_CONSOLE_CTA[roleKey]
      : null
  const accountItems = user ? getAccountMenuItems(roleKey, unread) : []

  useEffect(() => {
    setMenu(false)
    setOpen(false)
  }, [user?.id])

  useEffect(() => {
    if (!menu) return
    function handlePointerDown(event: MouseEvent) {
      if (menuRef.current && !menuRef.current.contains(event.target as Node)) {
        setMenu(false)
      }
    }
    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === "Escape") {
        setMenu(false)
      }
    }
    document.addEventListener("mousedown", handlePointerDown)
    document.addEventListener("keydown", handleKeyDown)
    return () => {
      document.removeEventListener("mousedown", handlePointerDown)
      document.removeEventListener("keydown", handleKeyDown)
    }
  }, [menu])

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
            {consoleCta && (
              <a
                href={consoleCta.href}
                title={consoleCta.title}
                className="group inline-flex h-10 shrink-0 items-center gap-2 whitespace-nowrap rounded-full bg-gradient-to-r from-[#0d2149] to-brand px-4 text-xs font-bold text-white shadow-sm transition-all hover:shadow-md hover:brightness-110 active:scale-95"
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
                  {consoleCta.icon}
                </svg>
                <span>{consoleCta.label}</span>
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
            <NotificationDropdown notificationsUrl={isAdmin ? "/admin/notifications" : roleKey === "manager" ? "/manager/notifications" : "/notifications"} />
            <div ref={menuRef} className="relative">
              <button
                type="button"
                onClick={() => setMenu((prev) => !prev)}
                aria-expanded={menu}
                aria-haspopup="menu"
                aria-label="Menu tài khoản"
                className={`flex h-10 cursor-pointer items-center gap-2 rounded-full border bg-white pl-1 pr-3 text-sm font-semibold text-slate-800 shadow-2xs transition-all ${
                  menu
                    ? "border-brand ring-3 ring-brand/10"
                    : "border-slate-200 hover:border-slate-300 hover:bg-slate-50/70"
                }`}
              >
                <AccountAvatar name={user.name} avatarUrl={user.avatarUrl} />
                <span className="max-w-[140px] truncate">
                  {isAdmin ? "Quản trị viên" : shortDisplayName(user.name)}
                </span>
                <svg
                  viewBox="0 0 24 24"
                  className={`size-3.5 text-slate-400 transition-transform duration-150 ${menu ? "rotate-180 text-brand" : ""}`}
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2.2"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  aria-hidden="true"
                >
                  <path d="m6 9 6 6 6-6" />
                </svg>
              </button>
              {menu && (
                <div
                  role="menu"
                  className="absolute right-0 top-12 z-50 w-64 overflow-hidden rounded-2xl border border-slate-200/90 bg-white shadow-[0_20px_50px_-14px_rgba(15,23,42,0.2)] animate-in fade-in zoom-in-95 duration-100"
                >
                  <div className="flex items-center gap-2.5 border-b border-slate-100 bg-slate-50/80 px-3.5 py-3">
                    <AccountAvatar name={user.name} avatarUrl={user.avatarUrl} size="size-9" />
                    <div className="min-w-0 flex-1">
                      <p className="truncate text-[13px] font-bold text-slate-900">
                        {user.name}
                      </p>
                      <p className="truncate text-[11px] font-medium text-slate-500">
                        {user.email || ROLE_LABEL[roleKey] || "Thành viên"}
                      </p>
                    </div>
                  </div>
                  <div className="space-y-0.5 p-1.5">
                    {accountItems.map((item) => (
                      <a
                        key={item.href + item.label}
                        role="menuitem"
                        href={item.href}
                        onClick={() => setMenu(false)}
                        className="group flex items-center gap-2.5 rounded-xl px-2.5 py-2 text-[13px] font-medium text-slate-700 transition-colors hover:bg-slate-100/80 hover:text-slate-950"
                      >
                        <span className="text-slate-400 transition-colors group-hover:text-brand">
                          <AccountMenuIcon icon={item.icon} />
                        </span>
                        <span className="min-w-0 flex-1 truncate">{item.label}</span>
                        {typeof item.badge === "number" && item.badge > 0 && (
                          <span className="rounded-full bg-blue-50 px-2 py-0.5 text-[11px] font-bold text-brand ring-1 ring-blue-200/70">
                            {item.badge > 99 ? "99+" : item.badge}
                          </span>
                        )}
                      </a>
                    ))}
                  </div>
                  <div className="border-t border-slate-100 p-1.5">
                    <button
                      type="button"
                      role="menuitem"
                      onClick={() => {
                        setMenu(false)
                        actions.requestLogout("/home")
                      }}
                      className="flex w-full cursor-pointer items-center gap-2.5 rounded-xl px-2.5 py-2 text-left text-[13px] font-semibold text-rose-600 transition-colors hover:bg-rose-50 hover:text-rose-700"
                    >
                      <AccountMenuIcon icon="logout" />
                      <span>Đăng xuất</span>
                    </button>
                  </div>
                </div>
              )}
            </div>
          </div>
        ) : (
          <div className="ml-auto hidden items-center gap-2 md:flex">
            <a href="/login" className={`${btnBase} !px-5 !py-2 ${variants.ghost} ${route === "login" ? "!border-brand !text-brand" : ""}`}>
              Đăng nhập
            </a>
            <a href="/register" className={`${btnBase} !px-5 !py-2 ${variants.primary}`}>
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
                    { label: "Tổng quan", href: "/manager" },
                    { label: "Kiểm duyệt tin", href: "/manager/jobs" },
                    { label: "Báo cáo vi phạm", href: "/manager/reports" },
                    { label: `Thông báo${unread ? ` (${unread})` : ""}`, href: "/manager/notifications" },
                    { label: "Tài khoản", href: "/manager/account" },
                  ]
                : user.role === "admin"
                ? adminMobileLinks
                : user.role === "recruiter"
                ? [
                    { label: "Bảng điều khiển", href: "/r" },
                    { label: "Tin tuyển dụng", href: "/r/jobs" },
                    { label: "Gói đăng tin", href: "/r/packages" },
                    { label: `Thông báo${unread ? ` (${unread})` : ""}`, href: "/notifications" },
                    { label: "Tài khoản", href: "/r/account" },
                  ]
                : [
                    { label: "Hồ sơ của tôi", href: "/me" },
                    { label: "Tiêu chí tìm việc", href: "/preferences" },
                    { label: `Thông báo${unread ? ` (${unread})` : ""}`, href: "/notifications" },
                    { label: "Tài khoản", href: "/account" },
                  ]
              : [
                  { label: "Đăng nhập", href: "/login" },
                  { label: "Đăng ký", href: "/register" },
                ]),
          ].map((l) => (
            <a key={l.label} href={l.href} className="block py-2.5">
              {l.label}
            </a>
          ))}
          {user && (
            <button onClick={() => { actions.requestLogout("/home") }} className="block w-full border-t border-rule py-2.5 text-left font-semibold text-danger">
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
    { t: "Khám phá việc làm", l: [["Việc làm mới", "/jobs"], ["Việc làm theo quận", "/jobs"], ["Việc làm gia sư", "/jobs?q=gia+s%C6%B0"], ["Việc làm F&B", "/jobs?q=ph%E1%BB%A5c+v%E1%BB%A5"]] },
    { t: "Dành cho ứng viên & NTD", l: [["Hướng dẫn viết hồ sơ", "/info/cv"], ["Cộng đồng", "/community"], ["Giải pháp tuyển dụng", "/for-recruiters"], ["Đăng ký ứng viên", "/register?as=seeker"], ["Đăng ký tuyển dụng", "/register?as=recruiter"]] },
    { t: "Hỗ trợ & pháp lý", l: [["Trung tâm trợ giúp", "/info/help"], ["Điều khoản sử dụng", "/info/terms"], ["Chính sách bảo mật", "/info/privacy"], ["Khiếu nại & báo cáo", "/info/complaint"]] },
  ]
  const socials = [
    { label: "Facebook", color: "#1877F2", path: "M24 12.07C24 5.41 18.63 0 12 0S0 5.4 0 12.07C0 18.1 4.39 23.1 10.13 24v-8.44H7.08v-3.49h3.04V9.41c0-3.02 1.8-4.7 4.54-4.7 1.31 0 2.68.24 2.68.24v2.97h-1.5c-1.5 0-1.96.93-1.96 1.89v2.26h3.32l-.53 3.5h-2.8V24C19.62 23.1 24 18.1 24 12.07Z" },
    { label: "TikTok", color: "#111827", path: "M19.59 6.69a4.83 4.83 0 0 1-3.77-4.25V2h-3.45v13.67a2.89 2.89 0 0 1-5.2 1.74 2.89 2.89 0 0 1 2.31-4.64c.3 0 .58.04.86.12V9.4a6.34 6.34 0 0 0-1-.08A6.34 6.34 0 0 0 3 15.66a6.34 6.34 0 0 0 10.86 4.43A6.3 6.3 0 0 0 15.82 15.66V8.69a8.16 8.16 0 0 0 4.77 1.52V6.77a4.85 4.85 0 0 1-1-.08Z" },
    { label: "YouTube", color: "#FF0000", path: "M23.5 6.19a3.02 3.02 0 0 0-2.12-2.14C19.5 3.55 12 3.55 12 3.55s-7.5 0-9.38.5A3.02 3.02 0 0 0 .5 6.19C0 8.08 0 12 0 12s0 3.92.5 5.81a3.02 3.02 0 0 0 2.12 2.14c1.88.5 9.38.5 9.38.5s7.5 0 9.38-.5a3.02 3.02 0 0 0 2.12-2.14C24 15.92 24 12 24 12s0-3.92-.5-5.81ZM9.55 15.57V8.43L15.82 12l-6.27 3.57Z" },
    { label: "Discord", color: "#5865F2", path: "M20.32 4.37a19.8 19.8 0 0 0-4.89-1.52.07.07 0 0 0-.08.04c-.21.38-.44.87-.61 1.25a18.27 18.27 0 0 0-5.49 0 12.64 12.64 0 0 0-.62-1.25.08.08 0 0 0-.08-.04 19.74 19.74 0 0 0-4.88 1.52.07.07 0 0 0-.04.03C.53 9.05-.32 13.58.1 18.06a.08.08 0 0 0 .03.06 19.9 19.9 0 0 0 5.99 3.03.08.08 0 0 0 .08-.03c.46-.63.87-1.3 1.23-1.99a.08.08 0 0 0-.04-.11 13.1 13.1 0 0 1-1.87-.89.08.08 0 0 1-.01-.13l.37-.29a.07.07 0 0 1 .08-.01c3.93 1.79 8.18 1.79 12.06 0a.07.07 0 0 1 .08.01l.37.29a.08.08 0 0 1-.01.13c-.6.35-1.22.65-1.87.89a.08.08 0 0 0-.04.11c.36.7.78 1.36 1.23 1.99a.08.08 0 0 0 .08.03 19.84 19.84 0 0 0 6-3.03.08.08 0 0 0 .03-.06c.5-5.18-.84-9.67-3.55-13.66a.06.06 0 0 0-.03-.03ZM8.02 15.33c-1.18 0-2.16-1.08-2.16-2.42 0-1.33.96-2.42 2.16-2.42 1.21 0 2.18 1.1 2.16 2.42 0 1.34-.96 2.42-2.16 2.42Zm7.97 0c-1.18 0-2.15-1.08-2.15-2.42 0-1.33.95-2.42 2.15-2.42 1.21 0 2.18 1.1 2.16 2.42 0 1.34-.95 2.42-2.16 2.42Z" },
  ]
  return (
    <footer className="mt-auto bg-navy text-white/80">
      <div className="mx-auto grid max-w-6xl gap-10 px-5 py-12 md:grid-cols-[1.3fr_1fr_1fr_1fr_1fr]">
        <div>
          <Logo light />
          <p className="mt-3 max-w-[230px] text-sm leading-relaxed text-white/80">Nền tảng kết nối việc làm part-time dành cho sinh viên.</p>
          <p className="mt-4 text-[13px] leading-6 text-white/85">
            <a href="mailto:hotro@campusjob.vn" className="hover:text-sun">hotro@campusjob.vn</a>
            <br />
            Hotline 1900 6820 (8:00 – 18:00)
          </p>
        </div>
        {cols.map((c) => (
          <div key={c.t}>
            <h4 className="mb-3.5 text-sm font-bold text-white">{c.t}</h4>
            <ul className="space-y-2 text-[13px]">
              {c.l.map(([x, h]) => (
                <li key={x}>
                  <a href={h} className="text-white/80 transition-colors hover:text-sun">
                    {x}
                  </a>
                </li>
              ))}
            </ul>
          </div>
        ))}
        <div>
          <h4 className="mb-3.5 text-sm font-bold text-white">Kết nối với chúng tôi</h4>
          <div className="flex items-center gap-3">
            {socials.map((s) => (
              <span
                key={s.label}
                title={s.label}
                aria-label={s.label}
                className="grid size-9 place-items-center rounded-full bg-white shadow-xs transition-transform hover:-translate-y-0.5"
              >
                <svg viewBox="0 0 24 24" className="size-[18px]" fill={s.color} aria-hidden="true">
                  <path d={s.path} />
                </svg>
              </span>
            ))}
          </div>
        </div>
      </div>
      <div className="border-t border-white/15">
        <div className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-2 px-5 py-4 text-xs text-white/65">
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
