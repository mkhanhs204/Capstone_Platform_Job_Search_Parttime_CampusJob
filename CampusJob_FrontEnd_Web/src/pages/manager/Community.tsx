import { useState } from "react"
import { ManagerShell, ReasonModal } from "../../components/manager"
import { Pill } from "../../components/recruiter"
import { Card, Empty } from "../../components/seeker"
import { Button } from "../../components/ui"
import { mactions, useStore, type Community } from "../../store"

const vis: Record<Community["vis"], [string, string]> = { VISIBLE: ["Đang hiển thị", "bg-mint text-[#12793a]"], HIDDEN: ["Đã ẩn", "bg-mist text-ink-soft"], PENDING_REVIEW: ["Chờ kiểm duyệt", "bg-butter text-[#8a6a00]"] }

export default function CommunityPage() {
  const { manager: m } = useStore()
  const [f, setF] = useState<"" | Community["vis"]>("PENDING_REVIEW")
  const [hide, setHide] = useState<number | null>(null)
  const list = m.community.filter((c) => !f || c.vis === f)
  return (
    <ManagerShell active="community" title="Kiểm duyệt cộng đồng" intro="Bài viết và bình luận bị báo cáo. Nội dung bị ẩn cần có lý do được lưu lại.">
      <div className="mb-5 flex flex-wrap gap-2">
        {([["", "Tất cả"], ["PENDING_REVIEW", "Chờ kiểm duyệt"], ["VISIBLE", "Đang hiển thị"], ["HIDDEN", "Đã ẩn"]] as const).map(([k, l]) => <button key={k} onClick={() => setF(k)} aria-pressed={f === k} className={`rounded-full px-4 py-2 text-sm font-semibold ${f === k ? "bg-brand text-white" : "border border-slate-200/90 bg-white text-ink-soft hover:text-navy"}`}>{l}</button>)}
      </div>
      {list.length ? (
        <div className="grid gap-3">
          {list.map((c) => (
            <Card key={c.id}>
              <div className="flex flex-wrap items-center justify-between gap-2"><p className="text-xs font-semibold text-ink-soft">{c.kind === "POST" ? "Bài viết" : "Bình luận"} · {c.author} · {c.at} · {c.reports} báo cáo ({c.reasons.join(", ")})</p><Pill t={vis[c.vis]} /></div>
              <p className="mt-2 text-sm">{c.text}</p>
              {c.hideReason && <p className="mt-2 text-xs text-ink-soft">Lý do ẩn: {c.hideReason}</p>}
              <div className="mt-3 flex gap-2">
                {c.vis !== "HIDDEN" && <Button variant="ghost" className="!px-4 !py-1.5" onClick={() => setHide(c.id)}>Ẩn nội dung</Button>}
                {c.vis !== "VISIBLE" && <Button variant="ghost" className="!px-4 !py-1.5" onClick={() => mactions.setVis(c.id, "VISIBLE", "")}>{c.vis === "HIDDEN" ? "Hiện lại" : "Giữ nguyên, hợp lệ"}</Button>}
              </div>
            </Card>
          ))}
        </div>
      ) : <Empty title="Không có nội dung" text="Không có nội dung nào trong mục này." href="/community" cta="Xem trang cộng đồng" />}
      {hide !== null && <ReasonModal title="Ẩn nội dung" danger confirm="Ẩn nội dung" onClose={() => setHide(null)} onSubmit={(v) => mactions.setVis(hide, "HIDDEN", v)} />}
    </ManagerShell>
  )
}
