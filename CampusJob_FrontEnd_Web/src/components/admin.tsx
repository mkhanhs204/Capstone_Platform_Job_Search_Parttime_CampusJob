import type { ReactNode } from "react"
import { initials } from "./seeker"
import type { AcctStatus, SysUser } from "../store"
import { useStore } from "../store"

export const adminNav = [
  { key: "dash", label: "Tổng quan", href: "#/a" },
  { key: "users", label: "Người dùng", href: "#/a/users" },
  { key: "moderation", label: "Quy tắc kiểm duyệt", href: "#/a/moderation" },
  { key: "reports", label: "Báo cáo hệ thống", href: "#/a/reports" },
  { key: "logs", label: "Nhật ký hệ thống", href: "#/a/logs" },
  { key: "backups", label: "Sao lưu & khôi phục", href: "#/a/backups" },
  { key: "account", label: "Tài khoản", href: "#/a/account" },
]

export const statusLabel: Record<AcctStatus, [string, string]> = {
  ACTIVE: ["Hoạt động", "bg-mint text-[#12793a]"],
  PENDING_VERIFICATION: ["Chờ xác minh", "bg-butter text-[#8a6a00]"],
  SUSPENDED: ["Tạm khóa", "bg-peach text-[#a24b00]"],
  BLOCKED: ["Đã chặn", "bg-pink text-[#b4235a]"],
  DEACTIVATED: ["Ngừng hoạt động", "bg-mist text-ink-soft"],
}
export const roleLabel: Record<SysUser["role"], string> = { JOBSEEKER: "Sinh viên", RECRUITER: "Nhà tuyển dụng", MANAGER: "Quản lý" }

export function AdminShell({ active, title, intro, children, action }: { active: string; title: string; intro?: string; children: ReactNode; action?: ReactNode }) {
  const { user } = useStore()
  if (!user) return null
  return (
    <div className="wash flex-1">
      <div className="mx-auto grid max-w-6xl gap-8 px-5 py-10 lg:grid-cols-[260px_1fr] lg:py-14">
        <aside className="lg:sticky lg:top-24 lg:h-fit">
          <div className="rounded-[28px] bg-white p-5 shadow-[0_20px_50px_-30px_rgba(29,78,216,.45)]">
            <div className="flex items-center gap-3">
              <span className="grid size-12 place-items-center rounded-2xl bg-navy font-display text-lg font-bold text-sun">{initials(user.name)}</span>
              <div className="min-w-0">
                <p className="truncate font-display font-semibold">{user.name}</p>
                <p className="text-xs text-ink-soft">System Admin</p>
              </div>
            </div>
            <nav className="-mx-1 mt-5 flex gap-1 overflow-x-auto pb-1 lg:mx-0 lg:flex-col lg:overflow-visible lg:pb-0" aria-label="Chức năng quản trị">
              {adminNav.map((n) => (
                <a key={n.key} href={n.href} aria-current={active === n.key ? "page" : undefined} className={`shrink-0 whitespace-nowrap rounded-2xl px-4 py-2.5 text-sm font-medium transition-colors ${active === n.key ? "bg-brand text-white" : "text-ink-soft hover:bg-mist hover:text-navy"}`}>{n.label}</a>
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
