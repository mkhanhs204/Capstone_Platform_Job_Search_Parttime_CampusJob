import { useEffect, useState, type ReactNode } from "react"
import { useStore } from "../store"
import { extractNameInitials } from "../utils/nameInitials"
import { useBodyScrollLock } from "../utils/useBodyScrollLock"

export function SafeAvatar({
  src,
  alt,
  className,
  fallback,
}: {
  src?: string | null
  alt: string
  className: string
  fallback: ReactNode
}) {
  const [failed, setFailed] = useState(false)

  useEffect(() => {
    setFailed(false)
  }, [src])

  if (!src || failed) return <>{fallback}</>

  return (
    <img
      src={src}
      alt={alt}
      referrerPolicy="no-referrer"
      onError={() => setFailed(true)}
      className={className}
    />
  )
}

export const seekerNav = [
  { key: "me", label: "Hồ sơ của tôi", href: "#/me", hint: "Giới thiệu, kỹ năng, CV" },
  { key: "schedule", label: "Lịch cá nhân", href: "#/schedule", hint: "Khung giờ làm việc" },
  { key: "applications", label: "Việc của tôi", href: "#/applications", hint: "Theo dõi trạng thái" },
  { key: "preferences", label: "Tiêu chí tìm việc", href: "#/preferences", hint: "Ngành, khu vực, lương" },
  { key: "notifications", label: "Thông báo", href: "#/notifications", hint: "Cập nhật mới" },
  { key: "account", label: "Tài khoản", href: "#/account", hint: "Thông tin & mật khẩu" },
]

export const initials = (name: string) =>
  extractNameInitials(name, { position: "last", fallback: "" })

const AVATAR_TONES = [
  "bg-[#DBEAFE] text-[#1D4ED8]",
  "bg-[#E0E7FF] text-[#3730A3]",
  "bg-[#CCFBF1] text-[#0F766E]",
  "bg-[#EDE9FE] text-[#5B21B6]",
  "bg-[#FCE7F3] text-[#9D174D]",
]

export const avatarTone = (name?: string) => {
  const normalized = (name || "").trim().toLowerCase()
  if (!normalized || normalized.includes("admin") || normalized.includes("quản trị")) {
    return "bg-[#DBEAFE] text-[#1D4ED8]"
  }
  let hash = 0
  for (let i = 0; i < normalized.length; i++) {
    hash = (hash * 31 + normalized.charCodeAt(i)) >>> 0
  }
  return AVATAR_TONES[hash % AVATAR_TONES.length]
}

export function SeekerNavIcon({ navKey }: { navKey: string }) {
  switch (navKey) {
    case "me":
      return (
        <svg viewBox="0 0 24 24" className="size-4.5 shrink-0" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2" />
          <circle cx="12" cy="7" r="4" />
        </svg>
      )
    case "schedule":
      return (
        <svg viewBox="0 0 24 24" className="size-4.5 shrink-0" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <rect x="3" y="4" width="18" height="18" rx="2" ry="2" />
          <line x1="16" y1="2" x2="16" y2="6" />
          <line x1="8" y1="2" x2="8" y2="6" />
          <line x1="3" y1="10" x2="21" y2="10" />
        </svg>
      )
    case "applications":
      return (
        <svg viewBox="0 0 24 24" className="size-4.5 shrink-0" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <rect x="2" y="7" width="20" height="14" rx="2" ry="2" />
          <path d="M16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16" />
        </svg>
      )
    case "preferences":
      return (
        <svg viewBox="0 0 24 24" className="size-4.5 shrink-0" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <line x1="4" y1="21" x2="4" y2="14" />
          <line x1="4" y1="10" x2="4" y2="3" />
          <line x1="12" y1="21" x2="12" y2="12" />
          <line x1="12" y1="8" x2="12" y2="3" />
          <line x1="20" y1="21" x2="20" y2="16" />
          <line x1="20" y1="12" x2="20" y2="3" />
          <line x1="1" y1="14" x2="7" y2="14" />
          <line x1="9" y1="8" x2="15" y2="8" />
          <line x1="17" y1="16" x2="23" y2="16" />
        </svg>
      )
    case "notifications":
      return (
        <svg viewBox="0 0 24 24" className="size-4.5 shrink-0" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <path d="M18 8A6 6 0 0 0 6 8c0 7-3 9-3 9h18s-3-2-3-9" />
          <path d="M13.73 21a2 2 0 0 1-3.46 0" />
        </svg>
      )
    default:
      return (
        <svg viewBox="0 0 24 24" className="size-4.5 shrink-0" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <circle cx="12" cy="12" r="3" />
          <path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 0 1 0 2.83 2 2 0 0 1-2.83 0l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 0 1-2 2 2 2 0 0 1-2-2v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 0 1-2.83 0 2 2 0 0 1 0-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 0 1-2-2 2 2 0 0 1 2-2h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 0 1 0-2.83 2 2 0 0 1 2.83 0l.06.06a1.65 1.65 0 0 0 1.82.33H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 0 1 2-2 2 2 0 0 1 2 2v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 0 1 2.83 0 2 2 0 0 1 0 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82V9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 0 1 2 2 2 2 0 0 1-2 2h-.09a1.65 1.65 0 0 0-1.51 1z" />
        </svg>
      )
  }
}

