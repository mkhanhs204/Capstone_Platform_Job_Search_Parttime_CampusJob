import { useState } from "react"
import { AdminShell } from "../../components/admin"
import { Pill } from "../../components/recruiter"
import { Card, Empty, Modal, areaCls } from "../../components/seeker"
import { useStore, type SysLog } from "../../store"

const tone: Record<SysLog["type"], [string, string]> = {
  USER: ["Người dùng", "bg-sky text-brand"], ADMIN: ["Quản trị", "bg-lilac text-[#5b34c9]"], LOGIN: ["Đăng nhập", "bg-butter text-[#8a6a00]"], DATA: ["Dữ liệu", "bg-mint text-[#12793a]"], ERROR: ["Lỗi", "bg-pink text-[#b4235a]"],
}

export default function Logs() {
  const { admin: a } = useStore()
  const [t, setT] = useState<"" | SysLog["type"]>("")
  const [q, setQ] = useState("")
  const [open, setOpen] = useState<SysLog | null>(null)
  const list = a.logs.filter((l) => (!t || l.type === t) && `${l.event} ${l.actor} ${l.detail}`.toLowerCase().includes(q.toLowerCase()))
  return (
    <AdminShell active="logs" title="Nhật ký hệ thống" intro="Hoạt động người dùng, thao tác quản trị, đăng nhập, thay đổi dữ liệu và lỗi.">
      <div className="mb-5 flex flex-wrap gap-3">
        <input aria-label="Tìm nhật ký" placeholder="Tìm sự kiện, người thực hiện…" value={q} onChange={(e) => setQ(e.target.value)} className={`${areaCls} !w-full sm:!w-72`} />
        <select aria-label="Loại sự kiện" value={t} onChange={(e) => setT(e.target.value as typeof t)} className={`${areaCls} !w-auto`}>
          <option value="">Mọi loại</option>{(Object.keys(tone) as SysLog["type"][]).map((k) => <option key={k} value={k}>{tone[k][0]}</option>)}
        </select>
      </div>
      {list.length ? (
        <Card className="!p-0 overflow-hidden"><div className="overflow-x-auto">
          <table className="w-full min-w-[620px] text-left text-sm">
            <thead className="bg-mist text-xs uppercase tracking-wide text-ink-soft"><tr><th className="px-5 py-3">Thời gian</th><th>Người thực hiện</th><th>Sự kiện</th><th>Loại</th><th className="px-5" /></tr></thead>
            <tbody className="divide-y divide-rule">
              {list.map((l) => (
                <tr key={l.id}><td className="whitespace-nowrap px-5 py-3 text-ink-soft">{l.at}</td><td className="font-medium">{l.actor}</td><td>{l.event}</td><td><Pill t={tone[l.type]} /></td>
                  <td className="px-5 text-right"><button onClick={() => setOpen(l)} className="font-semibold text-brand hover:underline">Chi tiết</button></td></tr>
              ))}
            </tbody>
          </table>
        </div></Card>
      ) : <Empty title="Không có bản ghi phù hợp" text="Thử đổi từ khóa hoặc loại sự kiện." href="#/a/logs" cta="Xóa bộ lọc" />}
      {open && (
        <Modal title="Chi tiết nhật ký" onClose={() => setOpen(null)}>
          <dl className="space-y-3 text-sm">
            {[["Mã bản ghi", `#${open.id}`], ["Thời gian", open.at], ["Người thực hiện", open.actor], ["Sự kiện", open.event], ["Nội dung", open.detail]].map(([k, v]) => <div key={k}><dt className="text-ink-soft">{k}</dt><dd className="font-medium">{v}</dd></div>)}
          </dl>
        </Modal>
      )}
    </AdminShell>
  )
}
