import { useState } from "react"
import { CandidateModal, Pill, RecruiterShell, candLabel, matchAI, modLabel, payOf, postLabel } from "../../components/recruiter"
import { Card, Empty, areaCls } from "../../components/seeker"
import { Button, Field } from "../../components/ui"
import { ractions, useStore, type CandStatus } from "../../store"

export default function RJobDetail({ id }: { id: number }) {
  const { recruiter: r } = useStore()
  const p = r.postings.find((x) => x.id === id)
  const [open, setOpen] = useState<number | null>(null)
  const [st, setSt] = useState<"ALL" | CandStatus>("ALL")
  const [nc, setNc] = useState({ name: "", value: "", required: false })
  const [ai, setAi] = useState<"idle" | "run" | "done">("idle")
  const [onlyMatch, setOnlyMatch] = useState(false)

  if (!p) return <RecruiterShell active="jobs" title="Không tìm thấy tin"><a href="#/r/jobs" className="font-semibold text-brand">← Quay lại danh sách</a></RecruiterShell>

  const all = r.cands.filter((c) => c.jobId === id)
  const res = new Map(all.map((c) => [c.id, matchAI(c, p.criteria)]))
  let list = all.filter((c) => st === "ALL" || c.status === st)
  if (ai === "done" && onlyMatch) list = list.filter((c) => res.get(c.id)!.match)

  const saveCrit = (criteria: typeof p.criteria) => { ractions.savePosting({ ...p, criteria }, false); setAi("idle") }
  const addCrit = () => {
    if (!nc.name.trim() || !nc.value.trim()) return
    saveCrit([...p.criteria, { id: Date.now(), name: nc.name.trim(), value: nc.value.trim(), required: nc.required }])
    setNc({ name: "", value: "", required: false })
  }
  const run = () => { setAi("run"); setTimeout(() => setAi("done"), 900) }

  return (
    <RecruiterShell active="jobs" title={p.title} intro={`${p.cat} · ${p.district} · ${payOf(p)} · ${p.shift || "Chưa có ca"}`} action={<a href={`#/r/edit/${p.id}`} className="rounded-full border-2 border-navy/15 bg-white px-5 py-2 text-sm font-semibold hover:border-brand hover:text-brand">Chỉnh sửa tin</a>}>
      <div className="mb-6 flex flex-wrap gap-2">
        <Pill t={postLabel[p.status]} />
        {p.status === "OPEN" && <Pill t={modLabel[p.mod]} />}
        {p.hidden && <span className="rounded-full bg-mist px-3 py-1 text-xs font-bold text-ink-soft">Đang ẩn</span>}
        {p.urgent && <span className="rounded-full bg-sun px-3 py-1 text-xs font-bold text-navy">Tuyển gấp</span>}
        <a href="#/r/jobs" className="ml-auto text-sm font-semibold text-brand hover:underline">← Danh sách tin</a>
      </div>

      {p.modNote && (p.mod === "CHANGES_REQUESTED" || p.mod === "REJECTED") && <p className="mb-6 rounded-2xl bg-peach px-5 py-3 text-sm"><b>Phản hồi từ quản lý:</b> {p.modNote}</p>}
      <div className="space-y-6">
        <Card title="Tiêu chí tuyển dụng riêng" aside={<Button className="!px-5 !py-2" disabled={!p.criteria.length || !all.length || ai === "run"} onClick={run}>{ai === "run" ? "Đang phân tích…" : "Lọc ứng viên bằng AI"}</Button>}>
          {p.criteria.length ? (
            <ul className="mb-4 flex flex-wrap gap-2">
              {p.criteria.map((k) => (
                <li key={k.id} className="flex items-center gap-2 rounded-full bg-sky py-1.5 pl-4 pr-2 text-sm font-medium text-brand">
                  {k.name} <span className="text-xs opacity-70">“{k.value}”{k.required ? " · bắt buộc" : ""}</span>
                  <button aria-label={`Xóa ${k.name}`} onClick={() => saveCrit(p.criteria.filter((x) => x.id !== k.id))} className="grid size-6 place-items-center rounded-full bg-white text-xs hover:text-danger">✕</button>
                </li>
              ))}
            </ul>
          ) : <p className="mb-4 text-sm text-ink-soft">Chưa có tiêu chí. Thêm từ khóa để AI đối chiếu với hồ sơ ứng viên.</p>}
          <div className="grid gap-3 sm:grid-cols-[1fr_1fr_auto_auto] sm:items-end">
            <Field label="Tên tiêu chí" value={nc.name} onChange={(e) => setNc({ ...nc, name: e.target.value })} />
            <Field label="Từ khóa cần khớp" value={nc.value} onChange={(e) => setNc({ ...nc, value: e.target.value })} />
            <label className="flex items-center gap-2 pb-3 text-sm"><input type="checkbox" checked={nc.required} onChange={(e) => setNc({ ...nc, required: e.target.checked })} className="size-4 accent-[var(--color-brand)]" />Bắt buộc</label>
            <Button variant="ghost" onClick={addCrit}>Thêm</Button>
          </div>
        </Card>

        <Card title={`Ứng viên (${all.length})`} aside={ai === "done" && <label className="flex items-center gap-2 text-sm font-medium"><input type="checkbox" checked={onlyMatch} onChange={(e) => setOnlyMatch(e.target.checked)} className="size-4 accent-[var(--color-brand)]" />Chỉ hiện hồ sơ phù hợp</label>}>
          <div className="mb-4 flex flex-wrap gap-2">
            {(["ALL", "PENDING", "OFFERED", "ACCEPTED", "COMPLETED", "REJECTED", "NO_SHOW"] as const).map((k) => (
              <button key={k} aria-pressed={st === k} onClick={() => setSt(k)} className={`rounded-full px-4 py-1.5 text-xs font-semibold ${st === k ? "bg-navy text-white" : "bg-mist text-ink-soft hover:text-brand"}`}>{k === "ALL" ? "Tất cả" : candLabel[k][0]}</button>
            ))}
          </div>
          {list.length ? (
            <ul className="divide-y divide-rule">
              {list.map((c) => {
                const m = res.get(c.id)!
                return (
                  <li key={c.id} className="py-4">
                    <div className="flex flex-wrap items-center justify-between gap-3">
                      <button onClick={() => setOpen(c.id)} className="min-w-0 text-left hover:text-brand">
                        <span className="block font-semibold">{c.name}</span>
                        <span className="block text-xs text-ink-soft">{c.school} · {c.major} · nộp {c.applied}</span>
                      </button>
                      <div className="flex items-center gap-2">
                        {ai === "done" && <span className={`rounded-full px-3 py-1 text-xs font-bold ${m.match ? "bg-mint text-[#12793a]" : "bg-mist text-ink-soft"}`}>{m.match ? "Phù hợp" : "Chưa phù hợp"}</span>}
                        <Pill t={candLabel[c.status]} />
                      </div>
                    </div>
                    {ai === "done" && (
                      <p className="mt-2 text-xs text-ink-soft">
                        {m.rows.map((x) => `${x.ok ? "✓" : "✗"} ${x.k.name}`).join("   ")}
                      </p>
                    )}
                  </li>
                )
              })}
            </ul>
          ) : <Empty title="Chưa có ứng viên" text="Hồ sơ sinh viên nộp vào tin này sẽ hiển thị tại đây." href="#/r/jobs" cta="← Danh sách tin" />}
          {ai === "done" && <p className="mt-4 text-xs text-ink-soft">Kết quả AI chỉ mang tính gợi ý dựa trên từ khóa; quyết định cuối cùng thuộc về bạn.</p>}
        </Card>

        <Card title="Nội dung tin">
          <p className="whitespace-pre-line text-sm leading-relaxed">{p.desc || "Chưa có mô tả."}</p>
          {p.req && <><p className="mt-4 text-sm font-semibold">Yêu cầu</p><p className="whitespace-pre-line text-sm text-ink-soft">{p.req}</p></>}
          <p className="mt-4 text-sm text-ink-soft">{p.address} · {p.days || "—"} · {p.slots} vị trí · hạn {p.deadline || "chưa đặt"}</p>
        </Card>
      </div>
      {open !== null && <CandidateModal id={open} onClose={() => setOpen(null)} />}
    </RecruiterShell>
  )
}
