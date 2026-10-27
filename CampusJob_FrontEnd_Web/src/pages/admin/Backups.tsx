import { useState } from "react"
import { AdminShell } from "../../components/admin"
import { Pill } from "../../components/recruiter"
import { Card, Modal } from "../../components/seeker"
import { Button } from "../../components/ui"
import { aactions, useStore } from "../../store"

const bt = { CREATING: ["Đang tạo", "bg-butter text-[#8a6a00]"], COMPLETED: ["Hoàn tất", "bg-mint text-[#12793a]"], FAILED: ["Thất bại", "bg-pink text-[#b4235a]"], DELETED: ["Đã xóa", "bg-mist text-ink-soft"] } as const
const rt = { RUNNING: ["Đang chạy", "bg-butter text-[#8a6a00]"], COMPLETED: ["Hoàn tất", "bg-mint text-[#12793a]"], FAILED: ["Thất bại", "bg-pink text-[#b4235a]"] } as const

export default function Backups() {
  const { admin: a } = useStore()
  const [mk, setMk] = useState(false)
  const [rs, setRs] = useState<number | null>(null)
  const busy = a.backups.some((b) => b.status === "CREATING") || a.restores.some((r) => r.status === "RUNNING")
  const target = a.backups.find((b) => b.id === rs)

  return (
    <AdminShell active="backups" title="Sao lưu & khôi phục" intro="Tạo bản sao lưu dữ liệu và khôi phục khi dữ liệu bị mất hoặc hỏng." action={<Button variant="accent" disabled={busy} onClick={() => setMk(true)}>Tạo bản sao lưu</Button>}>
      {busy && <p role="status" className="mb-5 rounded-2xl bg-butter px-5 py-3 text-sm font-semibold text-[#8a6a00]">Một tác vụ đang chạy. Vui lòng chờ hoàn tất trước khi thực hiện thao tác khác.</p>}
      <div className="space-y-6">
        <Card title="Bản sao lưu"><div className="overflow-x-auto">
          <table className="w-full min-w-[520px] text-left text-sm">
            <thead className="text-xs uppercase tracking-wide text-ink-soft"><tr><th className="pb-3">Tên</th><th className="pb-3">Thời gian</th><th className="pb-3">Dung lượng</th><th className="pb-3">Trạng thái</th><th className="pb-3" /></tr></thead>
            <tbody className="divide-y divide-rule">
              {a.backups.map((b) => (
                <tr key={b.id}><td className="py-3 font-mono text-xs">{b.name}</td><td>{b.at}</td><td>{b.size}</td><td><Pill t={[...bt[b.status]] as [string, string]} /></td>
                  <td className="text-right">{b.status === "COMPLETED" && <button disabled={busy} onClick={() => setRs(b.id)} className="font-semibold text-brand hover:underline disabled:opacity-40">Khôi phục</button>}</td></tr>
              ))}
            </tbody>
          </table>
        </div></Card>
        <Card title="Lịch sử khôi phục">
          {a.restores.length ? <ul className="divide-y divide-rule text-sm">{a.restores.map((r) => <li key={r.id} className="flex items-center justify-between gap-3 py-3"><span><span className="font-mono text-xs">{r.backup}</span><span className="block text-xs text-ink-soft">{r.at}</span></span><Pill t={[...rt[r.status]] as [string, string]} /></li>)}</ul> : <p className="text-sm text-ink-soft">Chưa có lần khôi phục nào.</p>}
        </Card>
      </div>
      {mk && (
        <Modal title="Tạo bản sao lưu" onClose={() => setMk(false)}>
          <p className="text-ink-soft">Hệ thống sẽ sao lưu toàn bộ dữ liệu và cơ sở dữ liệu. Quá trình chạy nền, bạn có thể theo dõi trạng thái trong danh sách.</p>
          <div className="mt-6 flex justify-end gap-3"><Button variant="ghost" onClick={() => setMk(false)}>Hủy</Button><Button onClick={() => { aactions.backup(); setMk(false) }}>Bắt đầu sao lưu</Button></div>
        </Modal>
      )}
      {target && (
        <Modal title="Khôi phục dữ liệu" onClose={() => setRs(null)}>
          <p className="rounded-2xl bg-pink px-4 py-3 text-sm font-semibold text-[#b4235a]">Dữ liệu hiện tại sẽ bị thay thế bằng dữ liệu của bản sao lưu {target.name}.</p>
          <div className="mt-6 flex justify-end gap-3"><Button variant="ghost" onClick={() => setRs(null)}>Hủy</Button><Button onClick={() => { aactions.restore(target.id); setRs(null) }}>Xác nhận khôi phục</Button></div>
        </Modal>
      )}
    </AdminShell>
  )
}
