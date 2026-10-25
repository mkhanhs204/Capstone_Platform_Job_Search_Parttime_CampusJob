import { useState } from "react"
import { ManagerShell, ReasonModal } from "../../components/manager"
import { Pill, modLabel, payOf } from "../../components/recruiter"
import { Card, Empty } from "../../components/seeker"
import { Button } from "../../components/ui"
import { mactions, useStore, type Mod } from "../../store"

type Item = { key: string; title: string; company: string; cat: string; pay: string; desc: string; req: string; mod: Mod; modNote?: string; created: string }

export default function Jobs() {
  const { recruiter: r, manager: m, admin } = useStore()
  const [f, setF] = useState<"" | Mod>("PENDING")
  const [open, setOpen] = useState<string | null>(null)
  const [ask, setAsk] = useState<null | "REJECTED" | "CHANGES_REQUESTED">(null)

  const items: Item[] = [
    ...r.postings.filter((p) => p.status !== "DRAFT").map((p) => ({ key: `p${p.id}`, title: p.title, company: r.company.name, cat: p.cat, pay: payOf(p), desc: `${p.desc}\n${p.shift} · ${p.days}`, req: p.req, mod: p.mod, modNote: p.modNote, created: p.created })),
    ...m.jobs,
  ]
  const list = items.filter((i) => !f || i.mod === f)
  const cur = items.find((i) => i.key === open)
  const rules = admin.rules.filter((x) => x.active && (x.scope === "ALL" || x.scope === "JOB"))
  const hits = (i: Item) => rules.flatMap((x) => x.pattern.split("|").map((w) => w.trim()).filter(Boolean)).filter((w) => `${i.title} ${i.desc} ${i.req}`.toLowerCase().includes(w.toLowerCase()))

  return (
    <ManagerShell active="jobs" title="Kiểm duyệt tin tuyển dụng" intro="Xem kết quả AI sơ duyệt theo các quy tắc đang bật, sau đó phê duyệt, từ chối hoặc yêu cầu nhà tuyển dụng chỉnh sửa.">
      <div className="mb-5 flex flex-wrap gap-2" role="tablist">
        {([["", "Tất cả"], ["PENDING", "Chờ duyệt"], ["CHANGES_REQUESTED", "Cần chỉnh sửa"], ["APPROVED", "Đã duyệt"], ["REJECTED", "Từ chối"]] as const).map(([k, l]) => (
          <button key={k} onClick={() => setF(k)} aria-pressed={f === k} className={`rounded-full px-4 py-2 text-sm font-semibold ${f === k ? "bg-brand text-white" : "bg-white text-ink-soft hover:text-navy"}`}>{l}</button>
        ))}
      </div>
      {list.length ? (
        <div className="grid gap-3">
          {list.map((i) => {
            const h = hits(i)
            return (
              <Card key={i.key}>
                <div className="flex flex-wrap items-start justify-between gap-3">
                  <div className="min-w-0"><p className="font-display text-lg font-bold text-navy">{i.title}</p><p className="text-sm text-ink-soft">{i.company} · {i.cat} · {i.pay} · {i.created}</p></div>
                  <div className="flex items-center gap-2">{h.length > 0 && <span className="rounded-full bg-pink px-3 py-1 text-xs font-bold text-[#b4235a]">AI: nghi vấn</span>}<Pill t={modLabel[i.mod]} /></div>
                </div>
                <div className="mt-3"><Button variant="ghost" className="!px-4 !py-1.5" onClick={() => setOpen(i.key)}>Xem chi tiết</Button></div>
              </Card>
            )
          })}
        </div>
      ) : <Empty title="Không có tin nào" text="Chưa có tin phù hợp với bộ lọc này." href="#/m/jobs" cta="Làm mới" />}

      {cur && !ask && (() => {
        const h = hits(cur)
        return (
          <div className="fixed inset-0 z-50 grid place-items-center bg-navy/40 p-4" role="dialog" aria-modal="true" aria-label="Chi tiết tin">
            <div className="max-h-[90vh] w-full max-w-xl overflow-y-auto rounded-[28px] bg-white p-6">
              <div className="flex items-start justify-between gap-3"><h2 className="font-display text-xl font-bold text-navy">{cur.title}</h2><button onClick={() => setOpen(null)} className="text-ink-soft" aria-label="Đóng">✕</button></div>
              <p className="mt-1 text-sm text-ink-soft">{cur.company} · {cur.pay}</p>
              <p className="mt-4 whitespace-pre-line text-sm">{cur.desc || "Chưa có mô tả."}</p>
              <p className="mt-3 text-sm"><b>Yêu cầu:</b> {cur.req || "—"}</p>
              <div className={`mt-4 rounded-2xl p-4 text-sm ${h.length ? "bg-pink text-[#b4235a]" : "bg-mint text-[#12793a]"}`}>
                <p className="font-semibold">Kết quả AI sơ duyệt</p>
                <p>{h.length ? `Phát hiện từ khóa theo quy tắc: ${[...new Set(h)].join(", ")}.` : "Không phát hiện vi phạm theo các quy tắc đang bật."}</p>
              </div>
              {cur.modNote && <p className="mt-3 rounded-2xl bg-snow p-3 text-sm"><b>Phản hồi trước đó:</b> {cur.modNote}</p>}
              <div className="mt-5 flex flex-wrap justify-end gap-2">
                <Button variant="ghost" onClick={() => setAsk("CHANGES_REQUESTED")}>Yêu cầu chỉnh sửa</Button>
                <Button variant="ghost" onClick={() => setAsk("REJECTED")}>Từ chối</Button>
                <Button onClick={() => { mactions.decideJob(cur.key, "APPROVED", ""); setOpen(null) }}>Phê duyệt</Button>
              </div>
            </div>
          </div>
        )
      })()}
      {cur && ask && <ReasonModal title={ask === "REJECTED" ? "Từ chối tin" : "Yêu cầu chỉnh sửa"} danger={ask === "REJECTED"} onClose={() => setAsk(null)} onSubmit={(v) => { mactions.decideJob(cur.key, ask, v); setAsk(null); setOpen(null) }} />}
    </ManagerShell>
  )
}
