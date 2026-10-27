import { ManagerShell } from "../../components/manager"
import { Card } from "../../components/seeker"
import { useStore } from "../../store"

const tiles = [
  ["Kiểm duyệt tin", "Phê duyệt, từ chối hoặc yêu cầu chỉnh sửa tin tuyển dụng.", "#/m/jobs", "bg-sky"],
  ["Báo cáo vi phạm", "Xem xét và kết luận các báo cáo từ người dùng.", "#/m/reports", "bg-pink"],
  ["Cộng đồng", "Ẩn bài viết và bình luận vi phạm.", "#/m/community", "bg-lilac"],
  ["Giám sát người dùng", "Chặn hoặc bỏ chặn tài khoản.", "#/m/users", "bg-butter"],
  ["Gói đăng tin", "Quản lý các gói dịch vụ cho nhà tuyển dụng.", "#/m/packages", "bg-mint"],
  ["Giao dịch & đánh giá", "Theo dõi thanh toán và nhận xét.", "#/m/tx", "bg-peach"],
]

export default function MDash() {
  const { manager: m, recruiter: r, admin: a } = useStore()
  const pendingJobs = r.postings.filter((p) => p.status !== "DRAFT" && p.mod === "PENDING").length + m.jobs.filter((j) => j.mod === "PENDING").length
  const paid = [...r.purchases, ...m.tx].filter((t) => t.status === "PAID")
  const stats = [
    ["Tin chờ duyệt", pendingJobs],
    ["Báo cáo chờ xử lý", m.reports.filter((x) => x.status === "PENDING").length],
    ["Nội dung chờ kiểm duyệt", m.community.filter((c) => c.vis === "PENDING_REVIEW").length],
    ["Tài khoản bị chặn", a.users.filter((u) => u.status === "BLOCKED").length],
  ] as const
  const rev = paid.reduce((s, t) => s + t.price, 0)
  const tot = a.users.filter((u) => u.role !== "MANAGER")
  return (
    <ManagerShell active="dash" title="Tổng quan vận hành" intro="Các hàng đợi cần xử lý và số liệu vận hành hiện tại.">
      <div className="grid grid-cols-2 gap-4 lg:grid-cols-4">
        {stats.map(([l, v], i) => <div key={l} className={`rounded-[28px] p-5 ${["bg-sky text-brand", "bg-pink text-[#b4235a]", "bg-lilac text-[#5b34c9]", "bg-butter text-[#8a6a00]"][i]}`}><p className="font-display text-4xl font-extrabold">{v}</p><p className="mt-1 text-sm font-medium">{l}</p></div>)}
      </div>
      <div className="mt-6 grid gap-6 xl:grid-cols-[1.4fr_1fr]">
        <div className="grid gap-4 sm:grid-cols-2">{tiles.map(([t, d, h, c]) => <a key={t} href={h} className={`rounded-[28px] ${c} p-5 transition-transform hover:-translate-y-1`}><p className="font-display text-lg font-bold text-navy">{t}</p><p className="mt-1 text-sm text-ink-soft">{d}</p></a>)}</div>
        <Card title="Số liệu vận hành">
          <dl className="space-y-3 text-sm">
            {[["Sinh viên", tot.filter((u) => u.role === "JOBSEEKER").length], ["Nhà tuyển dụng", tot.filter((u) => u.role === "RECRUITER").length], ["Giao dịch thành công", paid.length], ["Doanh thu gói", `${rev.toLocaleString("vi-VN")}đ`], ["Đánh giá đang hiển thị", m.reviews.filter((x) => !x.hidden).length]].map(([k, v]) => <div key={k} className="flex justify-between border-b border-rule pb-2"><dt className="text-ink-soft">{k}</dt><dd className="font-semibold">{v}</dd></div>)}
          </dl>
        </Card>
      </div>
    </ManagerShell>
  )
}
