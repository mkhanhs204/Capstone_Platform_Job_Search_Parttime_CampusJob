import { useEffect, useState, type ReactNode } from "react"
import { AdminShell } from "../../components/admin"
import { Pill } from "../../components/recruiter"
import { Card, Empty, areaCls } from "../../components/seeker"
import { Button } from "../../components/ui"
import { useStore, type SysLog } from "../../store"

const typeMeta: Record<SysLog["type"], [string, string, string]> = {
  USER: ["Người dùng", "bg-sky text-brand", "USER_EVENT"],
  ADMIN: ["Quản trị", "bg-lilac text-[#5b34c9]", "ADMIN_ACTION"],
  LOGIN: ["Đăng nhập", "bg-butter text-[#8a6a00]", "USER_LOGIN"],
  DATA: ["Dữ liệu", "bg-mint text-[#12793a]", "DATA_CHANGE"],
  ERROR: ["Lỗi hệ thống", "bg-pink text-[#b4235a]", "SYSTEM_ERROR"],
}
type Level = "INFO" | "WARN" | "ERROR"
const levelOf = (l: SysLog): Level => (l.type === "ERROR" ? "ERROR" : /thất bại|chặn|khóa/i.test(l.event) ? "WARN" : "INFO")
const levelMeta: Record<Level, [string, string]> = { INFO: ["Thông tin", "bg-sky text-brand"], WARN: ["Cảnh báo", "bg-butter text-[#8a6a00]"], ERROR: ["Lỗi", "bg-pink text-[#b4235a]"] }
const code = (l: SysLog) => `LOG-${89400 + l.id}`
const Svg = ({ children, c = "size-4" }: { children: ReactNode; c?: string }) => <svg viewBox="0 0 24 24" className={c} fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{children}</svg>
const selCls = "rounded-full border-2 border-rule bg-white px-4 py-2 text-sm font-semibold text-navy focus:border-brand focus:outline-none"

function payload(l: SysLog) {
  const [d, t = "00:00"] = l.at.split(" ")
  const [dd, mm, yy] = d.split("/")
  return JSON.stringify({ log_id: code(l), event_type: typeMeta[l.type][2], level: levelOf(l), timestamp: `${yy}-${mm}-${dd}T${t}:00`, actor_name: l.actor, event: l.event, detail: l.detail, ip_address: l.actor === "system" ? "127.0.0.1" : "118.69.182.4", user_agent: l.actor === "system" ? "campusjob-worker/1.0" : "Mozilla/5.0 (Macintosh; Apple Silicon)" }, null, 2)
}

