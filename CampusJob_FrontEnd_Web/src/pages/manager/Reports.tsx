import { useState } from "react"
import { ManagerShell } from "../../components/manager"
import { Pill } from "../../components/recruiter"
import { Card, Empty, Modal, areaCls } from "../../components/seeker"
import { Button } from "../../components/ui"
import { mactions, useStore, type VReport } from "../../store"

const st: Record<VReport["status"], [string, string]> = { PENDING: ["Chờ xử lý", "bg-butter text-[#8a6a00]"], RESOLVED: ["Đã xử lý", "bg-mint text-[#12793a]"], REJECTED: ["Đã từ chối", "bg-mist text-ink-soft"] }
const typeLabel = { USER: "Người dùng", JOB: "Tin tuyển dụng", POST: "Bài viết", COMMENT: "Bình luận", REVIEW: "Đánh giá" }
const actionsList = ["Cảnh cáo đối tượng", "Gỡ/ẩn nội dung", "Chặn tài khoản"]

export default function Reports() {
  const { manager: m } = useStore()
  const [f, setF] = useState<"" | VReport["status"]>("PENDING")
  const [id, setId] = useState<number | null>(null)
  const [accept, setAccept] = useState(true)
  const [action, setAction] = useState(actionsList[0])
  const [reason, setReason] = useState("")
  const [err, setErr] = useState("")
  const list = m.reports.filter((r) => !f || r.status === f)
  const cur = m.reports.find((r) => r.id === id)
  const close = () => { setId(null); setReason(""); setErr(""); setAccept(true) }
  const submit = () => {
    if (!reason.trim()) return setErr("Vui lòng nhập kết luận xử lý.")
    mactions.handleReport(cur!.id, accept, action, reason.trim())
    close()
  }
  return (
    <ManagerShell active="reports" title="Báo cáo vi phạm" intro="Xem xét báo cáo từ người dùng, đưa ra kết luận và biện pháp xử lý.">
      <div className="mb-5 flex flex-wrap gap-2">
        {([["", "Tất cả"], ["PENDING", "Chờ xử lý"], ["RESOLVED", "Đã xử lý"], ["REJECTED", "Đã từ chối"]] as const).map(([k, l]) => <button key={k} onClick={() => setF(k)} aria-pressed={f === k} className={`rounded-full px-4 py-2 text-sm font-semibold ${f === k ? "bg-brand text-white" : "bg-white text-ink-soft hover:text-navy"}`}>{l}</button>)}
      </div>
      {list.length ? (
        <div className="grid gap-3">
          {list.map((r) => (
            <Card key={r.id}>
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div className="min-w-0"><p className="text-xs font-semibold text-ink-soft">{r.code} · {typeLabel[r.type]} · {r.at}</p><p className="font-display font-bold text-navy">{r.target}</p><p className="text-sm text-ink-soft">Lý do: {r.reason} · Người báo cáo: {r.reporter}</p></div>
                <Pill t={st[r.status]} />
              </div>
              <div className="mt-3"><Button variant="ghost" className="!px-4 !py-1.5" onClick={() => setId(r.id)}>{r.status === "PENDING" ? "Xem & xử lý" : "Xem chi tiết"}</Button></div>
            </Card>
          ))}
        </div>
      ) : <Empty title="Không có báo cáo" text="Chưa có báo cáo nào trong mục này." href="#/m/reports" cta="Xem tất cả" />}
      {cur && (
        <Modal title={`Báo cáo ${cur.code}`} onClose={close}>
          <p className="text-sm"><b>Đối tượng:</b> {cur.target} ({typeLabel[cur.type]})</p>
          <p className="mt-1 text-sm"><b>Người báo cáo:</b> {cur.reporter} · {cur.at}</p>
          <p className="mt-3 rounded-2xl bg-snow p-3 text-sm"><b>{cur.reason}.</b> {cur.detail}</p>
          {cur.status !== "PENDING" ? <p className="mt-3 rounded-2xl bg-mint p-3 text-sm"><b>Kết luận:</b> {cur.outcome}</p> : (
            <>
              <div role="radiogroup" className="mt-4 grid grid-cols-2 gap-2">
                {[[true, "Báo cáo hợp lệ"], [false, "Từ chối báo cáo"]].map(([v, l]) => <label key={String(l)} className={`cursor-pointer rounded-2xl border-2 px-4 py-2 text-center text-sm font-semibold ${accept === v ? "border-brand bg-sky" : "border-rule"}`}><input type="radio" className="sr-only" checked={accept === v} onChange={() => setAccept(v as boolean)} />{l as string}</label>)}
              </div>
              {accept && <label className="mt-3 block"><span className="mb-1.5 block text-sm font-semibold">Biện pháp xử lý</span><select value={action} onChange={(e) => setAction(e.target.value)} className={areaCls}>{actionsList.map((a) => <option key={a}>{a}</option>)}</select></label>}
              <label className="mt-3 block"><span className="mb-1.5 block text-sm font-semibold">Kết luận *</span><textarea rows={3} value={reason} onChange={(e) => setReason(e.target.value)} className={areaCls} /></label>
              {err && <p role="alert" className="mt-2 text-xs text-danger">{err}</p>}
              <div className="mt-5 flex justify-end gap-3"><Button variant="ghost" onClick={close}>Hủy</Button><Button onClick={submit}>Xác nhận</Button></div>
            </>
          )}
        </Modal>
      )}
    </ManagerShell>
  )
}
