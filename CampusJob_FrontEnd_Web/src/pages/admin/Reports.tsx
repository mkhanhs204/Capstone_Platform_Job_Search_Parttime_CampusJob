import { AdminShell, roleLabel, statusLabel } from "../../components/admin"
import { Card } from "../../components/seeker"
import { useStore, type AcctStatus, type SysUser } from "../../store"

function Bars({ rows }: { rows: [string, number][] }) {
  const max = Math.max(1, ...rows.map((r) => r[1]))
  return (
    <ul className="space-y-3">
      {rows.map(([l, v]) => (
        <li key={l} className="grid grid-cols-[130px_1fr_28px] items-center gap-3 text-sm">
          <span className="truncate text-ink-soft">{l}</span>
          <span className="h-3 rounded-full bg-mist"><span className="block h-3 rounded-full bg-brand" style={{ width: `${(v / max) * 100}%` }} /></span>
          <span className="text-right font-semibold">{v}</span>
        </li>
      ))}
    </ul>
  )
}

export default function Reports() {
  const { admin: a } = useStore()
  const roles = (Object.keys(roleLabel) as SysUser["role"][]).map((r) => [roleLabel[r], a.users.filter((u) => u.role === r).length] as [string, number])
  const sts = (Object.keys(statusLabel) as AcctStatus[]).map((s) => [statusLabel[s][0], a.users.filter((u) => u.status === s).length] as [string, number])
  const types = ["USER", "ADMIN", "LOGIN", "DATA", "ERROR"] as const
  const tl = { USER: "Người dùng", ADMIN: "Quản trị", LOGIN: "Đăng nhập", DATA: "Dữ liệu", ERROR: "Lỗi" }
  const errors = a.logs.filter((l) => l.type === "ERROR")
  return (
    <AdminShell active="reports" title="Báo cáo hệ thống" intro="Số liệu tổng hợp từ tài khoản và nhật ký hiện có.">
      <div className="grid gap-6 lg:grid-cols-2">
        <Card title="Tài khoản theo vai trò"><Bars rows={roles} /></Card>
        <Card title="Tài khoản theo trạng thái"><Bars rows={sts} /></Card>
        <Card title="Hoạt động theo loại sự kiện"><Bars rows={types.map((t) => [tl[t], a.logs.filter((l) => l.type === t).length])} /></Card>
        <Card title="Sự cố gần đây">
          {errors.length ? <ul className="space-y-3 text-sm">{errors.map((e) => <li key={e.id}><p className="font-semibold">{e.event}</p><p className="text-xs text-ink-soft">{e.at}</p><p className="mt-1 text-ink-soft">{e.detail}</p></li>)}</ul> : <p className="text-sm text-ink-soft">Không có sự cố được ghi nhận.</p>}
        </Card>
      </div>
    </AdminShell>
  )
}
