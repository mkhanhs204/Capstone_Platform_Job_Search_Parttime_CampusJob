import { useEffect, useRef, useState, type ReactNode } from "react"
import { AdminShell } from "../../components/admin"
import { Pill } from "../../components/recruiter"
import { Card } from "../../components/seeker"
import { Button } from "../../components/ui"
import { aactions, backupName, useStore, type Backup } from "../../store"

const bt: Record<Backup["status"], [string, string]> = { CREATING: ["Đang tạo", "bg-butter text-[#8a6a00]"], COMPLETED: ["Thành công", "bg-mint text-[#12793a]"], FAILED: ["Thất bại", "bg-pink text-[#b4235a]"], DELETED: ["Đã xóa", "bg-mist text-ink-soft"] }
const rt = { RUNNING: ["Đang khôi phục", "bg-butter text-[#8a6a00]"], COMPLETED: ["Thành công", "bg-mint text-[#12793a]"], FAILED: ["Thất bại", "bg-pink text-[#b4235a]"] } as const
const CONFIRM = "KHOI PHUC"
const Svg = ({ children, c = "size-4" }: { children: ReactNode; c?: string }) => <svg viewBox="0 0 24 24" className={c} fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{children}</svg>
const ic = {
  db: <><ellipse cx="12" cy="6" rx="7" ry="3" /><path d="M5 6v12c0 1.7 3.1 3 7 3s7-1.3 7-3V6M5 12c0 1.7 3.1 3 7 3s7-1.3 7-3" /></>,
  clock: <><circle cx="12" cy="12" r="8" /><path d="M12 8v4l3 2" /></>,
  restore: <><path d="M4 12a8 8 0 1 0 2.3-5.7L4 8.5" /><path d="M4 4v4.5h4.5M12 8v4l3 2" /></>,
  folder: <path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V7Z" />,
  retry: <><path d="M20 12a8 8 0 1 1-2.3-5.7L20 8.5" /><path d="M20 4v4.5h-4.5" /></>,
  more: <><circle cx="12" cy="5" r="1" /><circle cx="12" cy="12" r="1" /><circle cx="12" cy="19" r="1" /></>,
  box: <><path d="M3 7h18v4H3zM5 11v8h14v-8M10 15h4" /></>,
  tag: <><path d="M3 12V4h8l10 10-8 8L3 12Z" /><circle cx="7.5" cy="8.5" r="1.2" /></>,
  cal: <><rect x="4" y="5" width="16" height="15" rx="2" /><path d="M8 3v4M16 3v4M4 10h16" /></>,
  warn: <path d="M12 3 2 20h20L12 3ZM12 10v4M12 17h.01" />,
  check: <><circle cx="12" cy="12" r="8" /><path d="m8.5 12 2.3 2.3 4.7-4.8" /></>,
  close: <path d="M6 6l12 12M18 6 6 18" />,
}

function Dialog({ label, onClose, children, width = "max-w-[520px]" }: { label: string; onClose: () => void; children: ReactNode; width?: string }) {
  useEffect(() => {
    const k = (e: KeyboardEvent) => e.key === "Escape" && onClose()
    window.addEventListener("keydown", k)
    return () => window.removeEventListener("keydown", k)
  }, [onClose])
  return (
    <div className="fixed inset-0 z-50 grid place-items-center bg-navy/50 p-4 backdrop-blur-sm" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <div role="dialog" aria-modal="true" aria-label={label} className={`w-full ${width} overflow-hidden rounded-[28px] bg-white shadow-2xl`}>{children}</div>
    </div>
  )
}
const DialogHead = ({ icon, tone, title, sub, onClose }: { icon: ReactNode; tone: string; title: ReactNode; sub?: string; onClose: () => void }) => (
  <div className="flex items-start gap-3 border-b border-rule px-6 py-5">
    <span className={`grid size-11 shrink-0 place-items-center rounded-2xl ${tone}`}><Svg c="size-5">{icon}</Svg></span>
    <div className="min-w-0 flex-1"><h2 className="font-display text-xl font-bold text-navy">{title}</h2>{sub && <p className="mt-0.5 text-sm text-ink-soft">{sub}</p>}</div>
    <button onClick={onClose} aria-label="Đóng" className="grid size-9 place-items-center rounded-full text-ink-soft hover:bg-mist hover:text-navy"><Svg>{ic.close}</Svg></button>
  </div>
)

