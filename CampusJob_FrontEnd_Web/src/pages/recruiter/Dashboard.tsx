import { useState } from "react"
import { CandidateModal, Pill, RecruiterShell, candLabel, modLabel } from "../../components/recruiter"
import { Card, Empty } from "../../components/seeker"
import { linkBtn } from "../../components/ui"
import { useStore } from "../../store"

export default function Dashboard() {
  const { recruiter: r, user } = useStore()
  const [open, setOpen] = useState<number | null>(null)
  const openJobs = r.postings.filter((p) => p.status === "OPEN")
  const pending = r.cands.filter((c) => c.status === "PENDING")
  const stats = [
    ["Tin đang tuyển", openJobs.length, "bg-sky text-brand"],
    ["Hồ sơ chờ xử lý", pending.length, "bg-butter text-[#8a6a00]"],
    ["Lượt đăng tin thường", r.quota.normal, "bg-mint text-[#12793a]"],
    ["Lượt đăng tin khẩn", r.quota.urgent, "bg-pink text-[#b4235a]"],
  ] as const
  const lowQuota = r.quota.normal < 2

  return (
    <RecruiterShell active="dash" title={`Chào ${user?.name.split(" ").pop()}`} intro="Tổng quan hoạt động tuyển dụng của cửa hàng bạn." action={<a href="#/r/new" className={linkBtn("accent")}>Đăng tin mới</a>}>
      <div className="grid grid-cols-2 gap-4 lg:grid-cols-4">
        {stats.map(([l, v, c]) => (
          <div key={l} className={`rounded-[28px] p-5 ${c}`}>
            <p className="font-display text-4xl font-extrabold">{v}</p>
            <p className="mt-1 text-sm font-medium">{l}</p>
          </div>
        ))}
      </div>

      {lowQuota && (
        <p className="mt-5 flex flex-wrap items-center justify-between gap-3 rounded-2xl bg-sun/40 px-5 py-3 text-sm font-semibold text-navy">
          Bạn sắp hết lượt đăng tin thường.
          <a href="#/r/packages" className="text-brand underline underline-offset-4">Xem gói đăng tin →</a>
        </p>
      )}

      <div className="mt-6 grid gap-6 xl:grid-cols-2">
        <Card title="Hồ sơ cần xử lý" aside={<a href="#/r/candidates" className="text-sm font-semibold text-brand hover:underline">Tất cả</a>}>
          {pending.length ? (
            <ul className="divide-y divide-rule">
              {pending.slice(0, 5).map((c) => (
                <li key={c.id}>
                  <button onClick={() => setOpen(c.id)} className="flex w-full items-center justify-between gap-3 py-3 text-left hover:text-brand">
                    <span className="min-w-0">
                      <span className="block truncate font-semibold">{c.name}</span>
                      <span className="block truncate text-xs text-ink-soft">{r.postings.find((p) => p.id === c.jobId)?.title} · {c.applied}</span>
                    </span>
                    <Pill t={candLabel[c.status]} />
                  </button>
                </li>
              ))}
            </ul>
          ) : (
            <p className="text-sm text-ink-soft">Không có hồ sơ nào đang chờ.</p>
          )}
        </Card>

        <Card title="Tin tuyển dụng" aside={<a href="#/r/jobs" className="text-sm font-semibold text-brand hover:underline">Quản lý</a>}>
          {r.postings.length ? (
            <ul className="divide-y divide-rule">
              {r.postings.slice(0, 5).map((p) => (
                <li key={p.id} className="flex items-center justify-between gap-3 py-3">
                  <a href={`#/r/job/${p.id}`} className="min-w-0 hover:text-brand">
                    <span className="block truncate font-semibold">{p.title}</span>
                    <span className="block text-xs text-ink-soft">{r.cands.filter((c) => c.jobId === p.id).length} ứng viên</span>
                  </a>
                  {p.status === "OPEN" ? <Pill t={modLabel[p.mod]} /> : <span className="text-xs font-semibold text-ink-soft">{p.status === "DRAFT" ? "Bản nháp" : "Đã đóng"}</span>}
                </li>
              ))}
            </ul>
          ) : (
            <Empty title="Chưa có tin nào" text="Đăng tin đầu tiên để bắt đầu nhận hồ sơ." href="#/r/new" cta="Đăng tin →" />
          )}
        </Card>
      </div>
      {open !== null && <CandidateModal id={open} onClose={() => setOpen(null)} />}
    </RecruiterShell>
  )
}
