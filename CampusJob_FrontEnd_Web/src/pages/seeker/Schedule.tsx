import { useEffect, useMemo, useState } from "react"
import { Card, Modal, SeekerShell } from "../../components/seeker"
import { Button, Field } from "../../components/ui"
import { actions, useStore } from "../../store"
import {
  getErrorMessage,
  jobsApi,
  type MatchingJobDto,
  type SpecificBusyDateItemDto,
} from "../../api"
import {
  FRONTEND_DAYS,
  HOURLY_SLOTS,
  normalizeBusyKeys,
  type FrontendDay,
} from "../../api/scheduleMapper"

export default function Schedule() {
  const { busy: rawBusy, scheduleOverview } = useStore()
  const [saved, setSaved] = useState(false)

  // Drag-to-select states (SRS Mục 6.2 Multi-select drag)
  const [isDragging, setIsDragging] = useState(false)
  const [dragMode, setDragMode] = useState<"busy" | "free" | null>(null)

  // Specific busy date modal states
  const [openAddDate, setOpenAddDate] = useState(false)
  const [newDate, setNewDate] = useState({
    busyDate: new Date().toISOString().split("T")[0],
    startTime: "08:00",
    endTime: "11:30",
    note: "",
  })
  const [adding, setAdding] = useState(false)
  const [addError, setAddError] = useState("")

  // Delete Confirmation Modal state (SRS Mục 6.3)
  const [dateToDelete, setDateToDelete] = useState<SpecificBusyDateItemDto | null>(null)
  const [deleting, setDeleting] = useState(false)

  // Matching jobs state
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

  // Stop dragging on window mouseup
  useEffect(() => {
    const handleGlobalMouseUp = () => {
      if (isDragging) {
        setIsDragging(false)
        setDragMode(null)
      }
    }
    window.addEventListener("mouseup", handleGlobalMouseUp)
    return () => window.removeEventListener("mouseup", handleGlobalMouseUp)
  }, [isDragging])

  // Normalized busy set
  const busy = useMemo(() => normalizeBusyKeys(rawBusy), [rawBusy])
  const busySet = useMemo(() => new Set(busy), [busy])

  const isCellBusy = (d: string, timeStr: string) => busySet.has(`${d}-${timeStr}`)

  // Total 7 days x 16 slots = 112 hours
  const totalSlots = FRONTEND_DAYS.length * HOURLY_SLOTS.length
  const freeHoursCount = useMemo(() => {
    let busyCount = 0
    for (const d of FRONTEND_DAYS) {
      for (const s of HOURLY_SLOTS) {
        if (busySet.has(`${d}-${s.timeStr}`)) busyCount++
      }
    }
    return totalSlots - busyCount
  }, [busySet, totalSlots])

  const flash = () => {
    setSaved(true)
    setTimeout(() => setSaved(false), 1600)
    loadMatchingJobs()
  }

  // Handle Drag Selection
  const handleCellMouseDown = (d: string, timeStr: string, e: React.MouseEvent) => {
    if (e.button !== 0) return // Only left-click
    const key = `${d}-${timeStr}`
    const currentlyBusy = isCellBusy(d, timeStr)
    const newMode: "busy" | "free" = currentlyBusy ? "free" : "busy"

    setIsDragging(true)
    setDragMode(newMode)

    if (newMode === "busy") {
      actions.setBusy([...busy, key])
    } else {
      actions.setBusy(busy.filter((k) => k !== key))
    }
    flash()
  }

  const handleCellMouseEnter = (d: string, timeStr: string) => {
    if (!isDragging || !dragMode) return
    const key = `${d}-${timeStr}`
    const currentlyBusy = isCellBusy(d, timeStr)

    if (dragMode === "busy" && !currentlyBusy) {
      actions.setBusy([...busy, key])
      flash()
    } else if (dragMode === "free" && currentlyBusy) {
      actions.setBusy(busy.filter((k) => k !== key))
      flash()
    }
  }

  // Quick Preset Actions
  const applyPreset = (preset: "morning-busy" | "afternoon-busy" | "weekend-free" | "all-free") => {
    const current = new Set(busy)
    const weekdays: FrontendDay[] = ["T2", "T3", "T4", "T5", "T6"]

    if (preset === "morning-busy") {
      // Mark 07:00 to 12:00 for T2-T6
      const morningSlots = ["07:00", "08:00", "09:00", "10:00", "11:00"]
      weekdays.forEach((d) => {
        morningSlots.forEach((t) => current.add(`${d}-${t}`))
      })
    } else if (preset === "afternoon-busy") {
      // Mark 12:00 to 17:00 for T2-T6
      const afternoonSlots = ["12:00", "13:00", "14:00", "15:00", "16:00"]
      weekdays.forEach((d) => {
        afternoonSlots.forEach((t) => current.add(`${d}-${t}`))
      })
    } else if (preset === "weekend-free") {
      // Clear T7 & CN
      const weekendDays = ["T7", "CN"]
      HOURLY_SLOTS.forEach((s) => {
        weekendDays.forEach((d) => current.delete(`${d}-${s.timeStr}`))
      })
    } else if (preset === "all-free") {
      actions.clearBusy()
      flash()
      return
    }

    actions.setBusy(Array.from(current))
    flash()
  }

  // Add Specific Date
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

  // Delete Specific Date (Confirmed)
  const handleConfirmDelete = async () => {
    if (!dateToDelete) return
    setDeleting(true)
    try {
      await actions.deleteSpecificBusyDate(dateToDelete.id)
      setDateToDelete(null)
      loadMatchingJobs()
    } catch {
      // ignore
    } finally {
      setDeleting(false)
    }
  }

  const specificDates = scheduleOverview?.specificBusyDates ?? []

  return (
    <SeekerShell
      active="schedule"
      title="Thời khóa biểu & Lịch rảnh"
      intro="Nhấp hoặc kéo chuột qua các ô 60 phút để đánh dấu giờ bạn bận học. Những ô còn lại được tính là Rảnh để AI đề xuất ca làm phù hợp nhất."
    >
      {/* 1. LƯỚI THỜI KHÓA BIỂU 60 PHÚT (SRS MỤC 6.2) */}
      <Card
        title="Lịch bận cố định hàng tuần (Lưới 60 phút)"
        action={
          <div className="flex items-center gap-3">
            {saved && (
              <span role="status" className="flex items-center gap-1 text-xs font-semibold text-[#12793a]">
                <span className="size-1.5 rounded-full bg-[#12793a]" /> Đã lưu lịch
              </span>
            )}
            <span className="rounded-full bg-snow px-3 py-1 text-xs font-semibold text-ink-soft">
              {freeHoursCount} giờ rảnh / tuần
            </span>
          </div>
        }
      >
        {/* Thanh Preset nhanh */}
        <div className="mb-4 flex flex-wrap items-center justify-between gap-2 border-b border-rule pb-3">
          <div className="flex flex-wrap items-center gap-1.5 text-xs">
            <span className="font-medium text-ink-soft mr-1">⚡ Chọn nhanh:</span>
            <button
              type="button"
              onClick={() => applyPreset("morning-busy")}
              className="rounded-lg bg-snow border border-rule px-2.5 py-1 font-semibold text-ink hover:bg-mist hover:text-brand"
            >
              Bận các sáng (T2–T6)
            </button>
            <button
              type="button"
              onClick={() => applyPreset("afternoon-busy")}
              className="rounded-lg bg-snow border border-rule px-2.5 py-1 font-semibold text-ink hover:bg-mist hover:text-brand"
            >
              Bận các chiều (T2–T6)
            </button>
            <button
              type="button"
              onClick={() => applyPreset("weekend-free")}
              className="rounded-lg bg-mint/30 border border-mint/60 px-2.5 py-1 font-semibold text-[#12793a] hover:bg-mint/50"
            >
              Rảnh cuối tuần (T7, CN)
            </button>
          </div>
          <button
            type="button"
            onClick={() => applyPreset("all-free")}
            className="text-xs font-semibold text-danger hover:underline"
          >
            Đặt lại (Rảnh toàn bộ)
          </button>
        </div>

        {/* Lưới lịch 60 phút */}
        <div
          className="overflow-x-auto pb-2 select-none"
          onMouseLeave={() => {
            if (isDragging) {
              setIsDragging(false)
              setDragMode(null)
            }
          }}
        >
          <table className="w-full min-w-[640px] table-fixed border-collapse text-center">
            <thead>
              <tr className="border-b border-rule bg-snow/50">
                <th className="w-32 p-2.5 text-left text-xs font-semibold uppercase tracking-wider text-ink-soft">
                  Khung giờ (60p)
                </th>
                {FRONTEND_DAYS.map((d) => (
                  <th key={d} className="p-2.5 text-xs font-bold text-ink">
                    {d}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {HOURLY_SLOTS.map((slot, index) => {
                const isFirstOfPeriod =
                  index === 0 || slot.period !== HOURLY_SLOTS[index - 1].period

                return (
                  <tr
                    key={slot.timeStr}
                    className={`border-t border-rule/70 transition-colors ${
                      isFirstOfPeriod ? "border-t-2 border-rule" : ""
                    }`}
                  >
                    <td className="p-2 text-left">
                      <div className="flex items-center gap-1.5">
                        <span
                          className={`size-2 rounded-full ${
                            slot.period === "morning"
                              ? "bg-amber-400"
                              : slot.period === "afternoon"
                              ? "bg-blue-400"
                              : "bg-purple-400"
                          }`}
                        />
                        <span className="font-mono text-xs font-semibold text-ink">
                          {slot.timeStr}
                        </span>
                        <span className="text-[11px] text-ink-soft">({slot.periodName})</span>
                      </div>
                    </td>
                    {FRONTEND_DAYS.map((d) => {
                      const busy = isCellBusy(d, slot.timeStr)
                      return (
                        <td key={d} className="p-1">
                          <button
                            type="button"
                            onMouseDown={(e) => handleCellMouseDown(d, slot.timeStr, e)}
                            onMouseEnter={() => handleCellMouseEnter(d, slot.timeStr)}
                            className={`h-9 w-full rounded-xl border text-xs font-bold transition-all ${
                              busy
                                ? "border-rose-200 bg-rose-50 text-rose-700 shadow-inner hover:bg-rose-100"
                                : "border-emerald-200/60 bg-emerald-50/40 text-emerald-700 hover:border-emerald-400 hover:bg-emerald-100/60"
                            }`}
                            title={`${d} ${slot.label}: ${busy ? "Bận học" : "Rảnh"}`}
                          >
                            {busy ? "Bận" : "Rảnh"}
                          </button>
                        </td>
                      )
                    })}
                  </tr>
                )
              })}
            </tbody>
          </table>
        </div>

        {/* Chú thích & Hướng dẫn */}
        <div className="mt-4 flex flex-wrap items-center justify-between gap-3 border-t border-rule pt-4 text-xs text-ink-soft">
          <div className="flex flex-wrap items-center gap-4">
            <span className="flex items-center gap-1.5 font-medium text-emerald-700">
              <span className="size-3 rounded-md border border-emerald-300 bg-emerald-50" /> Ô Rảnh (Sẵn sàng nhận ca)
            </span>
            <span className="flex items-center gap-1.5 font-medium text-rose-700">
              <span className="size-3 rounded-md border border-rose-300 bg-rose-50" /> Ô Bận (Trùng lịch học)
            </span>
          </div>
          <span className="text-[11px] text-ink-soft">
            💡 Mẹo: Nhấn giữ và kéo chuột qua các ô để chọn nhanh nhiều giờ cùng lúc.
          </span>
        </div>
      </Card>

      {/* 2. LỊCH BẬN ĐỘT XUẤT / LỊCH THI (SRS MỤC 6.3) */}
      <Card
        className="mt-6"
        title="Lịch bận đột xuất & Lịch thi"
        action={
          <Button
            variant="accent"
            onClick={() => setOpenAddDate(true)}
            className="!px-3.5 !py-1.5 !text-xs font-semibold"
          >
            + Thêm ngày bận
          </Button>
        }
      >
        {specificDates.length > 0 ? (
          <ul className="divide-y divide-rule">
            {specificDates.map((item) => (
              <li key={item.id} className="flex items-center justify-between py-3.5 first:pt-0 last:pb-0">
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
                    <span className="rounded-full bg-mist px-2.5 py-0.5 text-xs font-mono font-medium text-ink-soft">
                      {item.startTime.slice(0, 5)} - {item.endTime.slice(0, 5)}
                    </span>
                  </div>
                  {item.note && <p className="mt-1 text-xs text-ink-soft">📝 {item.note}</p>}
                </div>
                <button
                  type="button"
                  onClick={() => setDateToDelete(item)}
                  className="rounded-lg border border-rule px-3 py-1.5 text-xs font-semibold text-danger hover:border-danger/30 hover:bg-danger/10"
                >
                  Xóa
                </button>
              </li>
            ))}
          </ul>
        ) : (
          <p className="py-2 text-sm text-ink-soft">
            Chưa có ngày bận đột xuất nào. Bạn có thể thêm lịch thi hoặc việc bận riêng để hệ thống tự động tránh các ca làm việc bị trùng.
          </p>
        )}
      </Card>

      {/* Modal Thêm ngày bận đột xuất */}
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

      {/* MODAL XÁC NHẬN XÓA NGÀY BẬN ĐỘT XUẤT (SRS MỤC 6.3 DELETE CONFIRMATION) */}
      {dateToDelete && (
        <Modal title="Xác nhận xóa ngày bận" onClose={() => setDateToDelete(null)}>
          <div className="space-y-4">
            <p className="text-sm text-ink-soft">
              Bạn có chắc chắn muốn xóa ngày bận đột xuất sau khỏi lịch cá nhân?
            </p>
            <div className="rounded-2xl border border-rule bg-snow p-4 text-xs space-y-2">
              <div className="flex items-center justify-between">
                <span className="text-ink-soft">Ngày:</span>
                <span className="font-semibold text-ink">
                  {new Date(dateToDelete.busyDate).toLocaleDateString("vi-VN", {
                    weekday: "long",
                    year: "numeric",
                    month: "2-digit",
                    day: "2-digit",
                  })}
                </span>
              </div>
              <div className="flex items-center justify-between">
                <span className="text-ink-soft">Khung giờ:</span>
                <span className="font-mono font-semibold text-ink">
                  {dateToDelete.startTime.slice(0, 5)} – {dateToDelete.endTime.slice(0, 5)}
                </span>
              </div>
              {dateToDelete.note && (
                <div className="flex items-start justify-between">
                  <span className="text-ink-soft">Ghi chú:</span>
                  <span className="font-medium text-ink max-w-[200px] text-right truncate">
                    {dateToDelete.note}
                  </span>
                </div>
              )}
            </div>
            <p className="text-xs text-amber-700 bg-amber-50 rounded-xl p-3 border border-amber-200">
              ⚠️ Sau khi xóa, khoảng thời gian này sẽ được tính là <strong>Rảnh</strong> và AI có thể đề xuất các ca làm việc trùng vào khung giờ này.
            </p>
            <div className="mt-6 flex justify-end gap-3">
              <Button
                type="button"
                variant="ghost"
                onClick={() => setDateToDelete(null)}
                disabled={deleting}
              >
                Hủy bỏ
              </Button>
              <Button
                type="button"
                variant="danger"
                onClick={handleConfirmDelete}
                disabled={deleting}
              >
                {deleting ? "Đang xóa..." : "Xác nhận xóa"}
              </Button>
            </div>
          </div>
        </Modal>
      )}

      {/* 3. MỤC CA LÀM KHỚP LỊCH AI MATCHING (FEATURE 07) */}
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
            const percent = Math.round(m.matchScore > 1 ? m.matchScore : m.matchScore * 100)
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
