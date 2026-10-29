import { useEffect, useState, type ReactNode } from "react"
import { AdminShell } from "../../components/admin"
import { Pill } from "../../components/recruiter"
import { Card, Empty, Toggle, areaCls } from "../../components/seeker"
import { Button } from "../../components/ui"
import { aactions, useStore, type Rule, type RuleAction, type Scope } from "../../store"

const scopes: [Scope, string][] = [["JOB", "Tin tuyển dụng"], ["POST", "Bài cộng đồng"], ["COMMENT", "Bình luận"], ["REVIEW", "Đánh giá"], ["ALL", "Tất cả"]]
const scopeName = (s: Scope) => scopes.find((x) => x[0] === s)![1]
const actionsMeta: Record<RuleAction, { label: string; desc: string; tone: string; icon: ReactNode }> = {
  FLAG: { label: "Gắn cờ", desc: "Ghi nhận tín hiệu để xem xét sau", tone: "bg-butter text-[#8a6a00]", icon: <path d="M5 21V4m0 0h11l-2 4 2 4H5" /> },
  HIDE: { label: "Ẩn nội dung", desc: "Tạm ẩn không hiển thị công khai", tone: "bg-pink text-[#b4235a]", icon: <><path d="M3 3l18 18M10.6 6.1A9.9 9.9 0 0 1 12 6c6 0 9.5 6 9.5 6a17 17 0 0 1-3 3.6M6.2 7.6A17 17 0 0 0 2.5 12S6 18 12 18c1.4 0 2.7-.3 3.8-.8" /><path d="M9.9 10a3 3 0 0 0 4.1 4.1" /></> },
  REVIEW: { label: "Chờ duyệt", desc: "Đưa vào hàng đợi kiểm duyệt viên", tone: "bg-lilac text-[#5b34c9]", icon: <path d="M7 3h10M7 21h10M8 3c0 5 8 5 8 9s-8 4-8 9M16 3c0 5-8 5-8 9s8 4 8 9" /> },
}
const Svg = ({ children, c = "size-4" }: { children: ReactNode; c?: string }) => <svg viewBox="0 0 24 24" className={c} fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{children}</svg>
const selCls = "rounded-full border-2 border-rule bg-white px-4 py-2 text-sm font-semibold text-navy focus:border-brand focus:outline-none"

