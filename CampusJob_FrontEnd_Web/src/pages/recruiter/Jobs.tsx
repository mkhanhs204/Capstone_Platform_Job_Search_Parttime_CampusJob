import { useState } from "react"
import { Pill, RecruiterShell, modLabel, payOf, postLabel } from "../../components/recruiter"
import { Card, Empty, Modal } from "../../components/seeker"
import { Button, linkBtn } from "../../components/ui"
import { ractions, useStore, type PostStatus } from "../../store"

export default function RJobs() {
  const { recruiter: r } = useStore()
  const [f, setF] = useState<"ALL" | PostStatus>("ALL")
  const [closing, setClosing] = useState<number | null>(null)
  const list = r.postings.filter((p) => f === "ALL" || p.status === f)

  return (
    <RecruiterShell active="jobs" title="Tin tuyển dụng" intro="Tạo, chỉnh sửa, ẩn hoặc đóng tin. Tin mới được kiểm duyệt trước khi hiển thị cho sinh viên." action={<a href="#/r/new" className={linkBtn("accent")}>Đăng tin mới</a>}>
      <div className="mb-6 flex flex-wrap gap-2">
        {([["ALL", "Tất cả"], ["OPEN", "Đang tuyển"], ["DRAFT", "Bản nháp"], ["CLOSED", "Đã đóng"]] as const).map(([k, l]) => (
          <button key={k} aria-pressed={f === k} onClick={() => setF(k)} className={`rounded-full px-5 py-2 text-sm font-semibold ${f === k ? "bg-navy text-white" : "bg-white text-ink-soft hover:text-brand"}`}>{l}</button>
        ))}
      </div>
      {list.length ? (
        <ul className="space-y-4">
          {list.map((p) => {
            const n = r.cands.filter((c) => c.jobId === p.id)
            return (
              <li key={p.id}>
                <Card className="!p-5">
                  <div className="flex flex-wrap items-start justify-between gap-3">
                    <div className="min-w-0">
                      <a href={`#/r/job/${p.id}`} className="font-display text-lg font-semibold hover:text-brand">{p.title}</a>
                      <p className="text-sm text-ink-soft">{p.cat} · {p.district} · {payOf(p)} · {p.slots} vị trí</p>
                    </div>
                    <div className="flex flex-wrap gap-2">
                      {p.urgent && <span className="rounded-full bg-sun px-3 py-1 text-xs font-bold text-navy">Tuyển gấp</span>}
                      <Pill t={postLabel[p.status]} />
                      {p.status === "OPEN" && <Pill t={modLabel[p.mod]} />}
                      {p.hidden && <span className="rounded-full bg-mist px-3 py-1 text-xs font-bold text-ink-soft">Đang ẩn</span>}
                    </div>
                  </div>
                  <div className="mt-4 flex flex-wrap items-center gap-x-5 gap-y-2 text-sm">
                    <span className="text-ink-soft">{n.length} ứng viên · {n.filter((c) => c.status === "PENDING").length} chờ xử lý</span>
                    <span className="ml-auto flex gap-4 font-semibold">
                      <a href={`#/r/job/${p.id}`} className="text-brand hover:underline">Ứng viên</a>
                      <a href={`#/r/edit/${p.id}`} className="text-brand hover:underline">Chỉnh sửa</a>
                      {p.status === "OPEN" && <button onClick={() => ractions.hide(p.id)} className="text-ink-soft hover:text-brand">{p.hidden ? "Hiện lại" : "Ẩn tin"}</button>}
                      {p.status === "OPEN" && <button onClick={() => setClosing(p.id)} className="text-danger hover:underline">Đóng tin</button>}
                    </span>
                  </div>
                </Card>
              </li>
            )
          })}
        </ul>
      ) : (
        <Empty title="Không có tin nào" text="Thử đổi bộ lọc hoặc đăng tin mới." href="#/r/new" cta="Đăng tin mới →" />
      )}
      {closing !== null && (
        <Modal title="Đóng tin tuyển dụng" onClose={() => setClosing(null)}>
          <p className="text-ink-soft">Tin sẽ ngừng nhận hồ sơ mới. Lượt đăng đã dùng không được hoàn lại.</p>
          <div className="mt-6 flex justify-end gap-3">
            <Button variant="ghost" onClick={() => setClosing(null)}>Giữ lại</Button>
            <Button onClick={() => { ractions.close(closing); setClosing(null) }}>Đóng tin</Button>
          </div>
        </Modal>
      )}
    </RecruiterShell>
  )
}
