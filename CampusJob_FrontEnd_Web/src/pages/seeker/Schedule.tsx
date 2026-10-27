import { useEffect, useState } from "react"
import { JobCard } from "../../components/JobCard"
import { Card, Modal, SeekerShell } from "../../components/seeker"
import { Button, Field } from "../../components/ui"
import { jobs } from "../../data"
import { actions, DAYS, SLOTS, useStore } from "../../store"
import { getErrorMessage } from "../../api"

const hours: Record<string, string> = { Sáng: "07:00 – 12:00", Chiều: "12:00 – 17:00", Tối: "17:00 – 22:00" }
const slotOf = (t: string) => t.replace("Buổi ", "").replace(/^./, (c) => c.toUpperCase())

export default function Schedule() {
  const { busy, prefs, scheduleOverview } = useStore()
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

  useEffect(() => {
    actions.fetchSchedule()
  }, [])

  const free = (d: string, s: string) => !busy.includes(`${d}-${s}`)
  const freeCount = DAYS.length * SLOTS.length - busy.length

  const flash = () => {
    setSaved(true)
    setTimeout(() => setSaved(false), 1600)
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
    } catch (err) {
      setAddError(getErrorMessage(err))
    } finally {
      setAdding(false)
    }
  }

  const handleDeleteSpecificDate = async (id: number) => {
    try {
      await actions.deleteSpecificBusyDate(id)
    } catch {
      // ignore
    }
  }

  const specificDates = scheduleOverview?.specificBusyDates ?? []

  const matches = jobs
    .map((j) => {
      const s = slotOf(j.time)
      const n = DAYS.filter((d) => free(d, s)).length
      return { j, n, s }
    })
    .filter((m) => m.n >= 3)
    .sort((a, b) => b.n - a.n)
    .slice(0, 4)

  return (
    <SeekerShell active="schedule" title="Lịch rảnh / bận hàng tuần" intro="Chạm vào từng ô để đánh dấu khung giờ bạn bận học. Những ô còn lại được tính là rảnh để gợi ý ca làm phù hợp.">
      <Card title="Thời khóa biểu của tôi" aside={<span className="rounded-full bg-sky px-3 py-1 text-xs font-semibold text-brand">{freeCount}/21 ô rảnh</span>}>
        <div className="overflow-x-auto">
          <table className="w-full min-w-[520px] border-separate border-spacing-2 text-center text-sm">
            <thead>
              <tr>
                <th className="w-24" />
                {DAYS.map((d) => <th key={d} className="pb-1 font-display font-semibold text-ink-soft">{d}</th>)}
              </tr>
            </thead>
            <tbody>
              {SLOTS.map((s) => (
                <tr key={s}>
                  <th scope="row" className="pr-2 text-left font-semibold">
                    {s}
                    <span className="block text-[11px] font-normal text-ink-soft">{hours[s]}</span>
                  </th>
                  {DAYS.map((d) => {
                    const f = free(d, s)
                    return (
                      <td key={d}>
                        <button
                          onClick={() => {
                            actions.toggleBusy(`${d}-${s}`)
                            flash()
                          }}
                          aria-pressed={!f}
                          aria-label={`${d} ${s}: ${f ? "rảnh" : "bận"}`}
                          className={`h-14 w-full rounded-2xl text-xs font-semibold transition-all ${f ? "bg-mint text-[#12793a] hover:-translate-y-0.5 hover:shadow-md" : "bg-[repeating-linear-gradient(135deg,#e9f0fd,#e9f0fd_6px,#dfeaff_6px,#dfeaff_12px)] text-ink-soft"}`}
                        >
                          {f ? "Rảnh" : "Bận"}
                        </button>
                      </td>
                    )
                  })}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <div className="mt-4 flex flex-wrap items-center gap-3 border-t border-rule pt-4">
          <Button variant="ghost" className="!px-4 !py-2" onClick={() => { actions.setBusy([]); flash() }}>Đặt tất cả là rảnh</Button>
          <Button variant="ghost" className="!px-4 !py-2" onClick={() => { actions.setBusy(DAYS.flatMap((d) => (["Sáng", "Chiều"] as const).map((s) => `${d}-${s}`))); flash() }}>Chỉ rảnh buổi tối</Button>
          <span role="status" className="ml-auto text-sm font-semibold text-[#12793a]">{saved ? "Đã cập nhật lịch lên máy chủ" : ""}</span>
        </div>
      </Card>

      {/* Specific Busy Dates (Lịch bận đột xuất / Lịch thi) */}
      <Card
        title="Ngày bận đột xuất & Lịch thi"
        aside={
          <Button
            variant="ghost"
            className="!px-3.5 !py-1.5 !text-xs font-semibold"
            onClick={() => setOpenAddDate(true)}
          >
            + Thêm ngày bận
          </Button>
        }
        className="mt-6"
      >
        {specificDates.length ? (
          <ul className="divide-y divide-rule">
            {specificDates.map((item) => (
              <li key={item.id} className="flex items-center justify-between py-3.5 first:pt-0 last:pb-0">
                <div>
                  <div className="flex items-center gap-2">
                    <span className="font-semibold text-ink">{item.busyDate}</span>
                    <span className="rounded-full bg-butter/60 px-2.5 py-0.5 text-xs font-semibold text-[#8a6a00]">
                      {item.startTime.slice(0, 5)} – {item.endTime.slice(0, 5)}
                    </span>
                  </div>
                  {item.note && <p className="mt-0.5 text-xs text-ink-soft">{item.note}</p>}
                </div>
                <button
                  type="button"
                  onClick={() => handleDeleteSpecificDate(item.id)}
                  className="rounded-full p-2 text-ink-soft hover:bg-danger/10 hover:text-danger transition-colors"
                  title="Xóa ngày bận"
                >
                  <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth={2}>
                    <path strokeLinecap="round" strokeLinejoin="round" d="M19 7l-.867 12.142A2 2 0 0116.138 21H7.862a2 2 0 01-1.995-1.858L5 7m5 4v6m4-6v6m1-10V4a1 1 0 00-1-1h-4a1 1 0 00-1 1v3M4 7h16" />
                  </svg>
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

      <div className="mb-4 mt-10 flex items-end justify-between gap-3">
        <div>
          <h2 className="font-display text-2xl font-extrabold text-navy">Ca làm khớp lịch của bạn</h2>
          <p className="mt-1 text-sm text-ink-soft">Gợi ý theo khung giờ rảnh{prefs.cats.length ? ", ưu tiên ngành bạn quan tâm" : ""}.</p>
        </div>
        <a href="#/jobs" className="text-sm font-semibold text-brand hover:underline">Xem tất cả →</a>
      </div>
      {matches.length ? (
        <ul className="grid gap-4 md:grid-cols-2">
          {matches
            .sort((a, b) => Number(prefs.cats.includes(b.j.cat)) - Number(prefs.cats.includes(a.j.cat)) || b.n - a.n)
            .map(({ j, n, s }) => (
              <li key={j.id}>
                <p className="mb-1.5 pl-2 text-xs font-semibold text-[#12793a]">Rảnh {n}/7 ngày vào buổi {s.toLowerCase()}</p>
                <JobCard j={j} />
              </li>
            ))}
        </ul>
      ) : (
        <p className="rounded-[28px] border-2 border-dashed border-rule bg-white/70 p-8 text-center text-sm text-ink-soft">Bạn đang bận hầu hết các buổi. Hãy mở thêm khung giờ rảnh để nhận gợi ý.</p>
      )}
    </SeekerShell>
  )
}