export default function Moderation() {
  const { admin: a } = useStore()
  const [edit, setEdit] = useState<Rule | "new" | null>(null)
  const [menu, setMenu] = useState<number | null>(null)
  const [q, setQ] = useState("")
  const [scope, setScope] = useState<"" | Scope>("")
  const [st, setSt] = useState<"" | "on" | "off">("")
  const [page, setPage] = useState(1)

  const list = a.rules.filter((r) => (!scope || r.scope === scope) && (!st || r.active === (st === "on")) && `${r.name ?? ""} ${r.desc ?? ""} ${r.pattern}`.toLowerCase().includes(q.trim().toLowerCase()))
  const per = 5
  const pages = Math.max(1, Math.ceil(list.length / per))
  const p = Math.min(page, pages)
  const rows = list.slice((p - 1) * per, p * per)
  const on = a.rules.filter((r) => r.active).length
  const flagged = a.rules.filter((r) => r.active && r.action !== "HIDE").length
  const kpis: [string, ReactNode, string, string][] = [
    ["Quy tắc đang bật", <>{on}<span className="ml-1 text-lg font-semibold text-ink-soft">/ {a.rules.length} tổng</span></>, `${a.rules.length ? Math.round((on / a.rules.length) * 100) : 0}% tỷ lệ kích hoạt`, "bg-sky"],
    ["Lượt phát hiện · 7 ngày", <>1.942<span className="ml-2 rounded-full bg-white/70 px-2 py-0.5 align-middle text-xs font-bold text-[#12793a]">+12,8%</span></>, "so với tuần trước", "bg-mint"],
    ["Nội dung bị gắn cờ", 438, "23 cần xem xét", "bg-butter"],
    ["Cần xử lý", <>17<span className="ml-2 rounded-full bg-white/70 px-2 py-0.5 align-middle text-xs font-bold text-[#b4235a]">{flagged} mức độ cao</span></>, "Thuộc hàng đợi cấp 1", "bg-pink"],
  ]

  return (
    <AdminShell active="moderation" title="Quy tắc kiểm duyệt AI" intro="Cấu hình các quy tắc tự động để phát hiện và xử lý nội dung có dấu hiệu vi phạm." action={<Button variant="accent" onClick={() => setEdit("new")}><Svg><path d="M12 5v14M5 12h14" /></Svg>Tạo quy tắc</Button>}>
      <div className="grid grid-cols-2 gap-4 lg:grid-cols-4">
        {kpis.map(([l, v, s, t]) => (
          <div key={l} className={`rounded-[28px] p-5 ${t}`}>
            <p className="text-sm font-semibold text-navy">{l}</p>
            <p className="mt-2 font-display text-4xl font-extrabold text-navy">{v}</p>
            <p className="mt-1 text-xs text-ink-soft">{s}</p>
          </div>
        ))}
      </div>

      <Card className="mt-6 !p-0">
        <div className="flex flex-wrap items-center gap-3 p-5">
          <label className="relative w-full sm:w-72"><span className="pointer-events-none absolute left-4 top-1/2 -translate-y-1/2 text-ink-soft"><Svg><circle cx="11" cy="11" r="6" /><path d="m16 16 4 4" /></Svg></span><input aria-label="Tìm quy tắc" placeholder="Tìm kiếm quy tắc…" value={q} onChange={(e) => { setQ(e.target.value); setPage(1) }} className={`${areaCls} !py-2.5 !pl-11`} /></label>
          <select aria-label="Loại nội dung" value={scope} onChange={(e) => { setScope(e.target.value as typeof scope); setPage(1) }} className={selCls}><option value="">Loại nội dung: Tất cả</option>{scopes.filter(([k]) => k !== "ALL").map(([k, l]) => <option key={k} value={k}>{l}</option>)}<option value="ALL">Áp dụng tất cả</option></select>
          <select aria-label="Trạng thái" value={st} onChange={(e) => { setSt(e.target.value as typeof st); setPage(1) }} className={selCls}><option value="">Trạng thái: Tất cả</option><option value="on">Đang bật</option><option value="off">Đã tắt</option></select>
          <p className="ml-auto text-sm text-ink-soft">Tổng cộng: <b className="text-navy">{list.length} quy tắc</b></p>
        </div>

        {rows.length ? (
          <div className="overflow-x-auto">
            <table className="w-full min-w-[900px] text-left text-sm">
              <thead className="bg-mist text-xs uppercase tracking-wide text-ink-soft"><tr><th className="px-5 py-3">Quy tắc</th><th>Loại nội dung</th><th>Ngưỡng</th><th>Hành động</th><th>Trạng thái</th><th className="px-5 text-right">Thao tác</th></tr></thead>
              <tbody className="divide-y divide-rule">
                {rows.map((r) => {
                  const act = actionsMeta[r.action ?? "REVIEW"]
                  return (
                    <tr key={r.id} className="transition-colors hover:bg-snow">
                      <td className="max-w-sm px-5 py-4"><p className="truncate font-semibold text-navy">{r.name ?? r.pattern}</p><p className="mt-0.5 truncate text-xs text-ink-soft">{r.desc ?? `Từ khóa: ${r.pattern}`}</p></td>
                      <td><Pill t={[scopeName(r.scope), "bg-sky text-brand"]} /></td>
                      <td><span className="rounded-full bg-snow px-3 py-1 text-xs font-bold text-navy ring-1 ring-rule">≥ {r.threshold ?? 80}%</span></td>
                      <td><span className={`inline-flex items-center gap-1.5 whitespace-nowrap rounded-full px-3 py-1 text-xs font-bold ${act.tone}`}><Svg c="size-3.5">{act.icon}</Svg>{act.label}</span></td>
                      <td><Pill t={r.active ? ["Đang bật", "bg-mint text-[#12793a]"] : ["Đã tắt", "bg-mist text-ink-soft"]} /></td>
                      <td className="px-5"><div className="relative flex items-center justify-end gap-2">
                        <button onClick={() => setEdit(r)} aria-label={`Sửa ${r.name ?? r.pattern}`} className="grid size-9 place-items-center rounded-full text-ink-soft hover:bg-sky hover:text-brand"><Svg><path d="M4 20h4L19 9l-4-4L4 16v4Z" /><path d="m13 7 4 4" /></Svg></button>
                        <Toggle on={r.active} onChange={() => aactions.toggleRule(r.id)} label={`Bật quy tắc ${r.name ?? r.pattern}`} />
                        <button onClick={() => setMenu(menu === r.id ? null : r.id)} aria-label="Thêm thao tác" aria-expanded={menu === r.id} className="grid size-9 place-items-center rounded-full text-ink-soft hover:bg-mist"><Svg><circle cx="12" cy="5" r="1" /><circle cx="12" cy="12" r="1" /><circle cx="12" cy="19" r="1" /></Svg></button>
                        {menu === r.id && (
                          <div className="absolute right-0 top-11 z-10 w-44 rounded-2xl bg-white p-1.5 text-left shadow-xl ring-1 ring-rule">
                            <button onClick={() => { setEdit(r); setMenu(null) }} className="block w-full rounded-xl px-3 py-2 text-left text-sm hover:bg-mist">Chỉnh sửa</button>
                            <button onClick={() => { aactions.deleteRule(r.id); setMenu(null) }} className="block w-full rounded-xl px-3 py-2 text-left text-sm font-semibold text-danger hover:bg-pink/50">Xóa quy tắc</button>
                          </div>
                        )}
                      </div></td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
        ) : <div className="p-5"><Empty title="Không có quy tắc phù hợp" text="Thử đổi bộ lọc hoặc tạo quy tắc mới." href="#/a/moderation" cta="Xóa bộ lọc" /></div>}

        <div className="flex flex-wrap items-center justify-between gap-3 border-t border-rule px-5 py-4 text-sm">
          <span className="text-ink-soft">Hiển thị {rows.length} trên tổng số {list.length} quy tắc kiểm duyệt</span>
          <div className="flex items-center gap-1.5">
            <button disabled={p === 1} onClick={() => setPage(p - 1)} className="rounded-full border-2 border-rule px-4 py-1.5 font-semibold text-navy hover:border-brand hover:text-brand disabled:opacity-40">Trước</button>
            {Array.from({ length: pages }, (_, i) => i + 1).map((n) => <button key={n} onClick={() => setPage(n)} aria-current={n === p ? "page" : undefined} className={`size-9 rounded-full font-semibold ${n === p ? "bg-brand text-white" : "text-ink-soft hover:bg-mist"}`}>{n}</button>)}
            <button disabled={p === pages} onClick={() => setPage(p + 1)} className="rounded-full border-2 border-rule px-4 py-1.5 font-semibold text-navy hover:border-brand hover:text-brand disabled:opacity-40">Sau</button>
          </div>
        </div>
      </Card>
      <p className="mt-4 text-xs text-ink-soft">Tắt một quy tắc không hoàn tác các kết quả kiểm duyệt trước đó.</p>
      {edit && <RuleForm rule={edit === "new" ? null : edit} onClose={() => setEdit(null)} />}
    </AdminShell>
  )
}

function RuleForm({ rule, onClose }: { rule: Rule | null; onClose: () => void }) {
  const [name, setName] = useState(rule?.name ?? "")
  const [pattern, setPattern] = useState(rule?.pattern ?? "")
  const [scope, setScope] = useState<Scope>(rule?.scope ?? "JOB")
  const [threshold, setThreshold] = useState(rule?.threshold ?? 85)
  const [action, setAction] = useState<RuleAction>(rule?.action ?? "FLAG")
  const [active, setActive] = useState(rule?.active ?? true)
  const [err, setErr] = useState<Record<string, string>>({})
  useEffect(() => {
    const k = (e: KeyboardEvent) => e.key === "Escape" && onClose()
    window.addEventListener("keydown", k)
    return () => window.removeEventListener("keydown", k)
  }, [onClose])
  const save = (e: React.FormEvent) => {
    e.preventDefault()
    const n: Record<string, string> = {}
    if (!name.trim()) n.name = "Vui lòng nhập tên quy tắc."
    if (!pattern.trim()) n.pattern = "Vui lòng nhập ít nhất một từ khóa."
    if (Object.keys(n).length) return setErr(n)
    aactions.saveRule({ id: rule?.id, name: name.trim(), desc: rule?.desc ?? `Từ khóa: ${pattern.trim().split("|").join(", ")}`, pattern: pattern.trim(), scope, threshold, action, active })
    onClose()
  }
  const label = (t: string, req = true) => <span className="mb-2 block text-sm font-semibold text-navy">{t}{req && <span className="text-danger"> *</span>}</span>
  return (
    <div className="fixed inset-0 z-50 grid place-items-center bg-navy/50 p-4 backdrop-blur-sm" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <form onSubmit={save} noValidate role="dialog" aria-modal="true" aria-label={rule ? "Chỉnh sửa quy tắc kiểm duyệt AI" : "Tạo quy tắc kiểm duyệt AI"} className="flex max-h-[92vh] w-full max-w-2xl flex-col overflow-hidden rounded-[28px] bg-white shadow-2xl">
        <div className="flex items-start justify-between gap-4 border-b border-rule px-7 py-5">
          <div><h2 className="font-display text-2xl font-bold text-navy">{rule ? "Chỉnh sửa quy tắc kiểm duyệt AI" : "Tạo quy tắc kiểm duyệt AI"}</h2><p className="mt-1 text-sm text-ink-soft">Thiết lập điều kiện để hệ thống tự động phát hiện nội dung có nguy cơ vi phạm.</p></div>
          <button type="button" onClick={onClose} className="rounded-full border-2 border-rule px-3 py-1 text-sm font-semibold text-ink-soft hover:border-brand hover:text-brand">Đóng</button>
        </div>
        <div className="space-y-6 overflow-y-auto px-7 py-6">
          <label className="block">{label("Tên quy tắc")}<input value={name} onChange={(e) => setName(e.target.value)} placeholder="Phát hiện nội dung gian lận học phí" className={`${areaCls} ${err.name ? "!border-danger" : ""}`} />{err.name && <span className="mt-1 block text-xs text-danger">{err.name}</span>}</label>
          <label className="block">{label("Từ khóa nhận diện")}<input value={pattern} onChange={(e) => setPattern(e.target.value)} placeholder="học phí|chuyển khoản trước|đặt cọc" className={`${areaCls} ${err.pattern ? "!border-danger" : ""}`} />{err.pattern ? <span className="mt-1 block text-xs text-danger">{err.pattern}</span> : <span className="mt-1 block text-xs text-ink-soft">Dùng dấu | để ngăn cách nhiều từ hoặc cụm từ.</span>}</label>
          <div>{label("Loại nội dung")}
            <div role="radiogroup" aria-label="Loại nội dung" className="grid grid-cols-2 gap-1 rounded-2xl bg-mist p-1 text-sm font-semibold sm:grid-cols-5">
              {scopes.map(([k, l]) => <button key={k} type="button" role="radio" aria-checked={scope === k} onClick={() => setScope(k)} className={`rounded-xl px-2 py-2.5 transition-colors ${scope === k ? "bg-white text-brand shadow" : "text-ink-soft hover:text-navy"}`}>{l}</button>)}
            </div>
          </div>
          <div>
            <div className="flex items-center justify-between">{label("Ngưỡng phát hiện")}<span className="mb-2 text-xs text-ink-soft">Độ tin cậy của mô hình AI</span></div>
            <div className="flex items-center gap-4">
              <input type="range" min={50} max={100} value={threshold} onChange={(e) => setThreshold(Number(e.target.value))} aria-label="Ngưỡng phát hiện" className="flex-1 accent-[var(--color-brand)]" />
              <label className="relative w-24"><input type="number" min={50} max={100} value={threshold} onChange={(e) => setThreshold(Math.min(100, Math.max(50, Number(e.target.value) || 50)))} aria-label="Ngưỡng phần trăm" className={`${areaCls} !py-2 !pr-8 text-right font-semibold`} /><span className="absolute right-3 top-1/2 -translate-y-1/2 text-sm text-ink-soft">%</span></label>
            </div>
            <p className="mt-2 text-xs text-ink-soft">Nội dung có điểm số vi phạm dự đoán từ {threshold}% trở lên sẽ kích hoạt hành động xử lý.</p>
          </div>
          <div>{label("Hành động khi phát hiện")}
            <div role="radiogroup" aria-label="Hành động khi phát hiện" className="grid gap-3 sm:grid-cols-3">
              {(Object.keys(actionsMeta) as RuleAction[]).map((k) => {
                const m = actionsMeta[k]
                const sel = action === k
                return (
                  <button key={k} type="button" role="radio" aria-checked={sel} onClick={() => setAction(k)} className={`rounded-2xl border-2 p-4 text-left transition-colors ${sel ? "border-brand bg-sky/60" : "border-rule hover:border-brand/50"}`}>
                    <div className="flex items-center justify-between"><span className={`grid size-8 place-items-center rounded-xl ${m.tone}`}><Svg>{m.icon}</Svg></span><span className={`grid size-4 place-items-center rounded-full border-2 ${sel ? "border-brand" : "border-rule"}`}>{sel && <span className="size-2 rounded-full bg-brand" />}</span></div>
                    <p className="mt-3 text-sm font-semibold text-navy">{m.label}</p><p className="mt-0.5 text-xs text-ink-soft">{m.desc}</p>
                  </button>
                )
              })}
            </div>
          </div>
          <div className="flex items-center justify-between gap-4 rounded-2xl bg-snow p-4 ring-1 ring-rule">
            <div><p className="text-sm font-semibold text-navy">{rule ? "Kích hoạt quy tắc" : "Kích hoạt quy tắc sau khi tạo"}</p><p className="text-xs text-ink-soft">Hệ thống sẽ áp dụng quét tự động ngay lập tức</p></div>
            <Toggle on={active} onChange={setActive} label="Kích hoạt quy tắc" />
          </div>
        </div>
        <div className="flex justify-end gap-3 border-t border-rule bg-snow px-7 py-4">
          <Button type="button" variant="ghost" className="!py-2.5" onClick={onClose}>Hủy</Button>
          <Button type="submit" className="!py-2.5">{rule ? "Lưu thay đổi" : "Tạo quy tắc"}</Button>
        </div>
      </form>
    </div>
  )
}