export function SeekerShell({ active, title, intro, children, action }: { active: string; title: string; intro?: string; children: ReactNode; action?: ReactNode }) {
  const { user, unreadNotificationCount } = useStore()
  const unread = unreadNotificationCount
  if (!user) return null
  return (
    <div className="wash flex-1">
      <div className="mx-auto grid min-w-0 max-w-7xl 2xl:max-w-[1400px] grid-cols-[minmax(0,1fr)] gap-8 px-5 py-8 lg:grid-cols-[264px_minmax(0,1fr)] lg:py-11">
        <aside className="min-w-0 lg:sticky lg:top-24 lg:h-fit">
          <div className="rounded-[28px] border border-rule/60 bg-white p-5 shadow-[0_20px_50px_-30px_rgba(29,78,216,.38)]">
            <div className="flex items-center gap-3.5 border-b border-rule/70 pb-4">
              <SafeAvatar
                src={user.avatarUrl}
                alt={user.name}
                className="size-12 shrink-0 rounded-2xl border border-rule object-cover shadow-xs"
                fallback={
                  <span className="grid size-12 shrink-0 place-items-center rounded-2xl bg-sun font-display text-lg font-bold text-navy">{initials(user.name)}</span>
                }
              />
              <div className="min-w-0 flex-1">
                <p className="truncate font-display text-[15px] font-bold text-navy">{user.name}</p>
              </div>
            </div>
            <nav className="-mx-1 mt-4 flex gap-1 overflow-x-auto pb-1 lg:mx-0 lg:flex-col lg:overflow-visible lg:pb-0" aria-label="Chức năng người tìm việc">
              {seekerNav.map((n) => {
                const isActive = active === n.key
                return (
                  <a
                    key={n.key}
                    href={n.href}
                    aria-current={isActive ? "page" : undefined}
                    className={`flex shrink-0 items-center justify-between gap-3 whitespace-nowrap rounded-2xl px-3.5 py-2.5 text-sm font-medium transition-colors duration-100 ${
                      isActive
                        ? "bg-brand text-white font-semibold shadow-[0_10px_25px_-8px_rgba(37,99,235,0.55)]"
                        : "text-ink-soft hover:bg-mist hover:text-navy"
                    }`}
                  >
                    <span className="flex items-center gap-2.5">
                      <SeekerNavIcon navKey={n.key} />
                      <span>{n.label}</span>
                    </span>
                    {n.key === "notifications" && unread > 0 && (
                      <span className="rounded-full bg-sun px-2 py-0.5 text-[11px] font-bold text-navy">{unread}</span>
                    )}
                  </a>
                )
              })}
            </nav>
          </div>
        </aside>

        <main className="min-w-0">
          <div className="mb-6 flex flex-wrap items-end justify-between gap-4">
            <div>
              <h1 className="font-display text-2xl font-extrabold tracking-tight text-navy sm:text-3xl">{title}</h1>
              {intro && <p className="mt-1 max-w-2xl text-sm text-ink-soft">{intro}</p>}
            </div>
            {action}
          </div>
          {children}
        </main>
      </div>
    </div>
  )
}