export default function Logs() {
  const { admin: a } = useStore()
  const [q, setQ] = useState("")
  const [t, setT] = useState<"" | SysLog["type"]>("")
  const [lv, setLv] = useState<"" | Level>("")
  const [open, setOpen] = useState<SysLog | null>(null)
  const [live, setLive] = useState(true)
  const [ago, setAgo] = useState(1)

  useEffect(() => { setAgo(1) }, [a.logs.length])
  useEffect(() => {
    if (!live) return
    const id = setInterval(() => setAgo((n) => (n >= 5 ? 1 : n + 1)), 1000)
    return () => clearInterval(id)
  }, [live])

  const list = a.logs.filter((l) => (!t || l.type === t) && (!lv || levelOf(l) === lv) && `${l.event} ${l.actor} ${l.detail} ${code(l)}`.toLowerCase().includes(q.trim().toLowerCase()))
  const kpis: [string, number | string, string, string, ReactNode][] = [
    ["Sự kiện ghi nhận", a.logs.length, "Tổng bản ghi trong nhật ký", "bg-sky", <path d="M4 6h16M4 12h10M4 18h7" />],
    ["Đăng nhập thất bại", a.logs.filter((l) => l.type === "LOGIN" && levelOf(l) === "WARN").length, "Cần theo dõi bảo mật", "bg-butter", <><circle cx="12" cy="12" r="8" /><path d="M12 8v4M12 16h.01" /></>],
    ["Lỗi hệ thống", a.logs.filter((l) => l.type === "ERROR").length, "SYSTEM_ERROR", "bg-pink", <><circle cx="12" cy="12" r="8" /><path d="m9 9 6 6M15 9l-6 6" /></>],
    ["Thay đổi dữ liệu", a.logs.filter((l) => l.type === "DATA" || l.type === "ADMIN").length, "Dữ liệu & thao tác quản trị", "bg-mint", <><ellipse cx="12" cy="6" rx="7" ry="3" /><path d="M5 6v12c0 1.7 3.1 3 7 3s7-1.3 7-3V6M5 12c0 1.7 3.1 3 7 3s7-1.3 7-3" /></>],
  ]

  const exportCsv = () => {
    const esc = (v: string) => `"${v.replace(/"/g, '""')}"`
    const csv = ["id,thoi_gian,su_kien,loai,muc_do,nguoi_thuc_hien,chi_tiet", ...list.map((l) => [code(l), l.at, l.event, typeMeta[l.type][2], levelOf(l), l.actor, l.detail].map(esc).join(","))].join("\n")
    const url = URL.createObjectURL(new Blob(["\ufeff" + csv], { type: "text/csv;charset=utf-8" }))
    Object.assign(document.createElement("a"), { href: url, download: "campusjob-system-logs.csv" }).click()
    URL.revokeObjectURL(url)
  }

  return (
    <AdminShell active="logs" title="Nhật ký hệ thống" intro="Theo dõi hoạt động đăng nhập, thay đổi dữ liệu, lỗi hệ thống và các sự kiện bảo mật theo thời gian thực." action={<div className="flex gap-2"><Button variant="ghost" className="!px-4 !py-2.5" onClick={() => setLive(!live)}><Svg>{live ? <path d="M9 5v14M15 5v14" /> : <path d="m7 5 12 7-12 7V5Z" />}</Svg>{live ? "Tạm dừng cập nhật" : "Tiếp tục cập nhật"}</Button><Button variant="accent" className="!px-4 !py-2.5" onClick={exportCsv}><Svg><path d="M12 4v11m0 0-4-4m4 4 4-4M5 20h14" /></Svg>Xuất log</Button></div>}>
      <div className="grid grid-cols-2 gap-4 lg:grid-cols-4">
        {kpis.map(([l, v, s, tone, icon]) => (
          <div key={l} className={`rounded-[28px] p-5 ${tone}`}>
            <div className="flex items-start justify-between"><p className="text-sm font-semibold text-navy">{l}</p><span className="grid size-9 place-items-center rounded-2xl bg-white/70 text-brand"><Svg>{icon}</Svg></span></div>
            <p className="mt-2 font-display text-4xl font-extrabold text-navy">{v}</p>
            <p className="mt-1 text-xs text-ink-soft">{s}</p>
          </div>
        ))}
      </div>

      <Card className="mt-6 !p-5">
        <div className="mb-4 flex flex-wrap items-center gap-3">
          <label className="relative w-full sm:w-72"><span className="pointer-events-none absolute left-4 top-1/2 -translate-y-1/2 text-ink-soft"><Svg><circle cx="11" cy="11" r="6" /><path d="m16 16 4 4" /></Svg></span><input aria-label="Tìm nhật ký" placeholder="Tìm actor, sự kiện, mã log" value={q} onChange={(e) => setQ(e.target.value)} className={`${areaCls} !py-2.5 !pl-11`} /></label>
          <div className="flex flex-wrap gap-2 sm:ml-auto">
            <select aria-label="Mức độ" value={lv} onChange={(e) => setLv(e.target.value as typeof lv)} className={selCls}><option value="">Mức độ: Tất cả</option>{(Object.keys(levelMeta) as Level[]).map((k) => <option key={k} value={k}>{levelMeta[k][0]}</option>)}</select>
            <select aria-label="Loại sự kiện" value={t} onChange={(e) => setT(e.target.value as typeof t)} className={selCls}><option value="">Loại sự kiện: Tất cả</option>{(Object.keys(typeMeta) as SysLog["type"][]).map((k) => <option key={k} value={k}>{typeMeta[k][0]}</option>)}</select>
            {(q || t || lv) && <button onClick={() => { setQ(""); setT(""); setLv("") }} className="px-2 text-sm font-semibold text-brand hover:underline">Xóa lọc</button>}
          </div>
        </div>

        {list.length ? (
          <div className="overflow-x-auto rounded-2xl bg-navy">
            <table className="w-full min-w-[760px] text-left font-mono text-[13px] text-white/85">
              <thead className="text-[11px] uppercase tracking-wider text-white/45"><tr><th className="px-5 py-3.5">Thời gian</th><th>Sự kiện</th><th>Mức độ</th><th>Người thực hiện</th><th className="px-5 text-center">Chi tiết</th></tr></thead>
              <tbody className="divide-y divide-white/10">
                {list.map((l) => {
                  const lev = levelOf(l)
                  return (
                    <tr key={l.id} className="transition-colors hover:bg-white/5">
                      <td className="whitespace-nowrap px-5 py-3.5 text-white/55">{l.at}</td>
                      <td className="font-sans">{l.event}</td>
                      <td><span className={`rounded-full px-2.5 py-0.5 font-sans text-[11px] font-bold ${lev === "ERROR" ? "bg-[#ff6b8a]/20 text-[#ff9db2]" : lev === "WARN" ? "bg-sun/20 text-sun" : "bg-white/10 text-white/70"}`}>{levelMeta[lev][0]}</span></td>
                      <td className="text-white/75">{l.actor}</td>
                      <td className="px-5 text-center"><button onClick={() => setOpen(l)} aria-label={`Xem chi tiết ${code(l)}`} className="inline-grid size-8 place-items-center rounded-full bg-white/10 text-white hover:bg-brand"><Svg><path d="M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12Z" /><circle cx="12" cy="12" r="3" /></Svg></button></td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
        ) : <Empty title="Không có bản ghi phù hợp" text="Thử đổi từ khóa hoặc bộ lọc." href="#/a/logs" cta="Xóa bộ lọc" />}

        <div className="mt-4 flex flex-wrap justify-between gap-2 text-xs text-ink-soft">
          <span className="flex items-center gap-2"><span className={`size-2 rounded-full ${live ? "animate-pulse bg-[#12b76a]" : "bg-rule"}`} />{live ? `Đang cập nhật trực tiếp · cập nhật ${ago} giây trước` : "Đã tạm dừng cập nhật trực tiếp"}</span>
          <span>Lưu trữ nóng 30 ngày · archive 365 ngày</span>
        </div>
      </Card>

      {open && <Drawer log={open} onClose={() => setOpen(null)} />}
    </AdminShell>
  )
}

function Drawer({ log, onClose }: { log: SysLog; onClose: () => void }) {
  const [copied, setCopied] = useState(false)
  useEffect(() => {
    const k = (e: KeyboardEvent) => e.key === "Escape" && onClose()
    window.addEventListener("keydown", k)
    return () => window.removeEventListener("keydown", k)
  }, [onClose])
  const json = payload(log)
  const copy = () => navigator.clipboard?.writeText(json).then(() => { setCopied(true); setTimeout(() => setCopied(false), 1500) })
  return (
    <div className="fixed inset-0 z-50 flex justify-end bg-navy/40 backdrop-blur-[2px]" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <aside role="dialog" aria-modal="true" aria-label={`Chi tiết ${code(log)}`} className="flex h-full w-full max-w-md flex-col bg-white shadow-2xl">
        <div className="flex items-start justify-between gap-4 border-b border-rule px-6 py-5">
          <div className="flex items-center gap-3"><span className="grid size-11 place-items-center rounded-2xl bg-sky text-brand"><Svg c="size-5"><path d="M7 3h7l5 5v13H7z" /><path d="M14 3v5h5M10 13h6M10 17h4" /></Svg></span><div><h2 className="font-display text-xl font-bold text-navy">Chi tiết #{code(log)}</h2><p className="text-sm text-ink-soft">Sự kiện đã ghi nhận</p></div></div>
          <button onClick={onClose} className="rounded-full border-2 border-rule px-3 py-1 text-sm font-semibold text-ink-soft hover:border-brand hover:text-brand">Đóng</button>
        </div>
        <div className="flex-1 space-y-6 overflow-y-auto px-6 py-5">
          <p className="text-sm text-ink-soft">Thông tin chi tiết của sự kiện được ghi nhận trong hệ thống CampusJob.</p>
          <section className="rounded-2xl bg-snow p-5 ring-1 ring-rule">
            <h3 className="mb-3 text-xs font-bold uppercase tracking-wider text-ink-soft">Thông tin cơ bản</h3>
            <dl className="space-y-2.5 text-sm">
              <div className="flex items-center justify-between gap-4"><dt className="text-ink-soft">Sự kiện</dt><dd><Pill t={[typeMeta[log.type][2], typeMeta[log.type][1]]} /></dd></div>
              <div className="flex items-center justify-between gap-4"><dt className="text-ink-soft">Mức độ</dt><dd><Pill t={levelMeta[levelOf(log)]} /></dd></div>
              {[["Thời gian", log.at], ["Người thực hiện", log.actor], ["Nội dung", log.event]].map(([k, v]) => <div key={k} className="flex justify-between gap-4"><dt className="text-ink-soft">{k}</dt><dd className="text-right font-semibold text-navy">{v}</dd></div>)}
            </dl>
            <p className="mt-3 border-t border-rule pt-3 text-sm text-ink-soft">{log.detail}</p>
          </section>
          <section>
            <div className="mb-2 flex items-center justify-between"><h3 className="text-xs font-bold uppercase tracking-wider text-ink-soft">Dữ liệu chi tiết (JSON)</h3><button onClick={copy} className="text-sm font-semibold text-brand hover:underline">{copied ? "Đã sao chép" : "Sao chép"}</button></div>
            <pre className="overflow-x-auto rounded-2xl bg-navy p-4 font-mono text-xs leading-relaxed text-white/85">{json}</pre>
          </section>
        </div>
        <div className="border-t border-rule bg-snow px-6 py-4 text-right"><Button className="!py-2.5" onClick={onClose}>Đóng</Button></div>
      </aside>
    </div>
  )
}
