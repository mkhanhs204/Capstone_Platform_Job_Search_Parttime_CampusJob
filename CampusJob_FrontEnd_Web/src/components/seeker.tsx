import { useEffect, type ReactNode } from "react"
import { useStore } from "../store"

export const seekerNav = [
  { key: "me", label: "Hồ sơ của tôi", href: "#/me", hint: "Giới thiệu, kỹ năng, CV" },
  { key: "schedule", label: "Lịch cá nhân", href: "#/schedule", hint: "Khung giờ làm việc" },
  { key: "applications", label: "Việc của tôi", href: "#/applications", hint: "Theo dõi trạng thái" },
  { key: "preferences", label: "Tiêu chí tìm việc", href: "#/preferences", hint: "Ngành, khu vực, lương" },
  { key: "notifications", label: "Thông báo", href: "#/notifications", hint: "Cập nhật mới" },
  { key: "account", label: "Tài khoản", href: "#/account", hint: "Thông tin & mật khẩu" },
]

export const initials = (name: string) => name.split(" ").filter(Boolean).slice(-2).map((w) => w[0]).join("").toUpperCase()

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

export function SeekerShell({ active, title, intro, children, action }: { active: string; title: string; intro?: string; children: ReactNode; action?: ReactNode }) {
  const { user, unreadNotificationCount } = useStore()
  const unread = unreadNotificationCount
  if (!user) return null
  return (
    <div className="wash flex-1">
      <div className="mx-auto grid min-w-0 max-w-6xl grid-cols-[minmax(0,1fr)] gap-8 px-5 py-10 lg:grid-cols-[260px_minmax(0,1fr)] lg:py-14">
        <aside className="min-w-0 lg:sticky lg:top-24 lg:h-fit">
          <div className="rounded-[28px] bg-white p-5 shadow-[0_20px_50px_-30px_rgba(29,78,216,.45)]">
            <div className="flex items-center gap-3">
              {user.avatarUrl ? (
                <img src={user.avatarUrl} alt={user.name} className="size-12 rounded-2xl object-cover shadow-xs" />
              ) : (
                <span className="grid size-12 place-items-center rounded-2xl bg-sun font-display text-lg font-bold text-navy">{initials(user.name)}</span>
              )}
              <div className="min-w-0">
                <p className="truncate font-display font-semibold">{user.name}</p>
                <p className="truncate text-xs text-ink-soft">{user.school ? "Sinh viên · " + user.school : "Sinh viên tìm việc"}</p>
              </div>
            </div>
            <nav className="-mx-1 mt-5 flex gap-1 overflow-x-auto pb-1 lg:mx-0 lg:flex-col lg:overflow-visible lg:pb-0" aria-label="Chức năng người tìm việc">
              {seekerNav.map((n) => (
                <a
                  key={n.key}
                  href={n.href}
                  aria-current={active === n.key ? "page" : undefined}
                  className={`flex shrink-0 items-center justify-between gap-3 whitespace-nowrap rounded-2xl px-4 py-2.5 text-sm font-medium transition-colors ${active === n.key ? "bg-brand text-white" : "text-ink-soft hover:bg-mist hover:text-navy"}`}
                >
                  {n.label}
                  {n.key === "notifications" && unread > 0 && <span className="rounded-full bg-sun px-2 py-0.5 text-[11px] font-bold text-navy">{unread}</span>}
                </a>
              ))}
            </nav>
          </div>
        </aside>

        <main className="min-w-0">
          <div className="mb-7 flex flex-wrap items-end justify-between gap-4">
            <div>
              <h1 className="font-display text-3xl font-extrabold tracking-tight text-navy sm:text-4xl">{title}</h1>
              {intro && <p className="mt-2 max-w-xl text-ink-soft">{intro}</p>}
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
        <div className="mb-4 flex items-center justify-between gap-3">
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
  useEffect(() => {
    const k = (e: KeyboardEvent) => e.key === "Escape" && onClose()
    window.addEventListener("keydown", k)
    return () => window.removeEventListener("keydown", k)
  }, [onClose])
  return (
    <div className="fixed inset-0 z-50 grid place-items-center bg-navy/50 p-4 backdrop-blur-sm" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <div role="dialog" aria-modal="true" aria-label={title} className={`max-h-[90vh] w-full ${className} overflow-y-auto rounded-[28px] bg-white p-7 shadow-2xl`}>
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
