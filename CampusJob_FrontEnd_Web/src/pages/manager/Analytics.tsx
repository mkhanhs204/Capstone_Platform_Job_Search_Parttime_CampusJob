import { ManagerShell } from "../../components/manager"
import { Card } from "../../components/seeker"
import { useStore } from "../../store"

function Bars({ rows }: { rows: [string, number][] }) {
  const max = Math.max(1, ...rows.map((r) => r[1]))
  return (
    <ul className="space-y-3">
      {rows.map(([l, v]) => (
        <li key={l} className="grid grid-cols-[130px_1fr_auto] items-center gap-3 text-sm">
          <span className="text-ink-soft">{l}</span>
          <span className="h-3 rounded-full bg-mist"><span className="block h-3 rounded-full bg-brand" style={{ width: `${(v / max) * 100}%` }} /></span>
          <b>{v}</b>
        </li>
      ))}
    </ul>
  )
}

export default function Analytics() {
  const { manager: m, recruiter: r, admin: a } = useStore()
  const jobs = [...r.postings.filter((p) => p.status !== "DRAFT").map((p) => p.mod), ...m.jobs.map((j) => j.mod)]
  const count = <T,>(xs: T[], k: T) => xs.filter((x) => x === k).length
  const tx = [...r.purchases, ...m.tx]
  const month = (d: string) => d.split("/").slice(1).join("/")
  const rev = new Map<string, number>()
  tx.filter((t) => t.status === "PAID").forEach((t) => rev.set(month(t.at), (rev.get(month(t.at)) ?? 0) + t.price))
  const users = a.users.filter((u) => u.role !== "MANAGER")
  return (
    <ManagerShell active="analytics" title="Phân tích vận hành" intro="Số liệu tổng hợp từ tin tuyển dụng, báo cáo, người dùng và giao dịch hiện có.">
      <div className="grid gap-6 lg:grid-cols-2">
        <Card title="Tin tuyển dụng theo trạng thái duyệt"><Bars rows={[["Chờ duyệt", count(jobs, "PENDING")], ["Đã duyệt", count(jobs, "APPROVED")], ["Cần chỉnh sửa", count(jobs, "CHANGES_REQUESTED")], ["Từ chối", count(jobs, "REJECTED")]]} /></Card>
        <Card title="Báo cáo vi phạm theo đối tượng"><Bars rows={(["USER", "JOB", "POST", "COMMENT", "REVIEW"] as const).map((k) => [{ USER: "Người dùng", JOB: "Tin tuyển dụng", POST: "Bài viết", COMMENT: "Bình luận", REVIEW: "Đánh giá" }[k], m.reports.filter((x) => x.type === k).length])} /></Card>
        <Card title="Tài khoản theo trạng thái"><Bars rows={[["Hoạt động", users.filter((u) => u.status === "ACTIVE").length], ["Chờ xác minh", users.filter((u) => u.status === "PENDING_VERIFICATION").length], ["Tạm khóa", users.filter((u) => u.status === "SUSPENDED").length], ["Đã chặn", users.filter((u) => u.status === "BLOCKED").length]]} /></Card>
        <Card title="Doanh thu gói theo tháng (nghìn đồng)"><Bars rows={[...rev].map(([k, v]) => [k, Math.round(v / 1000)])} /></Card>
        <Card title="Giao dịch theo trạng thái"><Bars rows={[["Thành công", count(tx.map((t) => t.status), "PAID")], ["Đang xử lý", count(tx.map((t) => t.status), "PENDING")], ["Thất bại", count(tx.map((t) => t.status), "FAILED")], ["Đã hủy", count(tx.map((t) => t.status), "CANCELLED")]]} /></Card>
        <Card title="Phân bố điểm đánh giá"><Bars rows={[5, 4, 3, 2, 1].map((n) => [`${n} sao`, m.reviews.filter((x) => x.rating === n).length])} /></Card>
      </div>
    </ManagerShell>
  )
}
