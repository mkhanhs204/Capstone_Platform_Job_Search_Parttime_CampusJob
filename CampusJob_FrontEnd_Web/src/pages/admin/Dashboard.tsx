import { AdminShell } from "../../components/admin"
import { Pill } from "../../components/recruiter"
import { Card } from "../../components/seeker"
import { useStore } from "../../store"

const tiles = [
  ["Quản lý người dùng", "Tạo, chỉnh sửa, chặn hoặc mở khóa tài khoản.", "#/a/users", "bg-sky"],
  ["Quy tắc kiểm duyệt", "Thiết lập mẫu từ khóa cho AI kiểm duyệt nội dung.", "#/a/moderation", "bg-lilac"],
  ["Báo cáo hệ thống", "Thống kê tài khoản, hoạt động và sự cố.", "#/a/reports", "bg-mint"],
  ["Nhật ký hệ thống", "Tra cứu hoạt động người dùng và thao tác quản trị.", "#/a/logs", "bg-butter"],
  ["Sao lưu & khôi phục", "Tạo bản sao lưu và khôi phục dữ liệu.", "#/a/backups", "bg-peach"],
]

export default function ADashboard() {
  const { admin: a } = useStore()
  const last = a.backups.find((b) => b.status === "COMPLETED")
  const stats = [
    ["Tài khoản", a.users.length],
    ["Đang hoạt động", a.users.filter((u) => u.status === "ACTIVE").length],
    ["Bị chặn / tạm khóa", a.users.filter((u) => u.status === "BLOCKED" || u.status === "SUSPENDED").length],
    ["Quy tắc đang bật", a.rules.filter((r) => r.active).length],
  ] as const

  return (
    <AdminShell active="dash" title="Tổng quan hệ thống" intro="Tình trạng vận hành CampusJob và lối vào các chức năng quản trị.">
      <div className="grid grid-cols-2 gap-4 lg:grid-cols-4">
        {stats.map(([l, v], i) => (
          <div key={l} className={`rounded-[28px] p-5 ${["bg-sky text-brand", "bg-mint text-[#12793a]", "bg-pink text-[#b4235a]", "bg-lilac text-[#5b34c9]"][i]}`}>
            <p className="font-display text-4xl font-extrabold">{v}</p>
            <p className="mt-1 text-sm font-medium">{l}</p>
          </div>
        ))}
      </div>
      <div className="mt-6 grid gap-6 xl:grid-cols-[1.2fr_1fr]">
        <div className="grid gap-4 sm:grid-cols-2">
          {tiles.map(([t, d, h, c]) => (
            <a key={t} href={h} className={`rounded-[28px] ${c} p-5 transition-transform hover:-translate-y-1`}>
              <p className="font-display text-lg font-bold text-navy">{t}</p>
              <p className="mt-1 text-sm text-ink-soft">{d}</p>
            </a>
          ))}
        </div>
        <div className="space-y-6">
          <Card title="Sao lưu gần nhất">
            {last ? <p className="text-sm"><span className="font-semibold">{last.name}</span><br /><span className="text-ink-soft">{last.at} · {last.size}</span></p> : <p className="text-sm text-danger">Chưa có bản sao lưu hợp lệ.</p>}
          </Card>
          <Card title="Hoạt động gần đây" aside={<a href="#/a/logs" className="text-sm font-semibold text-brand hover:underline">Tất cả</a>}>
            <ul className="divide-y divide-rule text-sm">
              {a.logs.slice(0, 4).map((l) => (
                <li key={l.id} className="flex items-center justify-between gap-3 py-2.5">
                  <span className="min-w-0"><span className="block truncate font-medium">{l.event}</span><span className="text-xs text-ink-soft">{l.actor} · {l.at}</span></span>
                  {l.type === "ERROR" && <Pill t={["Lỗi", "bg-pink text-[#b4235a]"]} />}
                </li>
              ))}
            </ul>
          </Card>
        </div>
      </div>
    </AdminShell>
  )
}