export default function Backups() {
  const { admin: a } = useStore()
  const [mk, setMk] = useState(false)
  const [rs, setRs] = useState<number | null>(null)
  const [menu, setMenu] = useState<number | null>(null)
  const list = a.backups.filter((b) => b.status !== "DELETED")
  const busy = a.backups.some((b) => b.status === "CREATING") || a.restores.some((r) => r.status === "RUNNING")
  const target = a.backups.find((b) => b.id === rs)
  const last = list.find((b) => b.status === "COMPLETED")
  const lastRestore = a.restores[0]
  const [lastDate, lastTime] = (last?.at ?? "— —").split(" ")

  const kpis: [string, ReactNode, ReactNode, string, ReactNode][] = [
    ["Bản sao lưu gần nhất", lastTime ?? "—", <><span className="size-1.5 rounded-full bg-[#12b76a]" />{lastDate} · {last ? "Thành công" : "Chưa có"}</>, "bg-sky", ic.clock],
    ["Tổng số bản sao lưu", list.filter((b) => b.status === "COMPLETED").length, "Đang được lưu trữ an toàn", "bg-mint", ic.db],
    ["Lần khôi phục gần nhất", lastRestore?.at.split(" ")[0] ?? "—", <><span className="size-1.5 rounded-full bg-[#12b76a]" />{lastRestore ? (lastRestore.status === "RUNNING" ? "Đang khôi phục" : "Khôi phục thành công") : "Chưa khôi phục"}</>, "bg-lilac", ic.restore],
  ]

  return (
    <AdminShell active="backups" title="Sao lưu & khôi phục dữ liệu" intro="Quản lý lịch sao lưu, kiểm tra tính toàn vẹn và khôi phục an toàn khi có sự cố." action={<Button variant="accent" disabled={busy} onClick={() => setMk(true)}><Svg>{ic.box}</Svg>Tạo bản sao lưu</Button>}>
      {busy && <p role="status" className="mb-5 flex items-center gap-2 rounded-2xl bg-butter px-5 py-3 text-sm font-semibold text-[#8a6a00]"><span className="size-2 animate-pulse rounded-full bg-[#b88a00]" />Một tác vụ đang chạy. Vui lòng chờ hoàn tất trước khi thực hiện thao tác khác.</p>}
      <div className="grid gap-4 md:grid-cols-3">
        {kpis.map(([l, v, s, tone, icon]) => (
          <div key={l} className={`rounded-[28px] p-5 ${tone}`}>
            <div className="flex items-start justify-between"><p className="text-xs font-bold uppercase tracking-wider text-navy/70">{l}</p><span className="grid size-9 place-items-center rounded-2xl bg-white/70 text-brand"><Svg>{icon}</Svg></span></div>
            <p className="mt-3 font-display text-4xl font-extrabold text-navy">{v}</p>
            <p className="mt-1 flex items-center gap-1.5 text-xs text-ink-soft">{s}</p>
          </div>
        ))}
      </div>

      <Card className="mt-6 !p-0">
        <div className="flex flex-wrap items-end justify-between gap-3 px-6 pb-4 pt-6">
          <div><h2 className="font-display text-lg font-bold text-navy">Lịch sử sao lưu</h2><p className="mt-1 text-sm text-ink-soft">Danh sách tất cả bản sao lưu hệ thống (bảng <code className="rounded bg-mist px-1 text-xs">backup_records</code>)</p></div>
          <span className="flex items-center gap-2 text-sm text-ink-soft"><span className="size-2 rounded-full bg-brand" />{list.length} bản ghi hiển thị</span>
        </div>
        <div className="overflow-x-auto">
          <table className="w-full min-w-[720px] text-left text-sm">
            <thead className="bg-mist text-xs uppercase tracking-wide text-ink-soft"><tr><th className="px-6 py-3">Tên bản sao lưu</th><th>Thời gian tạo</th><th>Dung lượng</th><th>Trạng thái</th><th className="px-6 text-right">Thao tác</th></tr></thead>
            <tbody className="divide-y divide-rule">
              {list.map((b) => (
                <tr key={b.id} className="transition-colors hover:bg-snow">
                  <td className="px-6 py-3.5"><span className="flex items-center gap-2.5 font-mono text-[13px] font-semibold text-navy"><span className="text-brand"><Svg>{ic.folder}</Svg></span>{b.name}</span></td>
                  <td className="text-ink-soft">{b.at}</td>
                  <td className="text-ink-soft">{b.size}</td>
                  <td><Pill t={bt[b.status]} /></td>
                  <td className="px-6"><div className="relative flex items-center justify-end gap-1">
                    {b.status === "COMPLETED" && <button disabled={busy} onClick={() => setRs(b.id)} className="inline-flex items-center gap-1.5 rounded-full border-2 border-rule px-3.5 py-1.5 text-xs font-semibold text-navy hover:border-brand hover:text-brand disabled:opacity-40"><Svg c="size-3.5">{ic.restore}</Svg>Khôi phục</button>}
                    {b.status === "FAILED" && <button disabled={busy} onClick={() => aactions.backup(b.name)} className="inline-flex items-center gap-1.5 rounded-full border-2 border-rule px-3.5 py-1.5 text-xs font-semibold text-navy hover:border-brand hover:text-brand disabled:opacity-40"><Svg c="size-3.5">{ic.retry}</Svg>Thử lại</button>}
                    {b.status === "CREATING" && <span className="px-3 text-xs font-semibold text-[#8a6a00]">Đang xử lý…</span>}
                    <button onClick={() => setMenu(menu === b.id ? null : b.id)} aria-label="Thêm thao tác" aria-expanded={menu === b.id} disabled={b.status === "CREATING"} className="grid size-8 place-items-center rounded-full text-ink-soft hover:bg-mist disabled:opacity-30"><Svg>{ic.more}</Svg></button>
                    {menu === b.id && (
                      <div className="absolute right-0 top-10 z-10 w-44 rounded-2xl bg-white p-1.5 shadow-xl ring-1 ring-rule">
                        <button onClick={() => { navigator.clipboard?.writeText(b.name); setMenu(null) }} className="block w-full rounded-xl px-3 py-2 text-left text-sm hover:bg-mist">Sao chép tên</button>
                        <button onClick={() => { aactions.deleteBackup(b.id); setMenu(null) }} className="block w-full rounded-xl px-3 py-2 text-left text-sm font-semibold text-danger hover:bg-pink/50">Xóa bản sao lưu</button>
                      </div>
                    )}
                  </div></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Card>

      <Card className="mt-6 !p-0">
        <div className="flex flex-wrap items-end justify-between gap-3 px-6 pb-4 pt-6">
          <div><h2 className="font-display text-lg font-bold text-navy">Lịch sử khôi phục</h2><p className="mt-1 text-sm text-ink-soft">Lịch sử thao tác phục hồi dữ liệu từ bản sao lưu (bảng <code className="rounded bg-mist px-1 text-xs">restore_history</code>)</p></div>
          <span className="text-sm text-ink-soft">Ghi nhận thời gian thực</span>
        </div>
        {a.restores.length ? (
          <div className="overflow-x-auto">
            <table className="w-full min-w-[560px] text-left text-sm">
              <thead className="bg-mist text-xs uppercase tracking-wide text-ink-soft"><tr><th className="px-6 py-3">Bản sao lưu gốc</th><th>Thời điểm bắt đầu</th><th className="px-6">Trạng thái khôi phục</th></tr></thead>
              <tbody className="divide-y divide-rule">
                {a.restores.map((r) => (
                  <tr key={r.id}><td className="px-6 py-3.5"><span className="flex items-center gap-2.5 font-mono text-[13px] font-semibold text-navy"><span className="text-[#5b34c9]"><Svg>{ic.restore}</Svg></span>{r.backup}</span></td><td className="text-ink-soft">{r.at}</td><td className="px-6"><Pill t={[...rt[r.status]] as [string, string]} /></td></tr>
                ))}
              </tbody>
            </table>
          </div>
        ) : <p className="px-6 pb-6 text-sm text-ink-soft">Chưa có lần khôi phục nào.</p>}
      </Card>

      {mk && <CreateDialog onClose={() => setMk(false)} />}
      {target && <RestoreDialog b={target} onClose={() => setRs(null)} />}
    </AdminShell>
  )
}

function CreateDialog({ onClose }: { onClose: () => void }) {
  const now = useRef(new Date()).current
  const name = backupName(now)
  const at = `${now.toLocaleDateString("vi-VN", { day: "2-digit", month: "2-digit", year: "numeric" })} ${now.toLocaleTimeString("vi-VN", { hour: "2-digit", minute: "2-digit" })}`
  return (
    <Dialog label="Tạo bản sao lưu mới" onClose={onClose}>
      <DialogHead icon={ic.db} tone="bg-sky text-brand" title="Tạo bản sao lưu mới" sub="Tạo bản sao lưu dữ liệu hiện tại của hệ thống." onClose={onClose} />
      <div className="space-y-5 px-6 py-5">
        <div>
          <div className="mb-2 flex items-center justify-between"><span className="text-sm font-semibold text-navy">Tên bản sao lưu</span><span className="rounded-full bg-mint px-2.5 py-0.5 text-[11px] font-bold text-[#12793a]">● Tự động tạo</span></div>
          <p className="flex items-center gap-2.5 rounded-xl border-2 border-rule bg-snow px-4 py-3 font-mono text-sm text-navy"><span className="text-brand"><Svg>{ic.tag}</Svg></span>{name}</p>
          <p className="mt-1.5 text-xs text-ink-soft">Hệ thống tự động sinh tên theo thời gian thực hiện.</p>
        </div>
        <div>
          <span className="mb-2 block text-sm font-semibold text-navy">Loại sao lưu</span>
          <div className="flex items-center gap-3 rounded-2xl border-2 border-brand bg-sky/50 p-4"><span className="grid size-9 place-items-center rounded-xl bg-white text-brand"><Svg>{ic.box}</Svg></span><div><p className="text-sm font-semibold text-navy">Sao lưu toàn bộ <span className="font-normal text-ink-soft">(Full Backup)</span></p><p className="text-xs text-ink-soft">Đóng gói toàn bộ cơ sở dữ liệu hiện tại.</p></div></div>
        </div>
        <div>
          <span className="mb-2 block text-sm font-semibold text-navy">Thời gian tạo</span>
          <p className="flex items-center justify-between rounded-xl border-2 border-rule bg-snow px-4 py-3 text-sm text-navy"><span className="flex items-center gap-2.5"><span className="text-brand"><Svg>{ic.cal}</Svg></span>{at}</span><span className="text-xs font-semibold text-ink-soft">Hiện tại</span></p>
        </div>
      </div>
      <div className="flex justify-end gap-3 border-t border-rule bg-snow px-6 py-4">
        <Button variant="ghost" className="!py-2.5" onClick={onClose}>Hủy</Button>
        <Button className="!py-2.5" onClick={() => { aactions.backup(name); onClose() }}><Svg>{ic.db}</Svg>Tạo bản sao lưu</Button>
      </div>
    </Dialog>
  )
}

function RestoreDialog({ b, onClose }: { b: Backup; onClose: () => void }) {
  const [text, setText] = useState("")
  const ok = text.trim().toUpperCase() === CONFIRM
  return (
    <Dialog label={`Khôi phục từ bản sao lưu ${b.name}`} onClose={onClose}>
      <DialogHead icon={ic.restore} tone="bg-lilac text-[#5b34c9]" title={<span className="flex flex-wrap items-center gap-2 text-lg">Khôi phục từ bản sao lưu: <code className="rounded-lg bg-mist px-2 py-0.5 font-mono text-sm text-navy">{b.name}</code></span>} onClose={onClose} />
      <div className="space-y-5 px-6 py-5">
        <p className="text-sm text-ink-soft">Quá trình này sẽ đưa dữ liệu hệ thống về trạng thái tại thời điểm bản sao lưu được tạo ({b.at}). Các thay đổi phát sinh sau thời điểm đó có thể bị mất.</p>
        <div className="flex gap-3 rounded-2xl bg-pink/60 p-4"><span className="text-[#b4235a]"><Svg c="size-5">{ic.warn}</Svg></span><div className="text-sm"><p className="font-semibold text-[#b4235a]">Lưu ý quan trọng</p><p className="mt-1 text-ink-soft">Quá trình khôi phục có thể làm gián đoạn tạm thời việc sử dụng hệ thống. Không đóng hoặc làm mới trình duyệt trong khi quá trình đang diễn ra.</p></div></div>
        <label className="block">
          <span className="mb-2 block text-sm font-semibold text-navy">Nhập <code className="rounded bg-mist px-1.5 font-mono font-bold">{CONFIRM}</code> để xác nhận</span>
          <span className="relative block"><input autoFocus value={text} onChange={(e) => setText(e.target.value)} placeholder={CONFIRM} className={`w-full rounded-xl border-2 bg-snow px-4 py-3 pr-11 font-mono text-sm uppercase tracking-wider focus:bg-white focus:outline-none ${ok ? "border-[#12b76a]" : "border-rule focus:border-brand"}`} />{ok && <span className="absolute right-3.5 top-1/2 -translate-y-1/2 text-[#12793a]"><Svg>{ic.check}</Svg></span>}</span>
          <span className="mt-1.5 block text-xs text-ink-soft">Hành động này tác động trực tiếp đến toàn bộ phân vùng ứng dụng của CampusJob.</span>
        </label>
      </div>
      <div className="flex justify-end gap-3 border-t border-rule bg-snow px-6 py-4">
        <Button variant="ghost" className="!py-2.5" onClick={onClose}>Hủy</Button>
        <Button className="!py-2.5" disabled={!ok} onClick={() => { aactions.restore(b.id); onClose() }}><Svg>{ic.restore}</Svg>Khôi phục dữ liệu</Button>
      </div>
    </Dialog>
  )
}
