import { useEffect, useState } from "react"
import { JobCard } from "../../components/JobCard"
import { Card, Empty, Modal, SeekerShell } from "../../components/seeker"
import { Button } from "../../components/ui"
import { jobs, payText, type Job } from "../../data"
import { actions, useStore, type AppStatus } from "../../store"

const tone: Record<AppStatus, string> = {
  "Đã gửi": "bg-sky text-brand",
  "Đã xem hồ sơ": "bg-lilac text-[#5b34c9]",
  "Mời phỏng vấn": "bg-butter text-[#8a6a00]",
  "Đã nhận": "bg-mint text-[#12793a]",
  "Không phù hợp": "bg-pink text-[#b4235a]",
  "Đã rút": "bg-mist text-ink-soft",
}

export default function Applications({ initialTab }: { initialTab: "applied" | "saved" }) {
  const { apps, saved, savedItems } = useStore()
  const [tab, setTab] = useState(initialTab)
  const [wd, setWd] = useState<number | null>(null)

  useEffect(() => {
    actions.fetchSavedJobs()
  }, [])

  const savedJobs: Job[] = saved
    .map((id) => {
      const mock = jobs.find((j) => j.id === id)
      if (mock) return mock
      const serverItem = savedItems.find((s) => Number(s.jobId) === id)
      if (serverItem) {
        return {
          id: Number(serverItem.jobId),
          title: serverItem.title,
          company: serverItem.companyName,
          cat: "Việc làm",
          district: serverItem.address.split(",")[0] || "Hà Nội",
          minPay: serverItem.salaryPerHour || 25000,
          maxPay: serverItem.salaryPerHour || 30000,
          unit: "giờ" as const,
          shift: "Linh hoạt",
          shiftType: "Part-time",
          time: "Ca linh hoạt",
          days: "Thỏa thuận",
          address: serverItem.address,
          desc: "",
          req: "",
          urgent: serverItem.urgent,
          posted: new Date(serverItem.savedAtUtc).toLocaleDateString("vi-VN"),
          slots: 1,
        }
      }
      return null
    })
    .filter((j): j is Job => j !== null)

  return (
    <SeekerShell active="applications" title="Ứng tuyển & Đã lưu" intro="Theo dõi trạng thái hồ sơ và quay lại những tin bạn đã đánh dấu.">
      <div role="tablist" className="mb-6 flex gap-2">
        {([["applied", `Đã ứng tuyển (${apps.length})`], ["saved", `Đã lưu (${savedJobs.length})`]] as const).map(([k, l]) => (
          <button key={k} role="tab" aria-selected={tab === k} onClick={() => setTab(k)} className={`rounded-full px-5 py-2 text-sm font-semibold transition-colors ${tab === k ? "bg-navy text-white" : "bg-white text-ink-soft hover:text-brand"}`}>
            {l}
          </button>
        ))}
      </div>

      {tab === "applied" &&
        (apps.length ? (
          <ul className="space-y-4">
            {apps.map((a) => {
              const j = jobs.find((x) => x.id === a.jobId)
              if (!j) return null
              const active = a.status !== "Đã rút" && a.status !== "Không phù hợp" && a.status !== "Đã nhận"
              return (
                <li key={a.jobId}>
                  <Card className="!p-5">
                    <div className="flex flex-wrap items-start justify-between gap-3">
                      <div>
                        <a href={`#/job/${j.id}`} className="font-display text-lg font-semibold hover:text-brand">{j.title}</a>
                        <p className="text-sm text-ink-soft">{j.company} · {j.district} · {payText(j)}</p>
                      </div>
                      <span className={`rounded-full px-3 py-1 text-xs font-bold ${tone[a.status]}`}>{a.status}</span>
                    </div>
                    <div className="mt-4 flex flex-wrap items-center gap-x-6 gap-y-2 text-sm text-ink-soft">
                      <span>Nộp ngày {a.at}</span>
                      <span>CV: {a.cv}</span>
                      {a.status === "Mời phỏng vấn" && <span className="font-semibold text-[#8a6a00]">Nhà tuyển dụng đang chờ bạn xác nhận lịch</span>}
                      {active && <button onClick={() => setWd(j.id)} className="ml-auto font-semibold text-danger hover:underline">Rút hồ sơ</button>}
                    </div>
                  </Card>
                </li>
              )
            })}
          </ul>
        ) : (
          <Empty title="Bạn chưa ứng tuyển vị trí nào" text="Tìm một ca làm khớp lịch và gửi hồ sơ chỉ với vài thao tác." href="#/jobs" cta="Khám phá việc làm →" />
        ))}

      {tab === "saved" &&
        (savedJobs.length ? (
          <ul className="grid gap-4 md:grid-cols-2">
            {savedJobs.map((j) => (
              <li key={j.id}>
                <JobCard j={j} />
                <button onClick={() => actions.toggleSave(j.id)} className="mt-2 pl-3 text-sm font-semibold text-danger hover:underline">Bỏ lưu</button>
              </li>
            ))}
          </ul>
        ) : (
          <Empty title="Chưa có tin nào được lưu" text="Nhấn “Lưu tin” trên trang chi tiết để xem lại sau." href="#/jobs" cta="Xem việc làm →" />
        ))}

      {wd !== null && (
        <Modal title="Rút hồ sơ ứng tuyển" onClose={() => setWd(null)}>
          <p className="text-ink-soft">Nhà tuyển dụng sẽ không còn xem xét hồ sơ của bạn cho vị trí này.</p>
          <div className="mt-6 flex justify-end gap-3">
            <Button variant="ghost" onClick={() => setWd(null)}>Giữ lại</Button>
            <Button onClick={() => { actions.withdraw(wd); setWd(null) }}>Xác nhận rút</Button>
          </div>
        </Modal>
      )}
    </SeekerShell>
  )
}
