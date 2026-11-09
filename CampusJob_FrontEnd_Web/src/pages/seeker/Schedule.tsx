import { useEffect, useMemo, useState } from "react"
import { Card, Modal, SeekerShell } from "../../components/seeker"
import { Button, Field } from "../../components/ui"
import { actions, useStore } from "../../store"
import {
  applicationsApi,
  getErrorMessage,
  jobsApi,
  type ApplicationSummaryDto,
  type MatchingJobDto,
  type SpecificBusyDateItemDto,
} from "../../api"
import {
  FRONTEND_DAYS,
  DAY_FULL_NAMES,
  HOURLY_SLOTS,
  formatHour,
  getDayFreeIntervals,
  expandIntervalToKeys,
  normalizeBusyKeys,
  type FrontendDay,
  type TimeInterval,
} from "../../api/scheduleMapper"

const START_HOURS = Array.from({ length: 16 }, (_, i) => i + 6) // 6 -> 21
const END_HOURS = Array.from({ length: 16 }, (_, i) => i + 7) // 7 -> 22

// 3 ca làm việc tiêu chuẩn phủ kín ngày (06:00 -> 22:00)
const WORK_SHIFTS = [
  { key: "morning", label: "Sáng", rangeLabel: "06:00–12:00", hours: [6, 7, 8, 9, 10, 11] },
  { key: "afternoon", label: "Chiều", rangeLabel: "12:00–17:00", hours: [12, 13, 14, 15, 16] },
  { key: "evening", label: "Tối", rangeLabel: "17:00–22:00", hours: [17, 18, 19, 20, 21] },
] as const

function buildAllBusySet(): Set<string> {
  const all = new Set<string>()
  for (const d of FRONTEND_DAYS) {
    for (const s of HOURLY_SLOTS) {
      all.add(`${d}-${s.timeStr}`)
    }
  }
  return all
}

function getDayKeyFromDateStr(dateStr: string): FrontendDay | null {
  const d = new Date(`${dateStr}T00:00:00`)
  if (isNaN(d.getTime())) return null
  const map: Record<number, FrontendDay> = {
    0: "CN",
    1: "T2",
    2: "T3",
    3: "T4",
    4: "T5",
    5: "T6",
    6: "T7",
  }
  return map[d.getDay()] ?? null
}

function formatShortDateVi(dateStr: string): string {
  const parts = dateStr.split("-")
  if (parts.length === 3) {
    return `${parts[2]}/${parts[1]}`
  }
  return dateStr
}

