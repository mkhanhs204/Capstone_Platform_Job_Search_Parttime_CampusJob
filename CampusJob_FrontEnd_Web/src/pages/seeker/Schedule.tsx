import { useEffect, useState } from "react"
import { Card, Modal, SeekerShell } from "../../components/seeker"
import { Button, Field } from "../../components/ui"
import { actions, DAYS, SLOTS, useStore } from "../../store"
import { getErrorMessage, jobsApi, type MatchingJobDto } from "../../api"

const hours: Record<string, string> = { Sáng: "07:00 – 12:00", Chiều: "12:00 – 17:00", Tối: "17:00 – 22:00" }

export default function Schedule() {
  const { busy, scheduleOverview } = useStore()
  const [saved, setSaved] = useState(false)
  const [openAddDate, setOpenAddDate] = useState(false)
  const [newDate, setNewDate] = useState({
    busyDate: new Date().toISOString().split("T")[0],
    startTime: "08:00",
    endTime: "11:30",
    note: "",
  })
  const [adding, setAdding] = useState(false)
  const [addError, setAddError] = useState("")

  const [matchingJobs, setMatchingJobs] = useState<MatchingJobDto[]>([])
  const [loadingMatches, setLoadingMatches] = useState(false)
  const [matchError, setMatchError] = useState("")

  const loadMatchingJobs = async () => {
    setLoadingMatches(true)
    setMatchError("")
    try {
      const data = await jobsApi.getMatchingJobs(6)
      setMatchingJobs(data)
    } catch (err) {
      console.warn("Failed to load matching jobs:", err)
      setMatchError("Không thể tải danh sách việc làm phù hợp lúc này.")
    } finally {
      setLoadingMatches(false)
    }
  }

  useEffect(() => {
    actions.fetchSchedule()
    loadMatchingJobs()
  }, [])

  const free = (d: string, s: string) => !busy.includes(`${d}-${s}`)
  const freeCount = DAYS.length * SLOTS.length - busy.length

  const flash = () => {
    setSaved(true)
    setTimeout(() => setSaved(false), 1600)
    // Tự động quét lại việc phù hợp khi lịch rảnh thay đổi
    loadMatchingJobs()
  }

  const handleAddSpecificDate = async (e: React.FormEvent) => {
    e.preventDefault()
    setAddError("")
    if (!newDate.busyDate) return setAddError("Vui lòng chọn ngày bận.")
    if (!newDate.startTime || !newDate.endTime) return setAddError("Vui lòng nhập khung giờ bận.")

    setAdding(true)
    try {
      await actions.addSpecificBusyDate({
        busyDate: newDate.busyDate,
        startTime: newDate.startTime.length === 5 ? `${newDate.startTime}:00` : newDate.startTime,
        endTime: newDate.endTime.length === 5 ? `${newDate.endTime}:00` : newDate.endTime,
        note: newDate.note.trim() || undefined,
      })
      setOpenAddDate(false)
      setNewDate({
        busyDate: new Date().toISOString().split("T")[0],
        startTime: "08:00",
        endTime: "11:30",
        note: "",
      })
      loadMatchingJobs()
    } catch (err) {
      setAddError(getErrorMessage(err))
    } finally {
      setAdding(false)
    }
  }

  const handleDeleteSpecificDate = async (id: number) => {
    try {
      await actions.deleteSpecificBusyDate(id)
      loadMatchingJobs()
    } catch {
      // ignore
    }
  }

  const specificDates = scheduleOverview?.specificBusyDates ?? []

  return (
    <SeekerShell active="schedule" title="Lịch rảnh / bận hàng tuần" intro="Chạm vào từng ô để đánh dấu khung giờ bạn bận học. Những ô còn lại được tính là rảnh để gợi ý ca làm phù hợp.">
      <Card
        title="Thời khóa biểu bận cố định"
        action={
          <div className="flex items-center gap-3">
            {saved && <span role="status" className="text-xs font-semibold text-[#12793a]">Đã lưu thay đổi</span>}
            <span className="rounded-full bg-snow px-3 py-1 text-xs font-semibold text-ink-soft">
              {freeCount} buổi rảnh / tuần
            </span>
          </div>
        }
      >
        <div className="overflow-x-auto pb-2">
          <table className="w-full min-w-[560px] table-fixed border-collapse text-center">
            <thead>
              <tr>
                <th className="w-24 p-2 text-left text-xs font-semibold uppercase tracking-wider text-ink-soft">Buổi</th>
                {DAYS.map((d) => (
                  <th key={d} className="p-2 text-xs font-semibold text-ink">{d}</th>
                ))}
              </tr>
            </thead>
            <tbody>
              {SLOTS.map((s) => (
                <tr key={s} className="border-t border-rule">
                  <td className="p-2 text-left">
                    <p className="text-xs font-bold text-ink">{s}</p>
                    <p className="text-[11px] text-ink-soft">{hours[s]}</p>
                  </td>
                  {DAYS.map((d) => {
                    const isFree = free(d, s)
                    return (
                      <td key={d} className="p-1.5">
                        <button
                          type="button"
                          onClick={() => {
                            actions.toggleSlot(d, s)
                            flash()
                          }}
                          className={`flex h-16 w-full flex-col items-center justify-center rounded-2xl border transition-all ${
                            isFree
                              ? "border-mint/60 bg-mint/40 text-[#12793a] hover:bg-mint/70"
                              : "border-rule bg-snow text-ink-soft/70 hover:border-brand/40"
                          }`}
                        >
                          <span className="text-xs font-bold">{isFree ? "Rảnh" : "Bận"}</span>
                          <span className="text-[10px] opacity-70">{isFree ? "Nhận việc" : "Học/Bận"}</span>
                        </button>
                      </td>
                    )
                  })}
                </tr>
              ))}
            </tbody>
          </table>
        </div>

        <div className="mt-4 flex flex-wrap items-center justify-between gap-3 border-t border-rule pt-4 text-xs">
          <div className="flex items-center gap-4 text-ink-soft">
            <span className="flex items-center gap-1.5">
              <span className="size-3 rounded-full bg-mint" /> Rảnh (Sẵn sàng nhận ca)
            </span>
            <span className="flex items-center gap-1.5">
              <span className="size-3 rounded-full bg-snow border border-rule" /> Bận (Trùng lịch học)
            </span>
          </div>
          <button
            type="button"
            onClick={() => {
              actions.clearSchedule()
              flash()
            }}
            className="font-semibold text-danger hover:underline"
          >
            Đặt lại tất cả là rảnh
          </button>
        </div>
      </Card>

      {/* Lịch bận đột xuất / Lịch thi */}
      <Card
        className="mt-6"
        title="Lịch bận đột xuất & Lịch thi"
        action={
          <Button variant="accent" onClick={() => setOpenAddDate(true)} className="!px-3.5 !py-1.5 !text-xs">
            + Thêm ngày bận
          </Button>
        }
      >
        {specificDates.length > 0 ? (
          <ul className="divide-y divide-rule">
            {specificDates.map((item) => (
              <li key={item.id} className="flex items-center justify-between py-3 first:pt-0 last:pb-0">
                <div>
                  <div className="flex items-center gap-2">
                    <span className="font-semibold text-ink">
                      {new Date(item.busyDate).toLocaleDateString("vi-VN", {
                        weekday: "long",
                        year: "numeric",
                        month: "2-digit",
                        day: "2-digit",
                      })}
                    </span>
                    <span className="rounded-full bg-mist px-2 py-0.5 text-xs font-mono text-ink-soft">
                      {item.startTime.slice(0, 5)} - {item.endTime.slice(0, 5)}
                    </span>
                  </div>
                  {item.note && <p className="mt-0.5 text-xs text-ink-soft">{item.note}</p>}
                </div>
                <button
                  type="button"
                  onClick={() => handleDeleteSpecificDate(item.id)}
                  className="rounded-lg p-1.5 text-xs font-semibold text-danger hover:bg-danger/10"
                >
                  Xóa
                </button>
              </li>
            ))}
          </ul>
        ) : (
          <p className="py-2 text-sm text-ink-soft">
            Chưa có ngày bận đột xuất nào. Bạn có thể thêm lịch thi hoặc việc bận riêng để hệ thống lọc ca làm phù hợp.
          </p>
        )}
      </Card>

      {/* Modal Add Specific Busy Date */}
      {openAddDate && (
        <Modal title="Thêm ngày bận đột xuất / Lịch thi" onClose={() => setOpenAddDate(false)}>
          <form onSubmit={handleAddSpecificDate} className="space-y-4">
            {addError && <p className="rounded-xl bg-danger/10 p-3 text-xs text-danger">{addError}</p>}
            <Field
              label="Ngày bận *"
              type="date"
              value={newDate.busyDate}
              onChange={(e) => setNewDate({ ...newDate, busyDate: e.target.value })}
              required
            />
            <div className="grid grid-cols-2 gap-3">
              <Field
                label="Giờ bắt đầu *"
                type="time"
                value={newDate.startTime}
                onChange={(e) => setNewDate({ ...newDate, startTime: e.target.value })}
                required
              />
              <Field
                label="Giờ kết thúc *"
                type="time"
                value={newDate.endTime}
                onChange={(e) => setNewDate({ ...newDate, endTime: e.target.value })}
                required
              />
            </div>
            <Field
              label="Lý do / Tên môn thi (tùy chọn)"
              placeholder="Ví dụ: Thi kết thúc học phần Giải tích"
              value={newDate.note}
              onChange={(e) => setNewDate({ ...newDate, note: e.target.value })}
            />
            <div className="mt-6 flex justify-end gap-3">
              <Button type="button" variant="ghost" onClick={() => setOpenAddDate(false)}>
                Hủy
              </Button>
              <Button type="submit" disabled={adding}>
                {adding ? "Đang lưu..." : "Thêm ngày bận"}
              </Button>
            </div>
          </form>
        </Modal>
      )}

      {/* Mục Matching Jobs (Feature 07) */}
      <div className="mb-4 mt-10 flex items-end justify-between gap-3">
        <div>
          <h2 className="font-display text-2xl font-extrabold text-navy">Ca làm khớp lịch của bạn</h2>
          <p className="mt-1 text-sm text-ink-soft">
            Gợi ý bởi AI Matching Engine dựa trên khung giờ rảnh và tiêu chí tìm việc của bạn.
          </p>
        </div>
        <a href="#/jobs" className="text-sm font-semibold text-brand hover:underline">
          Xem tất cả việc làm →
        </a>
      </div>

      {loadingMatches ? (
        <div className="grid gap-4 md:grid-cols-2">
          {[1, 2, 3, 4].map((i) => (
            <div key={i} className="h-40 animate-pulse rounded-3xl border border-rule bg-white p-5">
              <div className="h-4 w-1/3 rounded bg-mist" />
              <div className="mt-3 h-5 w-3/4 rounded bg-mist" />
              <div className="mt-2 h-4 w-1/2 rounded bg-mist" />
            </div>
          ))}
        </div>
      ) : matchError ? (
        <div className="rounded-[28px] border border-amber-200 bg-amber-50 p-6 text-center text-sm text-amber-800">
          <p>{matchError}</p>
          <button
            type="button"
            onClick={loadMatchingJobs}
            className="mt-3 font-semibold text-brand underline underline-offset-4"
          >
            Thử tải lại
          </button>
        </div>
      ) : matchingJobs.length > 0 ? (
        <ul className="grid gap-4 md:grid-cols-2">
          {matchingJobs.map((m) => {
            const percent = Math.round(m.matchScore * 100)
            const isHighMatch = percent >= 80
            const isGoodMatch = percent >= 60

            return (
              <li key={m.jobId}>
                <a
                  href={`#/job/${m.jobId}`}
                  className="group relative block rounded-3xl border border-rule bg-white p-5 transition-all duration-200 hover:-translate-y-1 hover:border-brand/40 hover:shadow-[0_20px_40px_-20px_rgba(29,78,216,.35)]"
                >
                  <div className="flex items-start justify-between gap-3">
                    <div className="min-w-0 flex-1">
                      <div className="flex items-center gap-2">
                        <span
                          className={`inline-flex items-center gap-1 rounded-full px-2.5 py-0.5 text-xs font-bold border ${
                            isHighMatch
                              ? "bg-emerald-50 text-emerald-700 border-emerald-200"
                              : isGoodMatch
                              ? "bg-blue-50 text-blue-700 border-blue-200"
                              : "bg-purple-50 text-purple-700 border-purple-200"
                          }`}
                        >
                          {isHighMatch ? "🔥" : "✨"} {percent}% phù hợp
                        </span>
                        <span className="text-xs text-ink-soft">· Cách {m.distanceKm.toFixed(1)} km</span>
                      </div>
                      <h3
                        className="mt-2 font-display text-lg font-semibold leading-snug truncate group-hover:text-brand"
                        title={m.title}
                      >
                        {m.title}
                      </h3>
                      <p className="mt-0.5 text-sm text-ink-soft truncate">
                        <span className="font-medium text-ink">{m.companyName}</span> · {m.category}
                      </p>
                    </div>
                    <div className="shrink-0 text-right">
                      <span className="rounded-full bg-lilac/70 px-3 py-1 text-xs font-bold text-[#4c27b8]">
                        {Number(m.salaryPerHour).toLocaleString("vi-VN")}đ/h
                      </span>
                    </div>
                  </div>

                  {/* Highlights / Score explanation */}
                  {m.explanation?.highlights && m.explanation.highlights.length > 0 && (
                    <div className="mt-3 flex flex-wrap gap-1.5 border-t border-rule/60 pt-3">
                      {m.explanation.highlights.slice(0, 3).map((h, idx) => (
                        <span
                          key={idx}
                          className="inline-flex items-center gap-1 rounded-md bg-snow px-2 py-0.5 text-[11px] font-medium text-ink-soft"
                        >
                          <svg className="size-3 text-emerald-600 shrink-0" fill="currentColor" viewBox="0 0 20 20">
                            <path
                              fillRule="evenodd"
                              d="M16.707 5.293a1 1 0 010 1.414l-8 8a1 1 0 01-1.414 0l-4-4a1 1 0 011.414-1.414L8 12.586l7.293-7.293a1 1 0 011.414 0z"
                              clipRule="evenodd"
                            />
                          </svg>
                          {h}
                        </span>
                      ))}
                    </div>
                  )}

                  <div className="mt-4 flex items-center justify-between text-xs font-semibold text-brand">
                    <span>Xem chi tiết ca làm →</span>
                  </div>
                </a>
              </li>
            )
          })}
        </ul>
      ) : (
        <div className="rounded-[28px] border-2 border-dashed border-rule bg-white/70 p-8 text-center">
          <p className="font-display text-base font-semibold text-ink">Chưa tìm thấy ca làm phù hợp với lịch hiện tại</p>
          <p className="mt-1 text-sm text-ink-soft">
            Hãy mở thêm khung giờ rảnh trong tuần hoặc cập nhật mức lương và bán kính trong mục Tiêu chí tìm việc.
          </p>
          <a
            href="#/seeker/preferences"
            className="mt-4 inline-block rounded-full bg-sky px-4 py-2 text-xs font-semibold text-brand hover:bg-sky/80"
          >
            Cấu hình tiêu chí tìm việc →
          </a>
        </div>
      )}
    </SeekerShell>
  )
}
