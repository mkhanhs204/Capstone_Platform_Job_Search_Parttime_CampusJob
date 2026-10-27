import { useState } from "react"
import { ManagerShell, ReasonModal } from "../../components/manager"
import { Pill, Stars } from "../../components/recruiter"
import { Card } from "../../components/seeker"
import { Button } from "../../components/ui"
import { mactions, useStore } from "../../store"

export default function Reviews() {
  const { manager: m } = useStore()
  const [hide, setHide] = useState<number | null>(null)
  return (
    <ManagerShell active="reviews" title="Đánh giá & nhận xét" intro="Nhà tuyển dụng đánh giá ứng viên sau khi hoàn thành công việc. Ẩn các nhận xét vi phạm quy định.">
      <div className="grid gap-3">
        {m.reviews.map((r) => (
          <Card key={r.id}>
            <div className="flex flex-wrap items-start justify-between gap-2">
              <div><p className="font-display font-bold text-navy">{r.reviewer} → {r.target}</p><p className="text-xs text-ink-soft">{r.at} · {r.reports} báo cáo</p></div>
              <div className="flex items-center gap-2"><Stars value={r.rating} />{r.hidden && <Pill t={["Đã ẩn", "bg-mist text-ink-soft"]} />}</div>
            </div>
            <p className="mt-2 text-sm">{r.comment}</p>
            {r.hideReason && <p className="mt-2 text-xs text-ink-soft">Lý do ẩn: {r.hideReason}</p>}
            <div className="mt-3">{r.hidden ? <Button variant="ghost" className="!px-4 !py-1.5" onClick={() => mactions.setReview(r.id, false, "")}>Hiện lại</Button> : <Button variant="ghost" className="!px-4 !py-1.5" onClick={() => setHide(r.id)}>Ẩn đánh giá</Button>}</div>
          </Card>
        ))}
      </div>
      {hide !== null && <ReasonModal title="Ẩn đánh giá" danger confirm="Ẩn" onClose={() => setHide(null)} onSubmit={(v) => mactions.setReview(hide, true, v)} />}
    </ManagerShell>
  )
}