export function Card({ title, aside, action, children, className = "" }: { title?: string; aside?: ReactNode; action?: ReactNode; children: ReactNode; className?: string }) {
  const headerRight = aside ?? action
  return (
    <section className={`rounded-[28px] border border-white bg-white p-6 shadow-[0_20px_50px_-34px_rgba(29,78,216,.5)] ${className}`}>
      {(title || headerRight) && (
        <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
          {title && <h2 className="font-display text-lg font-bold text-navy">{title}</h2>}
          {headerRight}
        </div>
      )}
      {children}
    </section>
  )
}

export function Toggle({ on, onChange, label }: { on: boolean; onChange: (v: boolean) => void; label: string }) {
  return (
    <button type="button" role="switch" aria-checked={on} aria-label={label} onClick={() => onChange(!on)} className={`relative h-6 w-11 shrink-0 rounded-full transition-colors cursor-pointer ${on ? "bg-[#2563EB]" : "bg-[#CBD5E1]"}`}>
      <span className={`absolute top-0.5 size-5 rounded-full bg-white shadow-xs transition-all ${on ? "left-5.5" : "left-0.5"}`} />
    </button>
  )
}

export function Chip({ on, onClick, children }: { on: boolean; onClick: () => void; children: ReactNode }) {
  return (
    <button type="button" aria-pressed={on} onClick={onClick} className={`rounded-full border-2 px-4 py-1.5 text-sm font-medium transition-colors ${on ? "border-brand bg-brand text-white" : "border-rule bg-white text-ink-soft hover:border-brand hover:text-brand"}`}>
      {children}
    </button>
  )
}

export function Modal({
  title,
  onClose,
  children,
  className = "max-w-lg",
}: {
  title: string
  onClose: () => void
  children: ReactNode
  className?: string
}) {
  useBodyScrollLock(true)
  useEffect(() => {
    const k = (e: KeyboardEvent) => e.key === "Escape" && onClose()
    window.addEventListener("keydown", k)
    return () => window.removeEventListener("keydown", k)
  }, [onClose])
  return (
    <div className="fixed inset-0 z-50 grid place-items-center overscroll-contain bg-navy/50 p-4 backdrop-blur-sm" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <div role="dialog" aria-modal="true" aria-label={title} className={`custom-scrollbar overscroll-contain max-h-[90vh] w-full ${className} overflow-y-auto rounded-[28px] bg-white p-7 shadow-2xl`}>
        <div className="mb-5 flex items-start justify-between gap-4">
          <h2 className="font-display text-2xl font-bold text-navy">{title}</h2>
          <button
            type="button"
            onClick={onClose}
            aria-label="Đóng"
            className="grid size-8 shrink-0 place-items-center rounded-full text-ink-soft transition-colors hover:bg-mist hover:text-navy cursor-pointer"
          >
            <svg viewBox="0 0 20 20" className="size-5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <path d="M5 5l10 10M15 5L5 15" />
            </svg>
          </button>
        </div>
        {children}
      </div>
    </div>
  )
}

export const areaCls =
  "w-full rounded-xl border-2 border-rule bg-snow px-4 py-3 text-[15px] text-ink transition-colors placeholder:text-ink-soft/55 focus:border-brand focus:bg-white focus:outline-none"

export function Empty({ title, text, href, cta }: { title: string; text: string; href: string; cta: string }) {
  return (
    <div className="rounded-[28px] border-2 border-dashed border-rule bg-white/70 p-10 text-center">
      <p className="font-display text-xl font-bold text-navy">{title}</p>
      <p className="mx-auto mt-2 max-w-sm text-sm text-ink-soft">{text}</p>
      <a href={href} className="mt-5 inline-block text-sm font-semibold text-brand underline underline-offset-4">{cta}</a>
    </div>
  )
}
