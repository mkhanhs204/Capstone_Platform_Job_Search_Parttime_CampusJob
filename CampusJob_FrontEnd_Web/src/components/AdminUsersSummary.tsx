import { Card } from "./seeker"
import { DataState, number, useAdminQuery } from "./adminData"
import { loadUserSummary } from "../pages/admin/userSummary"

export default function AdminUsersSummary({ revision }: { revision: number }) {
  const query = useAdminQuery(signal => loadUserSummary(signal), [revision])
  const data = query.data
  const ratio = (value: number, total: number) =>
    (total ? value * 100 / total : 0).toLocaleString("vi-VN", { maximumFractionDigits: 1 }) + "%"
  const cards = [
    { label: "Hoạt động", value: data?.active,
      hint: data ? `${ratio(data.active, data.managedTotal)} tài khoản được quản lý` : "Đang tải thống kê…" },
    { label: "Đã khóa", value: data?.locked, hint: "Tài khoản tạm khóa hoặc bị chặn" },
    { label: "Chờ xác minh", value: data?.pending, hint: "Đang chờ xác minh email" },
    { label: "Admin & Manager", value: data?.privileged,
      hint: data ? `${ratio(data.privileged, data.systemTotal)} tài khoản hệ thống` : "Đang tải thống kê…" },
  ]
  return <>
    <div className="mb-6 grid gap-4 sm:grid-cols-2 xl:grid-cols-4" aria-label="Thống kê tài khoản" aria-busy={query.loading}>
      {cards.map(card => <Card key={card.label} className="min-w-0">
        <h2 className="text-sm font-semibold text-navy">{card.label}</h2>
        <p className="mt-3 font-display text-3xl font-extrabold text-navy">{card.value === undefined ? "—" : number(card.value)}</p>
        <p className="mt-2 text-xs text-ink-soft">{card.hint}</p>
      </Card>)}
    </div>
    <DataState loading={false} error={query.error} retry={query.reload} />
  </>
}