export default function Schedule() {
  const { busy: rawBusy, scheduleOverview } = useStore()
  const [saved, setSaved] = useState(false)

  // Thanh thêm nhanh khung giờ nhận việc cho nhiều ngày
  const [selectedDays, setSelectedDays] = useState<FrontendDay[]>(["T2", "T3", "T4", "T5", "T6"])
  const [startHour, setStartHour] = useState<number>(17)
  const [endHour, setEndHour] = useState<number>(22)

  // Danh sách các ca làm việc đã chốt (CONFIRMED) sắp tới để hiển thị chống trùng lịch
  const [confirmedShifts, setConfirmedShifts] = useState<ApplicationSummaryDto[]>([])
  const [loadingConfirmed, setLoadingConfirmed] = useState(false)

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

  // Delete Confirmation Modal state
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

  const loadConfirmedShifts = async () => {
    setLoadingConfirmed(true)
    try {
      const page = await applicationsApi.getMyApplications({
        pageNumber: 1,
        pageSize: 50,
        status: "CONFIRMED",
      })
      const todayStr = new Date().toISOString().split("T")[0]
      const upcoming = (page.items || [])
        .filter((item) => item.workDate >= todayStr)
        .sort((a, b) =>
          a.workDate !== b.workDate
            ? a.workDate.localeCompare(b.workDate)
            : a.startTime.localeCompare(b.startTime)
        )
      setConfirmedShifts(upcoming)
    } catch (err) {
      console.warn("Failed to load confirmed shifts:", err)
    } finally {
      setLoadingConfirmed(false)
    }
  }

  useEffect(() => {
    actions.fetchSchedule()
    loadConfirmedShifts()
    loadMatchingJobs()
  }, [])

  // Nhóm các ca đã chốt (CONFIRMED) theo thứ trong tuần để hiển thị trực tiếp trên dòng thứ đó
  const confirmedByDay = useMemo(() => {
    const map: Record<FrontendDay, ApplicationSummaryDto[]> = {
      T2: [],
      T3: [],
      T4: [],
      T5: [],
      T6: [],
      T7: [],
      CN: [],
    }
    for (const shift of confirmedShifts) {
      const dayKey = getDayKeyFromDateStr(shift.workDate)
      if (dayKey) {
        map[dayKey].push(shift)
      }
    }
    return map
  }, [confirmedShifts])

  // Lưu ý kỹ thuật: Backend lưu danh sách "busySlots".
  // Để giữ tương thích 100% với API & thuật toán Matching:
  // - Một ô giờ (key = "T2-07:00") KHÔNG nằm trong `busySet` => Người dùng NHẬN VIỆC (Available).
  // - Một ô giờ NẰM trong `busySet` => Người dùng KHÔNG NHẬN VIỆC (Unavailable).
  const busy = useMemo(() => normalizeBusyKeys(rawBusy), [rawBusy])
  const busySet = useMemo(() => new Set(busy), [busy])

  const totalSlots = FRONTEND_DAYS.length * HOURLY_SLOTS.length // 112
  const availableHoursCount = useMemo(() => {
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
    setTimeout(() => setSaved(false), 1800)
    loadMatchingJobs()
  }

  const syncBusySet = (nextSet: Set<string>) => {
    actions.setBusy(Array.from(nextSet))
    flash()
  }

  const toggleSelectedDay = (day: FrontendDay) => {
    setSelectedDays((prev) =>
      prev.includes(day) ? prev.filter((d) => d !== day) : [...prev, day]
    )
  }

  const handleStartHourChange = (newStart: number) => {
    setStartHour(newStart)
    if (endHour <= newStart) {
      setEndHour(newStart + 1)
    }
  }

  // Thêm khung giờ NHẬN VIỆC cho các ngày đã chọn (xóa khỏi busySet)
  const handleAddAvailableRange = () => {
    if (selectedDays.length === 0 || endHour <= startHour) return
    const keys = expandIntervalToKeys(selectedDays, startHour, endHour)
    const next = new Set(busySet)
    keys.forEach((k) => next.delete(k))
    syncBusySet(next)
  }

  // Bật/tắt nhanh 1 ca (Sáng / Chiều / Tối) của 1 ngày
  const handleToggleDayShift = (day: FrontendDay, hours: readonly number[]) => {
    const next = new Set(busySet)
    const isAllAvailable = hours.every((h) => !next.has(`${day}-${formatHour(h)}`))
    for (const h of hours) {
      const key = `${day}-${formatHour(h)}`
      if (isAllAvailable) {
        next.add(key) // Tắt nhận việc ca này
      } else {
        next.delete(key) // Bật nhận việc toàn bộ ca này
      }
    }
    syncBusySet(next)
  }

  // Xóa 1 chip khung giờ nhận việc trên 1 ngày
  const handleRemoveAvailableInterval = (day: FrontendDay, interval: TimeInterval) => {
    const keys = expandIntervalToKeys([day], interval.startHour, interval.endHour)
    const next = new Set(busySet)
    keys.forEach((k) => next.add(k))
    syncBusySet(next)
  }

  // Đặt 1 ngày thành "Nghỉ / Không nhận ca"
  const handleSetDayOff = (day: FrontendDay) => {
    const next = new Set(busySet)
    for (const s of HOURLY_SLOTS) {
      next.add(`${day}-${s.timeStr}`)
    }
    syncBusySet(next)
  }

  // Sao chép khung giờ nhận việc của 1 ngày sang toàn bộ T2 -> T6
  const handleCopyDayToWeekdays = (sourceDay: FrontendDay) => {
    const weekdays: FrontendDay[] = ["T2", "T3", "T4", "T5", "T6"]
    const next = new Set(busySet)
    for (const targetDay of weekdays) {
      if (targetDay === sourceDay) continue
      for (const s of HOURLY_SLOTS) {
        const sourceBusy = busySet.has(`${sourceDay}-${s.timeStr}`)
        const targetKey = `${targetDay}-${s.timeStr}`
        if (sourceBusy) next.add(targetKey)
        else next.delete(targetKey)
      }
    }
    syncBusySet(next)
  }

  // Các mẫu lịch nhận việc 1 chạm phổ biến cho sinh viên
  const handlePresetAfternoonEvening = () => {
    const next = buildAllBusySet()
    const weekdays: FrontendDay[] = ["T2", "T3", "T4", "T5", "T6"]
    expandIntervalToKeys(weekdays, 12, 22).forEach((k) => next.delete(k))
    expandIntervalToKeys(["T7", "CN"], 6, 22).forEach((k) => next.delete(k))
    syncBusySet(next)
  }

  const handlePresetMorningEvening = () => {
    const next = buildAllBusySet()
    const weekdays: FrontendDay[] = ["T2", "T3", "T4", "T5", "T6"]
    expandIntervalToKeys(weekdays, 6, 12).forEach((k) => next.delete(k))
    expandIntervalToKeys(weekdays, 17, 22).forEach((k) => next.delete(k))
    expandIntervalToKeys(["T7", "CN"], 6, 22).forEach((k) => next.delete(k))
    syncBusySet(next)
  }

  const handlePresetEveningAndWeekend = () => {
    const next = buildAllBusySet()
    const weekdays: FrontendDay[] = ["T2", "T3", "T4", "T5", "T6"]
    expandIntervalToKeys(weekdays, 17, 22).forEach((k) => next.delete(k))
    expandIntervalToKeys(["T7", "CN"], 6, 22).forEach((k) => next.delete(k))
    syncBusySet(next)
  }

  const handleSelectAllWeek = () => {
    actions.clearBusy()
    flash()
  }

  const handleClearAllWeek = () => {
    syncBusySet(buildAllBusySet())
  }

  // Add Specific Date
  const handleAddSpecificDate = async (e: React.FormEvent) => {
    e.preventDefault()
    setAddError("")
    if (!newDate.busyDate) return setAddError("Vui lòng chọn ngày nghỉ.")
    if (!newDate.startTime || !newDate.endTime) return setAddError("Vui lòng nhập khung giờ nghỉ.")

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
      title="Khung giờ nhận việc"
      intro="Đăng ký những khoảng thời gian bạn sẵn sàng đi làm trong tuần để hệ thống tự động ghép ca phù hợp nhất."
      action={
        <a
          href="#/preferences"
          className="inline-flex items-center gap-1.5 rounded-full border border-rule bg-white px-3.5 py-1.5 text-xs font-bold text-navy shadow-2xs hover:border-brand/40 hover:text-brand transition-colors"
        >
          <span>🎯 Tiêu chí & Trọng số AI →</span>
        </a>
      }
    >
      {/* BANNER HƯỚNG DẪN 3 BƯỚC NGẮN GỌN GIÚP NGƯỜI DÙNG HIỂU RÕ CHỨC NĂNG */}
      <div className="mb-5 rounded-3xl border border-brand/15 bg-gradient-to-r from-sky/50 via-snow to-emerald-50/40 p-4 sm:p-5">
        <div className="grid gap-3.5 sm:grid-cols-3">
          <div className="flex items-start gap-2.5">
            <span className="grid size-7 shrink-0 place-items-center rounded-xl bg-brand text-xs text-white font-bold shadow-2xs">
              1
            </span>
            <div>
              <p className="text-xs font-bold text-navy">Chọn ca bạn muốn đi làm</p>
              <p className="mt-0.5 text-[11px] leading-relaxed text-ink-soft">
                Bấm nhanh <strong className="text-navy">Sáng · Chiều · Tối</strong> ở từng thứ hoặc chọn khoảng giờ <strong className="text-navy">Từ → Đến</strong> ở thanh phía trên.
              </p>
            </div>
          </div>

          <div className="flex items-start gap-2.5">
            <span className="grid size-7 shrink-0 place-items-center rounded-xl bg-emerald-600 text-xs text-white font-bold shadow-2xs">
              2
            </span>
            <div>
              <p className="text-xs font-bold text-navy">Tự động lọc & chống trùng ca</p>
              <p className="mt-0.5 text-[11px] leading-relaxed text-ink-soft">
                Khi bạn chốt một ca làm, hệ thống tự động khóa khung giờ đó để không gợi ý hoặc nhận trùng ca khác.
              </p>
            </div>
          </div>

          <div className="flex items-start gap-2.5">
            <span className="grid size-7 shrink-0 place-items-center rounded-xl bg-amber-500 text-xs text-white font-bold shadow-2xs">
              3
            </span>
            <div>
              <p className="text-xs font-bold text-navy">Tăng tỷ lệ được tuyển</p>
              <p className="mt-0.5 text-[11px] leading-relaxed text-ink-soft">
                Nhà tuyển dụng thấy ngay nhãn <strong className="text-emerald-700">Khớp lịch làm việc</strong> trên hồ sơ ứng tuyển của bạn.
              </p>
            </div>
          </div>
        </div>
      </div>

      {/* 1. KHUNG GIỜ NHẬN VIỆC TRONG TUẦN */}
      <Card
        title="Lịch nhận ca cố định hàng tuần"
        aside={
          <div className="flex items-center gap-2.5">
            {saved && (
              <span
                role="status"
                className="inline-flex items-center gap-1 rounded-full bg-emerald-50 px-2.5 py-1 text-xs font-semibold text-emerald-700"
              >
                <span className="size-1.5 rounded-full bg-emerald-500" /> Đã tự động lưu
              </span>
            )}
            <div className="inline-flex items-center gap-2 rounded-full border border-emerald-200 bg-emerald-50/80 px-3 py-1 text-xs font-bold text-emerald-800">
              <span className="size-2 rounded-full bg-emerald-500" />
              <span>{availableHoursCount}h nhận việc / tuần</span>
            </div>
          </div>
        }
      >
        {/* Thanh thiết lập nhanh gọn gàng */}
        <div className="mb-4 rounded-2xl border border-rule/80 bg-snow/60 p-3">
          {/* Hàng 1: Mẫu lịch sinh viên 1 chạm (trên 1 dòng duy nhất) */}
          <div className="flex flex-wrap items-center justify-between gap-2 pb-2.5 border-b border-rule/60 text-xs">
            <div className="flex flex-wrap items-center gap-1.5">
              <span className="font-bold text-navy mr-0.5">⚡ Mẫu nhanh:</span>
              <button
                type="button"
                onClick={handlePresetAfternoonEvening}
                title="Nhận ca Chiều & Tối từ T2–T6 và cả ngày Cuối tuần"
                className="rounded-xl border border-rule bg-white px-2.5 py-1 font-semibold text-ink hover:border-emerald-400 hover:bg-emerald-50/50 hover:text-emerald-800 transition-all cursor-pointer"
              >
                🌤️ Chiều & Tối T2–T6
              </button>
              <button
                type="button"
                onClick={handlePresetMorningEvening}
                title="Nhận ca Sáng & Tối từ T2–T6 và cả ngày Cuối tuần"
                className="rounded-xl border border-rule bg-white px-2.5 py-1 font-semibold text-ink hover:border-emerald-400 hover:bg-emerald-50/50 hover:text-emerald-800 transition-all cursor-pointer"
              >
                ☀️ Sáng & Tối T2–T6
              </button>
              <button
                type="button"
                onClick={handlePresetEveningAndWeekend}
                title="Nhận Ca tối từ T2–T6 và cả ngày Cuối tuần"
                className="rounded-xl border border-rule bg-white px-2.5 py-1 font-semibold text-ink hover:border-emerald-400 hover:bg-emerald-50/50 hover:text-emerald-800 transition-all cursor-pointer"
              >
                🌙 Ca tối T2–T6
              </button>
            </div>

            <div className="flex items-center gap-1">
              <button
                type="button"
                onClick={handleSelectAllWeek}
                className="rounded-lg px-2 py-1 font-semibold text-emerald-700 hover:bg-emerald-50 transition-colors cursor-pointer"
              >
                Nhận cả tuần
              </button>
              <span className="text-rule">|</span>
              <button
                type="button"
                onClick={handleClearAllWeek}
                className="rounded-lg px-2 py-1 font-semibold text-rose-600 hover:bg-rose-50 transition-colors cursor-pointer"
              >
                Xóa trống
              </button>
            </div>
          </div>

          {/* Hàng 2: Thêm khoảng giờ nhận việc cho nhiều ngày cùng lúc (trên 1 dòng duy nhất) */}
          <div className="mt-2.5 flex flex-wrap items-center justify-between gap-2">
            <div className="flex flex-wrap items-center gap-1">
              {FRONTEND_DAYS.map((day) => {
                const active = selectedDays.includes(day)
                return (
                  <button
                    key={day}
                    type="button"
                    onClick={() => toggleSelectedDay(day)}
                    className={`h-7.5 min-w-[32px] rounded-lg px-1.5 font-display text-xs font-extrabold transition-all cursor-pointer ${
                      active
                        ? "bg-brand text-white shadow-2xs"
                        : "bg-white text-ink-soft border border-rule hover:border-brand/40 hover:text-navy"
                    }`}
                  >
                    {day}
                  </button>
                )
              })}
              <button
                type="button"
                onClick={() => setSelectedDays(["T2", "T3", "T4", "T5", "T6"])}
                className="ml-0.5 rounded-lg bg-white border border-rule/70 px-2 py-1 text-[11px] font-semibold text-ink-soft hover:text-navy cursor-pointer"
              >
                T2–T6
              </button>
              <button
                type="button"
                onClick={() => setSelectedDays(["T7", "CN"])}
                className="rounded-lg bg-white border border-rule/70 px-2 py-1 text-[11px] font-semibold text-ink-soft hover:text-navy cursor-pointer"
              >
                T7–CN
              </button>
            </div>

            <div className="flex items-center gap-1.5">
              <div className="inline-flex items-center rounded-xl border border-rule bg-white p-0.5">
                <select
                  aria-label="Giờ bắt đầu nhận việc"
                  value={startHour}
                  onChange={(e) => handleStartHourChange(Number(e.target.value))}
                  className="h-7 rounded-lg bg-transparent px-1.5 tabular-nums text-xs font-bold text-navy focus:outline-none cursor-pointer"
                >
                  {START_HOURS.map((h) => (
                    <option key={h} value={h}>
                      {formatHour(h)}
                    </option>
                  ))}
                </select>
                <span className="px-0.5 text-xs font-bold text-ink-soft">→</span>
                <select
                  aria-label="Giờ kết thúc nhận việc"
                  value={endHour}
                  onChange={(e) => setEndHour(Number(e.target.value))}
                  className="h-7 rounded-lg bg-transparent px-1.5 tabular-nums text-xs font-bold text-navy focus:outline-none cursor-pointer"
                >
                  {END_HOURS.filter((h) => h > startHour).map((h) => (
                    <option key={h} value={h}>
                      {formatHour(h)}
                    </option>
                  ))}
                </select>
              </div>

              <button
                type="button"
                onClick={handleAddAvailableRange}
                className="h-8 rounded-xl bg-emerald-600 px-3 text-xs font-bold text-white shadow-2xs hover:bg-emerald-700 transition-all cursor-pointer whitespace-nowrap"
              >
                + Thêm giờ nhận việc
              </button>
            </div>
          </div>
        </div>

        {/* DANH SÁCH 7 NGÀY — CHỈ HIỂN THỊ KHUNG GIỜ NHẬN VIỆC (MÀU XANH) + CA ĐÃ CHỐT */}
        <div className="divide-y divide-rule/70 rounded-2xl border border-rule/80 bg-white">
          {FRONTEND_DAYS.map((day) => {
            const freeIntervals = getDayFreeIntervals(day, busySet)
            const freeHours = freeIntervals.reduce((acc, item) => acc + item.duration, 0)
            const isAllDayAvailable = freeHours === 16
            const isDayOff = freeHours === 0
            const dayConfirmedShifts = confirmedByDay[day] || []

            return (
              <div
                key={day}
                className="transition-colors hover:bg-snow/40"
              >
                {/* Dòng chính của từng ngày */}
                <div className="flex flex-col gap-2 p-3 sm:flex-row sm:items-center sm:justify-between sm:px-4">
                  {/* Nhóm Trái: Tên thứ + Các Chip Khung giờ nhận việc */}
                  <div className="flex flex-1 min-w-0 flex-col gap-2 sm:flex-row sm:items-center sm:gap-3">
                    {/* Cột 1: Tên thứ & số giờ nhận việc */}
                    <div className="flex items-center gap-2.5 sm:w-36 shrink-0">
                      <span
                        className={`grid size-8.5 shrink-0 place-items-center rounded-xl font-display text-xs font-extrabold ${
                          isDayOff
                            ? "bg-snow text-ink-soft border border-rule"
                            : "bg-emerald-50 text-emerald-700 border border-emerald-200"
                        }`}
                      >
                        {day}
                      </span>
                      <div className="min-w-0">
                        <p className="font-display text-sm font-bold text-navy leading-tight truncate">
                          {DAY_FULL_NAMES[day]}
                        </p>
                        <p className="mt-0.5 text-[11px] font-medium whitespace-nowrap">
                          {isDayOff ? (
                            <span className="text-ink-soft">Nghỉ / Không nhận ca</span>
                          ) : (
                            <span className="text-emerald-700 font-semibold">
                              Nhận việc: {freeHours}h
                            </span>
                          )}
                        </p>
                      </div>
                    </div>

                    {/* Cột 2: Các Chip khung giờ nhận việc màu xanh + Nhãn Ca đã chốt (nếu có) */}
                    <div className="flex flex-1 min-w-0 flex-wrap items-center gap-1.5">
                      {isDayOff ? (
                        <span className="inline-flex items-center gap-1.5 rounded-lg border border-dashed border-rule px-2.5 py-0.5 text-xs text-ink-soft">
                          Chưa đăng ký ca (Bấm Sáng / Chiều / Tối bên phải để bật)
                        </span>
                      ) : isAllDayAvailable ? (
                        <span className="inline-flex items-center gap-1.5 rounded-lg border border-emerald-200 bg-emerald-50/90 px-2.5 py-0.5 text-xs font-semibold text-emerald-800">
                          <span className="size-1.5 rounded-full bg-emerald-500" />
                          <span>Nhận việc cả ngày (06:00–22:00)</span>
                          <button
                            type="button"
                            onClick={() => handleSetDayOff(day)}
                            title="Tắt nhận việc ngày này"
                            className="ml-0.5 grid size-3.5 place-items-center rounded-full text-emerald-700 hover:bg-emerald-600 hover:text-white transition-colors"
                          >
                            ×
                          </button>
                        </span>
                      ) : (
                        freeIntervals.map((interval) => (
                          <span
                            key={`${day}-${interval.startTime}`}
                            className="inline-flex items-center gap-1 rounded-lg border border-emerald-200 bg-emerald-50/90 px-2 py-0.5 tabular-nums text-xs font-semibold text-emerald-800 transition-all hover:border-emerald-300"
                          >
                            <span className="size-1.5 rounded-full bg-emerald-500" />
                            <span>
                              {interval.startTime}–{interval.endTime}
                            </span>
                            <button
                              type="button"
                              onClick={() => handleRemoveAvailableInterval(day, interval)}
                              title={`Bỏ khung giờ nhận việc ${interval.startTime}–${interval.endTime}`}
                              className="grid size-3.5 place-items-center rounded-full text-emerald-700 hover:bg-emerald-600 hover:text-white transition-colors"
                            >
                              ×
                            </button>
                          </span>
                        ))
                      )}

                      {/* Hiển thị trực tiếp các ca đã chốt (CONFIRMED) rơi vào thứ này */}
                      {dayConfirmedShifts.map((cs) => (
                        <a
                          key={cs.id}
                          href="#/seeker/applications"
                          title={`Đã chốt ca: ${cs.jobTitle} (${cs.companyName}) ngày ${cs.workDate}. Hệ thống đã tự động khóa khung giờ này chống nhận trùng.`}
                          className="inline-flex items-center gap-1 rounded-lg border border-brand/30 bg-sky/80 px-2 py-0.5 tabular-nums text-[11px] font-bold text-brand hover:bg-sky transition-colors"
                        >
                          <span>🔒 Đã chốt {formatShortDateVi(cs.workDate)}:</span>
                          <span>
                            {cs.startTime.slice(0, 5)}–{cs.endTime.slice(0, 5)}
                          </span>
                        </a>
                      ))}
                    </div>
                  </div>

                  {/* Cột 3: Bật/tắt nhanh 3 ca (Sáng/Chiều/Tối) + Sao chép/Nghỉ */}
                  <div className="flex items-center justify-end gap-1.5 sm:shrink-0">
                    {/* 3 nút chọn nhanh ca nhận việc */}
                    <div className="inline-flex items-center rounded-xl border border-rule/80 bg-snow p-0.5 text-[11px] font-semibold">
                      {WORK_SHIFTS.map((shift) => {
                        const availableCountInShift = shift.hours.filter(
                          (h) => !busySet.has(`${day}-${formatHour(h)}`)
                        ).length
                        const isFullShift = availableCountInShift === shift.hours.length
                        const isPartialShift =
                          availableCountInShift > 0 && !isFullShift

                        return (
                          <button
                            key={shift.key}
                            type="button"
                            onClick={() => handleToggleDayShift(day, shift.hours)}
                            title={`Ca ${shift.label} (${shift.rangeLabel}) — Bấm để bật/tắt nhận việc`}
                            className={`rounded-lg px-2.5 py-1 transition-all cursor-pointer ${
                              isFullShift
                                ? "bg-emerald-600 text-white font-bold shadow-2xs"
                                : isPartialShift
                                ? "bg-emerald-100 text-emerald-800 font-bold"
                                : "text-ink-soft hover:bg-white hover:text-navy"
                            }`}
                          >
                            {shift.label}
                          </button>
                        )
                      })}
                    </div>

                    {["T2", "T3", "T4", "T5", "T6"].includes(day) && (
                      <button
                        type="button"
                        onClick={() => handleCopyDayToWeekdays(day)}
                        title={`Sao chép lịch ${DAY_FULL_NAMES[day]} cho Thứ 2 – Thứ 6`}
                        className="grid size-7 place-items-center rounded-lg text-ink-soft hover:bg-sky/60 hover:text-brand transition-colors cursor-pointer"
                      >
                        <svg className="size-3.5" fill="none" viewBox="0 0 24 24" stroke="currentColor" strokeWidth={2}>
                          <path strokeLinecap="round" strokeLinejoin="round" d="M8 16H6a2 2 0 01-2-2V6a2 2 0 012-2h8a2 2 0 012 2v2m-6 12h8a2 2 0 002-2v-8a2 2 0 00-2-2h-8a2 2 0 00-2 2v8a2 2 0 002 2z" />
                        </svg>
                      </button>
                    )}

                    {!isDayOff && (
                      <button
                        type="button"
                        onClick={() => handleSetDayOff(day)}
                        title={`Đặt ${DAY_FULL_NAMES[day]} thành Nghỉ / Không nhận ca`}
                        className="grid size-7 place-items-center rounded-lg text-ink-soft hover:bg-rose-50 hover:text-rose-600 transition-colors cursor-pointer"
                      >
                        <svg className="size-3.5" fill="none" viewBox="0 0 24 24" stroke="currentColor" strokeWidth={2}>
                          <path strokeLinecap="round" strokeLinejoin="round" d="M19 7l-.867 12.142A2 2 0 0116.138 21H7.862a2 2 0 01-1.995-1.858L5 7m5 4v6m4-6v6m1-10V4a1 1 0 00-1-1h-4a1 1 0 00-1 1v3M4 7h16" />
                        </svg>
                      </button>
                    )}
                  </div>
                </div>
              </div>
            )
          })}
        </div>
      </Card>

      {/* 2. CA LÀM SẮP TỚI ĐÃ CHỐT (CHỐNG NHẬN TRÙNG CA) */}
      <Card
        className="mt-6"
        title="Ca làm sắp tới đã chốt (Tự động khóa chống trùng giờ)"
        aside={
          <a
            href="#/seeker/applications"
            className="text-xs font-semibold text-brand hover:underline"
          >
            Quản lý việc của tôi →
          </a>
        }
      >
        {loadingConfirmed ? (
          <p className="py-2 text-xs text-ink-soft">Đang kiểm tra các ca làm đã chốt...</p>
        ) : confirmedShifts.length > 0 ? (
          <div className="space-y-2.5">
            <p className="text-xs text-ink-soft">
              Những khung giờ dưới đây đã được hệ thống <strong>tự động khóa</strong>. Khi bạn nhận ca này, các đơn trùng giờ khác đã tự động rút và AI sẽ không gợi ý việc trùng vào các khung giờ này.
            </p>
            <ul className="divide-y divide-rule rounded-2xl border border-rule bg-snow/40">
              {confirmedShifts.map((item) => {
                const dayKey = getDayKeyFromDateStr(item.workDate)
                return (
                  <li
                    key={item.id}
                    className="flex flex-wrap items-center justify-between gap-3 p-3.5"
                  >
                    <div className="flex flex-wrap items-center gap-2.5">
                      <span className="inline-flex items-center gap-1 rounded-lg bg-brand/10 border border-brand/20 px-2.5 py-1 font-display text-xs font-bold text-brand">
                        🔒 {dayKey ? DAY_FULL_NAMES[dayKey] : ""}, {formatShortDateVi(item.workDate)}
                      </span>
                      <span className="rounded-lg bg-white border border-rule px-2.5 py-1 tabular-nums text-xs font-bold text-navy">
                        {item.startTime.slice(0, 5)} – {item.endTime.slice(0, 5)}
                      </span>
                      <div>
                        <span className="text-sm font-bold text-navy">{item.jobTitle}</span>
                        <span className="ml-2 text-xs text-ink-soft">· {item.companyName}</span>
                      </div>
                    </div>
                    <span className="rounded-full bg-emerald-50 border border-emerald-200 px-3 py-1 text-xs font-bold text-emerald-700">
                      Đã chốt ca
                    </span>
                  </li>
                )
              })}
            </ul>
          </div>
        ) : (
          <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-dashed border-rule bg-snow/40 px-4 py-3 text-xs text-ink-soft">
            <span>
              🔒 Bạn chưa có ca làm sắp tới nào ở trạng thái <strong>Đã chốt ca</strong>. Ngay khi bạn xác nhận nhận một ca làm việc, ca đó sẽ hiện tại đây và hệ thống sẽ tự động chặn nhận trùng giờ.
            </span>
            <a
              href="#/seeker/offers"
              className="shrink-0 font-semibold text-brand hover:underline"
            >
              Xem lời mời nhận việc →
            </a>
          </div>
        )}
      </Card>

      {/* 3. BÁO NGHỈ ĐỘT XUẤT / LỊCH THI (TÙY CHỌN) */}
      <Card
        className="mt-6"
        title="Báo nghỉ đột xuất theo ngày cụ thể (Tùy chọn)"
        aside={
          <Button
            variant="accent"
            onClick={() => setOpenAddDate(true)}
            className="!px-3.5 !py-1.5 !text-xs font-semibold"
          >
            + Thêm ngày nghỉ
          </Button>
        }
      >
        {specificDates.length > 0 ? (
          <ul className="divide-y divide-rule">
            {specificDates.map((item) => (
              <li
                key={item.id}
                className="flex items-center justify-between py-3 first:pt-0 last:pb-0"
              >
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
          <p className="py-1 text-xs text-ink-soft">
            Chỉ cần thêm khi bạn có ngày bận bất thường (thi học kỳ, việc riêng...) trùng vào ca làm thường ngày.
          </p>
        )}
      </Card>

      {/* Modal Thêm ngày nghỉ đột xuất */}
      {openAddDate && (
        <Modal
          title="Thêm ngày nghỉ đột xuất / Lịch thi"
          onClose={() => setOpenAddDate(false)}
        >
          <form onSubmit={handleAddSpecificDate} className="space-y-4">
            {addError && (
              <p className="rounded-xl bg-danger/10 p-3 text-xs text-danger">{addError}</p>
            )}
            <Field
              label="Ngày nghỉ *"
              type="date"
              value={newDate.busyDate}
              onChange={(e) => setNewDate({ ...newDate, busyDate: e.target.value })}
              required
            />
            <div className="grid grid-cols-2 gap-3">
              <Field
                label="Từ giờ *"
                type="time"
                value={newDate.startTime}
                onChange={(e) => setNewDate({ ...newDate, startTime: e.target.value })}
                required
              />
              <Field
                label="Đến giờ *"
                type="time"
                value={newDate.endTime}
                onChange={(e) => setNewDate({ ...newDate, endTime: e.target.value })}
                required
              />
            </div>
            <Field
              label="Lý do (tùy chọn)"
              placeholder="Ví dụ: Thi kết thúc học phần"
              value={newDate.note}
              onChange={(e) => setNewDate({ ...newDate, note: e.target.value })}
            />
            <div className="mt-6 flex justify-end gap-3">
              <Button type="button" variant="ghost" onClick={() => setOpenAddDate(false)}>
                Hủy
              </Button>
              <Button type="submit" disabled={adding}>
                {adding ? "Đang lưu..." : "Lưu ngày nghỉ"}
              </Button>
            </div>
          </form>
        </Modal>
      )}

      {/* Modal Xác nhận xóa ngày nghỉ đột xuất */}
      {dateToDelete && (
        <Modal title="Xác nhận xóa ngày nghỉ" onClose={() => setDateToDelete(null)}>
          <div className="space-y-4">
            <p className="text-sm text-ink-soft">
              Bạn có chắc chắn muốn xóa ngày nghỉ đột xuất này?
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
            </div>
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

      {/* 4. MỤC CA LÀM KHỚP LỊCH AI MATCHING */}
      <div className="mb-4 mt-10 flex items-end justify-between gap-3">
        <div>
          <h2 className="font-display text-2xl font-extrabold text-navy">
            Ca làm khớp với khung giờ của bạn
          </h2>
          <p className="mt-1 text-sm text-ink-soft">
            Tự động lọc theo khung giờ nhận việc và loại trừ những khoảng thời gian bạn đã chốt ca khác.
          </p>
        </div>
        <a href="#/jobs?tab=matching" className="text-sm font-semibold text-brand hover:underline">
          Xem tất cả việc khớp lịch →
        </a>
      </div>

      {loadingMatches ? (
        <div className="grid gap-4 md:grid-cols-2">
          {[1, 2, 3, 4].map((i) => (
            <div
              key={i}
              className="h-40 animate-pulse rounded-3xl border border-rule bg-white p-5"
            >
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
            const percent = Math.round(
              m.matchScore > 1 ? m.matchScore : m.matchScore * 100
            )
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
                        <span className="text-xs text-ink-soft">
                          · Cách {m.distanceKm.toFixed(1)} km
                        </span>
                      </div>
                      <h3
                        className="mt-2 font-display text-lg font-semibold leading-snug truncate group-hover:text-brand"
                        title={m.title}
                      >
                        {m.title}
                      </h3>
                      <p className="mt-0.5 text-sm text-ink-soft truncate">
                        <span className="font-medium text-ink">{m.companyName}</span> ·{" "}
                        {m.category}
                      </p>
                    </div>
                    <div className="shrink-0 text-right">
                      <span className="rounded-full bg-lilac/70 px-3 py-1 text-xs font-bold text-[#4c27b8]">
                        {Number(m.salaryPerHour).toLocaleString("vi-VN")}đ/h
                      </span>
                    </div>
                  </div>

                  {m.explanation?.highlights &&
                    m.explanation.highlights.length > 0 && (
                      <div className="mt-3 flex flex-wrap gap-1.5 border-t border-rule/60 pt-3">
                        {m.explanation.highlights.slice(0, 3).map((h, idx) => (
                          <span
                            key={idx}
                            className="inline-flex items-center gap-1 rounded-md bg-snow px-2 py-0.5 text-[11px] font-medium text-ink-soft"
                          >
                            <svg
                              className="size-3 text-emerald-600 shrink-0"
                              fill="currentColor"
                              viewBox="0 0 20 20"
                            >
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
          <p className="font-display text-base font-semibold text-ink">
            Chưa tìm thấy ca làm phù hợp với khung giờ hiện tại
          </p>
          <p className="mt-1 text-sm text-ink-soft">
            Hãy bật thêm khung giờ nhận việc trong tuần hoặc cập nhật mức lương và bán kính trong mục Tiêu chí tìm việc.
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
