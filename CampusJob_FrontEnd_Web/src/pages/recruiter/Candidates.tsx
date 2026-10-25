import { useState } from "react"
import { CandidateModal, Pill, RecruiterShell, candLabel } from "../../components/recruiter"
import { Card, Empty, areaCls } from "../../components/seeker"
import { useStore, type CandStatus } from "../../store"

export default function Candidates() {
  const { recruiter: r } = useStore()
  const [st, setSt] = useState<"ALL" | CandStatus>("ALL")
  const [job, setJob] = useState(0)
  const [open, setOpen] = useState<number | null>(null)
  const list = r.cands.filter((c) => (st === "ALL" || c.status === st) && (!job || c.jobId === job))

  return (
    <RecruiterShell active="candidates" title="Ứng viên" intro="Tất cả hồ sơ ứng tuyển vào các tin của bạn.">
      <div className="mb-5 flex flex-wrap items-center gap-2">
        {(["ALL", "PENDING", "OFFERED", "ACCEPTED", "COMPLETED", "REJECTED", "NO_SHOW"] as const).map((k) => (
          <button key={k} aria-pressed={st === k} onClick={() => setSt(k)} className={`rounded-full px-4 py-1.5 text-sm font-semibold ${st === k ? "bg-navy text-white" : "bg-white text-ink-soft hover:text-brand"}`}>{k === "ALL" ? "Tất cả" : candLabel[k][0]}</button>
        ))}
        <select aria-label="Lọc theo tin" value={job} onChange={(e) => setJob(Number(e.target.value))} className={`${areaCls} !w-auto !py-1.5 text-sm sm:ml-auto`}>
          <option value={0}>Mọi tin tuyển dụng</option>
          {r.postings.filter((p) => p.status !== "DRAFT").map((p) => <option key={p.id} value={p.id}>{p.title}</option>)}
        </select>
      </div>
      {list.length ? (
        <ul className="space-y-3">
          {list.map((c) => (
            <li key={c.id}>
              <Card className="!p-5">
                <button onClick={() => setOpen(c.id)} className="flex w-full flex-wrap items-center justify-between gap-3 text-left">
                  <span className="min-w-0">
                    <span className="block font-semibold hover:text-brand">{c.name}</span>
                    <span className="block text-sm text-ink-soft">{c.school} · {r.postings.find((p) => p.id === c.jobId)?.title}</span>
                  </span>
                  <span className="flex items-center gap-3">
                    {c.review && <span className="text-sm font-semibold text-[#b88700]">★ {c.review.rating}</span>}
                    <Pill t={candLabel[c.status]} />
                  </span>
                </button>
              </Card>
            </li>
          ))}
        </ul>
      ) : <Empty title="Không có ứng viên" text="Thử đổi bộ lọc trạng thái hoặc tin tuyển dụng." href="#/r/jobs" cta="Xem tin tuyển dụng →" />}
      {open !== null && <CandidateModal id={open} onClose={() => setOpen(null)} />}
    </RecruiterShell>
  )
}
