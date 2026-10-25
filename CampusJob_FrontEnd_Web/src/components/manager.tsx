import { useState, type ReactNode } from "react"
import { initials, Modal, areaCls } from "./seeker"
import { Button } from "./ui"
import { useStore } from "../store"

export const managerNav = [
  { key: "dash", label: "Tổng quan", href: "#/m" },
  { key: "jobs", label: "Kiểm duyệt tin", href: "#/m/jobs" },
  { key: "analytics", label: "Phân tích", href: "#/m/analytics" },
  { key: "reports", label: "Báo cáo vi phạm", href: "#/m/reports" },
  { key: "community", label: "Cộng đồng", href: "#/m/community" },
  { key: "users", label: "Giám sát người dùng", href: "#/m/users" },
  { key: "packages", label: "Gói đăng tin", href: "#/m/packages" },
  { key: "tx", label: "Giao dịch", href: "#/m/tx" },
  { key: "reviews", label: "Đánh giá", href: "#/m/reviews" },
  { key: "history", label: "Lịch sử xử lý", href: "#/m/history" },
  { key: "account", label: "Tài khoản", href: "#/m/account" },
]

export function ManagerShell({ active, title, intro, children, action }: { active: string; title: string; intro?: string; children: ReactNode; action?: ReactNode }) {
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
                <p className="text-xs text-ink-soft">Manager</p>
              </div>
            </div>
            <nav className="-mx-1 mt-5 flex gap-1 overflow-x-auto pb-1 lg:mx-0 lg:flex-col lg:overflow-visible lg:pb-0" aria-label="Chức năng quản lý">
              {managerNav.map((n) => (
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

export function ReasonModal({ title, label = "Lý do", required = true, confirm = "Xác nhận", danger, onClose, onSubmit, children }: { title: string; label?: string; required?: boolean; confirm?: string; danger?: boolean; onClose: () => void; onSubmit: (reason: string) => void; children?: ReactNode }) {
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
      <label className="mt-3 block"><span className="mb-1.5 block text-sm font-semibold">{label}{required ? " *" : ""}</span><textarea rows={3} value={v} onChange={(e) => setV(e.target.value)} className={areaCls} /></label>
      {err && <p role="alert" className="mt-2 text-xs text-danger">{err}</p>}
      <div className="mt-5 flex justify-end gap-3"><Button variant="ghost" onClick={onClose}>Hủy</Button><Button className={danger ? "!bg-danger" : ""} onClick={go}>{confirm}</Button></div>
    </Modal>
  )
}
