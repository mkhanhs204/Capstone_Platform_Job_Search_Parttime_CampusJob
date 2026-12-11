import { workOccurrences, vietnamDate, isCalendarRangeValid } from "../../api/workCalendar"
import { formatWorkSummary } from "../../api/applicationWork"
import { useEffect, useMemo, useState, useRef } from "react"
import { JobCard } from "../../components/JobCard"
import { Card, Modal, SeekerShell, initials } from "../../components/seeker"
import { ConfirmDialog } from "../../components/ConfirmDialog"
import { Button, Field } from "../../components/ui"
import { actions, useStore } from "../../store"
import {
  applicationsApi,
  formatShiftSalaryVi,
  getErrorMessage,
  jobsApi,
  type SeekerApplicationSummaryDto as ApplicationSummaryDto,
  type MatchingJobDto,
  type SpecificBusyDateItemDto,
} from "../../api"
import {
  FRONTEND_DAYS,
  DAY_FULL_NAMES,
  HOURLY_SLOTS,
  CYCLE_HOURS,
  formatHour,
  getDayFreeIntervals,
  expandIntervalToKeys,
  normalizeBusyKeys,
  type FrontendDay,
  type TimeInterval,
} from "../../api/scheduleMapper"
import {
  isNightShift,
  isOvernightShift,
  getOvernightEndPeriodVi,
  getShiftDurationMinutes,
  formatShiftDurationVi,
  formatShiftTimeRange,
} from "../../utils/shiftTimeHelper"

// 24 tiếng trong ngày phục vụ tùy chỉnh linh hoạt
const START_HOURS = Array.from({ length: 24 }, (_, i) => i) // 0 -> 23

// 4 ca làm việc tiêu chuẩn phủ kín 24h trong ngày (Sáng, Chiều, Tối, Đêm)
// Ca Đêm (22:00–06:00) của ngày D ánh xạ [22..23] ngày D + [00..05] ngày kế tiếp (D+1) để khớp Backend MatchingCoordinator
const WORK_SHIFTS = [
  { key: "morning", label: "Sáng", rangeLabel: "06:00–12:00", startHour: 6, endHour: 12 },
  { key: "afternoon", label: "Chiều", rangeLabel: "12:00–17:00", startHour: 12, endHour: 17 },
  { key: "evening", label: "Tối", rangeLabel: "17:00–22:00", startHour: 17, endHour: 22 },
  { key: "night", label: "Đêm", rangeLabel: "22:00–06:00", startHour: 22, endHour: 6 },
] as const

// 5 ca nhận việc phổ biến trong popup chọn giờ (bao gồm Ca Đêm qua 00:00 hôm sau)
const POPUP_SHIFT_PRESETS = [
  {
    id: "morning",
    label: "Ca Sáng",
    icon: "☀️",
    start: 6,
    end: 12,
    timeStr: "06:00 – 12:00",
    desc: "6 tiếng / ngày",
    activeClass:
      "border-amber-400 bg-amber-50/80 text-amber-950 ring-2 ring-amber-300 shadow-md shadow-amber-200/50",
    badgeClass: "bg-amber-100 text-amber-800",
  },
  {
    id: "afternoon",
    label: "Ca Chiều",
    icon: "🌤️",
    start: 12,
    end: 18,
    timeStr: "12:00 – 18:00",
    desc: "6 tiếng / ngày",
    activeClass:
      "border-sky-400 bg-sky-50/80 text-sky-950 ring-2 ring-sky-300 shadow-md shadow-sky-200/50",
    badgeClass: "bg-sky-100 text-sky-800",
  },
  {
    id: "evening",
    label: "Ca Tối",
    icon: "🌆",
    start: 18,
    end: 22,
    timeStr: "18:00 – 22:00",
    desc: "4 tiếng / ngày",
    activeClass:
      "border-indigo-400 bg-indigo-50/80 text-indigo-950 ring-2 ring-indigo-300 shadow-md shadow-indigo-200/50",
    badgeClass: "bg-indigo-100 text-indigo-800",
  },
  {
    id: "night",
    label: "Ca Đêm",
    icon: "🌌",
    start: 22,
    end: 6,
    timeStr: "22:00 – 06:00",
    desc: "8 tiếng qua đêm",
    activeClass:
      "border-indigo-500 bg-indigo-50/90 text-indigo-950 ring-2 ring-indigo-400 shadow-md shadow-indigo-300/50",
    badgeClass: "bg-indigo-100 text-indigo-800",
  },
  {
    id: "allday",
    label: "Cả Ngày",
    icon: "⚡",
    start: 6,
    end: 22,
    timeStr: "06:00 – 22:00",
    desc: "16 tiếng tối đa",
    activeClass:
      "border-emerald-400 bg-emerald-50/80 text-emerald-950 ring-2 ring-emerald-300 shadow-md shadow-emerald-200/50",
    badgeClass: "bg-emerald-100 text-emerald-800",
  },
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

function formatBusyDateVi(dateStr: string): string {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(dateStr.trim())
  if (!match) return dateStr
  const [, year, month, day] = match
  const utcDate = new Date(Date.UTC(Number(year), Number(month) - 1, Number(day), 12, 0, 0))
  const weekdays = ["Chủ Nhật", "Thứ Hai", "Thứ Ba", "Thứ Tư", "Thứ Năm", "Thứ Sáu", "Thứ Bảy"]
  return `${weekdays[utcDate.getUTCDay()]}, ${day}/${month}/${year}`
}

export default function Schedule() {
  const { busy: rawBusy, scheduleOverview, savedItems, user } = useStore()
  const [saved, setSaved] = useState(false)
  const [loadingSchedule, setLoadingSchedule] = useState(true)
  const [scheduleLoadError, setScheduleLoadError] = useState("")
  const [savingSchedule, setSavingSchedule] = useState(false)
  const [scheduleSaveError, setScheduleSaveError] = useState("")
  const [deleteError, setDeleteError] = useState("")
  const savedTimerRef = useRef<number | null>(null)
  const saveReqSeqRef = useRef(0)

  const jobsById = useMemo(() => {
    const map = new Map<number, { companyAvatarUrl?: string | null; address?: string }>()
    for (const j of savedItems || []) {
      map.set(Number(j.jobId), { companyAvatarUrl: j.companyAvatarUrl, address: j.address })
    }
    return map
  }, [savedItems])

  // Thanh thêm nhanh khung giờ nhận việc cho nhiều ngày & Modal 2 bước
  const [selectedDays, setSelectedDays] = useState<FrontendDay[]>(["T2", "T3", "T4", "T5", "T6"])
  const [startHour, setStartHour] = useState<number>(17)
  const [endHour, setEndHour] = useState<number>(22)
  const [isAddModalOpen, setIsAddModalOpen] = useState(false)
  const [addModalStep, setAddModalStep] = useState<1 | 2>(1)

  // Danh sách các ca làm việc đã chốt (CONFIRMED) sắp tới để hiển thị chống trùng lịch
  const [confirmedShifts, setConfirmedShifts] = useState<ApplicationSummaryDto[]>([])
  const [loadingConfirmed, setLoadingConfirmed] = useState(false)
  const [confirmedError,setConfirmedError] = useState("")
  const [calendarFrom,setCalendarFrom] = useState(vietnamDate())
  const [calendarTo,setCalendarTo] = useState(vietnamDate(new Date(Date.now()+30*86400000)))
  const calendarRequest = useRef(0)

  // Specific busy date modal states
  const [openAddDate, setOpenAddDate] = useState(false)
  const [newDate, setNewDate] = useState({
    busyDate: vietnamDate(),
    startTime: "08:00",
    endTime: "11:30",
    note: "",
  })
  const [adding, setAdding] = useState(false)
  const [addError, setAddError] = useState("")

  // Delete Confirmation Modal state
  const [dateToDelete, setDateToDelete] = useState<SpecificBusyDateItemDto | null>(null)
  const [bulkScheduleConfirm, setBulkScheduleConfirm] = useState<"select_all" | "clear_all" | null>(null)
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
    const request = ++calendarRequest.current
    const token = localStorage.getItem("cjs_access_token")
    setLoadingConfirmed(true);setConfirmedShifts([]);setConfirmedError("")
    if (!isCalendarRangeValid(calendarFrom, calendarTo)) {
      setConfirmedError("Vui lòng chọn khoảng ngày hợp lệ, tối đa 367 ngày.");setLoadingConfirmed(false);return
    }
    const current = () => calendarRequest.current === request && localStorage.getItem("cjs_access_token") === token
    try {
      const items: ApplicationSummaryDto[]=[]
      for(let pageNumber=1;;pageNumber++) {
        const page = await applicationsApi.getSeekerApplications({pageNumber,pageSize:50,status:"CONFIRMED"})
        if(!current())return
        items.push(...page.items)
        if(!page.hasNextPage || !page.items.length)break
      }
      if(current())setConfirmedShifts(items.flatMap(item=>workOccurrences(item,calendarFrom,calendarTo))
        .sort((a,b)=>a.workDate.localeCompare(b.workDate)||a.startTime.localeCompare(b.startTime)))
    } catch { if(current())setConfirmedError("Không thể tải lịch đã nhận. Vui lòng thử lại.") }
    finally { if(current())setLoadingConfirmed(false) }
  }
  const loadWeeklySchedule = async () => {
    setLoadingSchedule(true)
    setScheduleLoadError("")
    const res = await actions.fetchSchedule()
    if (!res) {
      setScheduleLoadError("Không thể tải lịch cá nhân từ máy chủ. Vui lòng thử lại.")
    }
    setLoadingSchedule(false)
  }

  useEffect(()=>{void loadWeeklySchedule();loadMatchingJobs()},[])
  useEffect(()=>{loadConfirmedShifts();return ()=>{calendarRequest.current++}},[calendarFrom,calendarTo,user?.id])

  // Nhóm & chống trùng lặp các ca đã chốt (CONFIRMED) theo thứ trong tuần (vd: ca định kỳ nhiều tuần -> 1 huy hiệu kèm số buổi)
  const confirmedByDay = useMemo(() => {
    const map: Record<FrontendDay, Array<ApplicationSummaryDto & { occurrenceCount: number }>> = {
      T2: [],
      T3: [],
      T4: [],
      T5: [],
      T6: [],
      T7: [],
      CN: [],
    }
    const seenByDay: Record<FrontendDay, Map<string, ApplicationSummaryDto & { occurrenceCount: number }>> = {
      T2: new Map(),
      T3: new Map(),
      T4: new Map(),
      T5: new Map(),
      T6: new Map(),
      T7: new Map(),
      CN: new Map(),
    }
    for (const shift of confirmedShifts) {
      const dayKey = getDayKeyFromDateStr(shift.workDate)
      if (!dayKey) continue
      const dedupKey = `${shift.jobId}|${shift.startTime || ""}|${shift.endTime || ""}`
      const existing = seenByDay[dayKey].get(dedupKey)
      if (existing) {
        existing.occurrenceCount += 1
      } else {
        const entry = { ...shift, occurrenceCount: 1 }
        seenByDay[dayKey].set(dedupKey, entry)
        map[dayKey].push(entry)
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

  const flashSaved = () => {
    setSaved(true)
    if (savedTimerRef.current !== null) {
      window.clearTimeout(savedTimerRef.current)
    }
    savedTimerRef.current = window.setTimeout(() => {
      setSaved(false)
      savedTimerRef.current = null
    }, 1800)
  }

  const persistWeeklyBusy = async (saveTask: () => Promise<void>) => {
    const seq = ++saveReqSeqRef.current
    setSavingSchedule(true)
    setScheduleSaveError("")
    setSaved(false)
    try {
      await saveTask()
      if (seq !== saveReqSeqRef.current) return
      flashSaved()
      await loadMatchingJobs()
    } catch (err) {
      if (seq !== saveReqSeqRef.current) return
      setScheduleSaveError(
        getErrorMessage(err) || "Không thể lưu lịch nhận việc lên máy chủ. Thay đổi đã được hoàn tác."
      )
    } finally {
      if (seq === saveReqSeqRef.current) {
        setSavingSchedule(false)
      }
    }
  }

  const syncBusySet = (nextSet: Set<string>) => {
    void persistWeeklyBusy(() => actions.setBusy(Array.from(nextSet)))
  }

  const toggleSelectedDay = (day: FrontendDay) => {
    setSelectedDays((prev) =>
      prev.includes(day) ? prev.filter((d) => d !== day) : [...prev, day]
    )
  }

  const handleStartHourChange = (newStart: number) => {
    setStartHour(newStart)
    const currentDuration =
      newStart === endHour ? 0 : endHour > newStart ? endHour - newStart : 24 - newStart + endHour
    if (currentDuration <= 0 || currentDuration > 16) {
      setEndHour((newStart + 4) % 24)
    }
  }

  // Thêm khung giờ NHẬN VIỆC cho các ngày đã chọn (hỗ trợ cả ca ngày và ca đêm qua 00:00)
  const handleAddAvailableRange = () => {
    if (selectedDays.length === 0 || startHour === endHour) return
    const keys = expandIntervalToKeys(selectedDays, startHour, endHour)
    const next = new Set(busySet)
    keys.forEach((k) => next.delete(k))
    syncBusySet(next)
    setIsAddModalOpen(false)
  }

  const durationHours = useMemo(() => {
    if (startHour === endHour) return 0
    return endHour > startHour ? endHour - startHour : 24 - startHour + endHour
  }, [startHour, endHour])

  const isSelectedOvernight = useMemo(() => {
    return endHour <= startHour && startHour !== endHour
  }, [startHour, endHour])

  const availableEndHourOptions = useMemo(() => {
    const options: { value: number; label: string }[] = []
    for (let step = 1; step <= 16; step++) {
      const h = (startHour + step) % 24
      const isNextDay = startHour + step >= 24
      const timeStr = formatHour(h)
      let label = `${timeStr} (${step} tiếng)`
      if (isNextDay) {
        const periodStr = getOvernightEndPeriodVi(timeStr)
        label = `${timeStr} (${periodStr} · ${step} tiếng)`
      }
      options.push({ value: h, label })
    }
    return options
  }, [startHour])

  // Bật/tắt nhanh 1 ca (Sáng / Chiều / Tối / Đêm) của 1 ngày (ca Đêm 22:00–06:00 tự nối sang 00:00–06:00 ngày hôm sau)
  const handleToggleDayShift = (day: FrontendDay, startHour: number, endHour: number) => {
    const shiftKeys = expandIntervalToKeys([day], startHour, endHour)
    const next = new Set(busySet)
    const isAllAvailable = shiftKeys.every((k) => !next.has(k))
    for (const key of shiftKeys) {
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
    const freeIntervals = getDayFreeIntervals(day, busySet)
    for (const interval of freeIntervals) {
      expandIntervalToKeys([day], interval.startHour, interval.endHour).forEach((k) => next.add(k))
    }
    for (const s of HOURLY_SLOTS) {
      next.add(`${day}-${s.timeStr}`)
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

  // Mẫu nhanh Ca đêm: 22:00 -> 06:00 sáng hôm sau cho các ngày T2–T6 và cả tuần
  const handlePresetNight = () => {
    const next = buildAllBusySet()
    const weekdays: FrontendDay[] = ["T2", "T3", "T4", "T5", "T6"]
    expandIntervalToKeys(weekdays, 22, 6).forEach((k) => next.delete(k))
    expandIntervalToKeys(["T7", "CN"], 22, 6).forEach((k) => next.delete(k))
    syncBusySet(next)
  }

  const handleSelectAllWeek = () => {
    setBulkScheduleConfirm("select_all")
  }

  const handleClearAllWeek = () => {
    setBulkScheduleConfirm("clear_all")
  }

  const executeBulkScheduleAction = () => {
    const action = bulkScheduleConfirm
    setBulkScheduleConfirm(null)
    if (action === "select_all") {
      void persistWeeklyBusy(() => actions.clearBusy())
    } else if (action === "clear_all") {
      syncBusySet(buildAllBusySet())
    }
  }

  // Add Specific Date
  const handleAddSpecificDate = async (e: React.FormEvent) => {
    e.preventDefault()
    setAddError("")
    const todayVn = vietnamDate()
    if (!newDate.busyDate) return setAddError("Vui lòng chọn ngày nghỉ.")
    if (newDate.busyDate < todayVn) return setAddError("Ngày nghỉ không được nằm trong quá khứ.")
    if (!newDate.startTime || !newDate.endTime) return setAddError("Vui lòng nhập khung giờ nghỉ.")
    const startHhMm = newDate.startTime.slice(0, 5)
    const endHhMm = newDate.endTime.slice(0, 5)
    if (startHhMm >= endHhMm) {
      return setAddError("Giờ kết thúc phải lớn hơn giờ bắt đầu trong cùng ngày.")
    }
    if (newDate.note.trim().length > 255) {
      return setAddError("Lý do không được vượt quá 255 ký tự.")
    }

    setAdding(true)
    try {
      await actions.addSpecificBusyDate({
        busyDate: newDate.busyDate,
        startTime: startHhMm,
        endTime: endHhMm,
        note: newDate.note.trim() || undefined,
      })
      setOpenAddDate(false)
      setNewDate({
        busyDate: vietnamDate(),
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
    setDeleteError("")
    try {
      await actions.deleteSpecificBusyDate(dateToDelete.id)
      setDateToDelete(null)
      loadMatchingJobs()
    } catch (err) {
      setDeleteError(getErrorMessage(err))
    } finally {
      setDeleting(false)
    }
  }

  const specificDates = scheduleOverview?.specificBusyDates ?? []

  return (
    <SeekerShell
      active="schedule"
      title="Lịch cá nhân"
      intro="Đăng ký khung giờ sẵn sàng đi làm trong tuần và theo dõi các ca làm sắp tới đã chốt."
      action={
        <a
          href="/preferences"
          className="inline-flex items-center gap-1.5 rounded-full border border-rule bg-white px-3.5 py-1.5 text-xs font-bold text-navy shadow-2xs hover:border-brand/40 hover:text-brand transition-colors"
        >
          <span>🎯 Tiêu chí & Trọng số →</span>
        </a>
      }
    >
      {/* Thanh hướng dẫn nhanh gọn gàng */}
      <div className="mb-5 flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-brand/15 bg-gradient-to-r from-sky/60 via-white to-emerald-50/50 px-4 py-3 text-xs">
        <div className="flex flex-wrap items-center gap-x-5 gap-y-2">
          <span className="inline-flex items-center gap-1.5 font-semibold text-navy">
            <span className="grid size-5 place-items-center rounded-full bg-brand text-[10px] font-bold text-white">
              1
            </span>
            Chọn nhanh <strong>Sáng · Chiều · Tối · Ca đêm</strong> hoặc khoảng giờ
          </span>
          <span className="inline-flex items-center gap-1.5 font-semibold text-navy">
            <span className="grid size-5 place-items-center rounded-full bg-indigo-600 text-[10px] font-bold text-white">
              2
            </span>
            Hỗ trợ tìm việc & nhận việc <strong>ca đêm qua 00:00</strong>
          </span>
          <span className="inline-flex items-center gap-1.5 font-semibold text-navy">
            <span className="grid size-5 place-items-center rounded-full bg-emerald-600 text-[10px] font-bold text-white">
              3
            </span>
            Tự động khóa ca đã chốt & Nổi bật nhãn <strong className="text-emerald-700">Khớp lịch</strong>
          </span>
        </div>
      </div>

      {/* 1. KHUNG GIỜ NHẬN VIỆC TRONG TUẦN */}
      {loadingSchedule && !scheduleOverview && (
        <div role="status" className="mb-4 rounded-2xl border border-rule bg-snow/70 px-4 py-3 text-xs font-medium text-ink-soft">
          Đang tải lịch cá nhân từ máy chủ...
        </div>
      )}
      {scheduleLoadError && (
        <div role="alert" className="mb-4 flex items-center justify-between gap-3 rounded-2xl border border-rose-200 bg-rose-50 px-4 py-3 text-xs font-semibold text-rose-700">
          <span>⚠️ {scheduleLoadError}</span>
          <button
            type="button"
            onClick={() => void loadWeeklySchedule()}
            className="shrink-0 rounded-lg border border-rose-300 bg-white px-3 py-1 text-xs font-bold text-rose-700 hover:bg-rose-100 cursor-pointer"
          >
            Thử lại
          </button>
        </div>
      )}
      <Card
        title="Lịch nhận ca cố định hàng tuần"
        aside={
          <div className="flex items-center gap-2.5">
            {savingSchedule && (
              <span
                role="status"
                className="inline-flex items-center gap-1 rounded-full bg-sky px-2.5 py-1 text-xs font-semibold text-brand"
              >
                <span className="size-1.5 animate-pulse rounded-full bg-brand" /> Đang lưu...
              </span>
            )}
            {!savingSchedule && saved && (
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
        {scheduleSaveError && (
          <div
            role="alert"
            className="mb-4 flex items-center justify-between gap-3 rounded-xl border border-rose-200 bg-rose-50 px-3.5 py-2.5 text-xs font-medium text-rose-700"
          >
            <span>{scheduleSaveError}</span>
            <button
              type="button"
              onClick={() => setScheduleSaveError("")}
              className="font-bold underline cursor-pointer shrink-0"
            >
              Đóng
            </button>
          </div>
        )}
        {/* Thanh thiết lập nhanh & Nút Thêm giờ nhận việc */}
        <div className="mb-4 flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-rule/80 bg-snow/60 p-3 sm:p-3.5">
          {/* Mẫu lịch sinh viên 1 chạm & Hành động nhanh */}
          <div className="flex flex-wrap items-center gap-2 text-xs">
            <span className="font-bold text-navy mr-0.5 flex items-center gap-1">
              <span>⚡</span>
              <span>Mẫu nhanh:</span>
            </span>
            <button
              type="button"
              onClick={handlePresetAfternoonEvening}
              title="Nhận ca Chiều & Tối từ T2–T6 và cả ngày Cuối tuần"
              className="rounded-xl border border-rule bg-white px-3 py-1.5 font-semibold text-ink hover:border-brand/40 hover:bg-sky/40 hover:text-brand transition-all cursor-pointer shadow-2xs"
            >
              🌤️ Chiều & Tối T2–T6
            </button>
            <button
              type="button"
              onClick={handlePresetMorningEvening}
              title="Nhận ca Sáng & Tối từ T2–T6 và cả ngày Cuối tuần"
              className="rounded-xl border border-rule bg-white px-3 py-1.5 font-semibold text-ink hover:border-brand/40 hover:bg-sky/40 hover:text-brand transition-all cursor-pointer shadow-2xs"
            >
              ☀️ Sáng & Tối T2–T6
            </button>
            <button
              type="button"
              onClick={handlePresetEveningAndWeekend}
              title="Nhận Ca tối từ T2–T6 và cả ngày Cuối tuần"
              className="rounded-xl border border-rule bg-white px-3 py-1.5 font-semibold text-ink hover:border-brand/40 hover:bg-sky/40 hover:text-brand transition-all cursor-pointer shadow-2xs"
            >
              🌙 Ca tối T2–T6
            </button>
            <button
              type="button"
              onClick={handlePresetNight}
              title="Nhận Ca đêm (22:00–06:00 sáng hôm sau) từ T2–T6 và cả ngày Cuối tuần"
              className="rounded-xl border border-indigo-200/90 bg-indigo-50/70 px-3 py-1.5 font-semibold text-indigo-900 hover:border-indigo-400 hover:bg-indigo-100 hover:text-indigo-950 transition-all cursor-pointer shadow-2xs"
            >
              🌌 Ca đêm T2–T6
            </button>

            <div className="mx-0.5 h-4 w-px bg-rule/70" />

            <button
              type="button"
              onClick={handleSelectAllWeek}
              className="rounded-xl border border-emerald-200/80 bg-emerald-50/70 px-3 py-1.5 font-semibold text-emerald-800 hover:bg-emerald-100 hover:text-emerald-900 transition-colors cursor-pointer"
            >
              Nhận cả tuần
            </button>
            <button
              type="button"
              onClick={handleClearAllWeek}
              className="rounded-xl border border-rule bg-white px-3 py-1.5 font-semibold text-rose-600 hover:bg-rose-50 hover:border-rose-200 transition-colors cursor-pointer"
            >
              Xóa trống
            </button>
          </div>

          {/* Nút mở popup Thêm giờ nhận việc nổi bật */}
          <button
            type="button"
            onClick={() => {
              setAddModalStep(1)
              setIsAddModalOpen(true)
            }}
            className="inline-flex items-center gap-2 rounded-xl bg-gradient-to-r from-brand to-brand-deep px-4 py-2 font-display text-xs sm:text-sm font-bold text-white shadow-md shadow-brand/20 hover:from-brand-deep hover:to-navy hover:shadow-lg hover:-translate-y-0.5 active:translate-y-0 transition-all cursor-pointer whitespace-nowrap"
          >
            <span className="text-sm font-black leading-none">➕</span>
            <span>Thêm giờ nhận việc</span>
          </button>
        </div>

        {!loadingSchedule && scheduleOverview?.hasConfiguredWeeklySchedule === false && (
          <div
            role="status"
            className="mb-3 flex flex-wrap items-center justify-between gap-2 rounded-2xl border border-amber-200 bg-amber-50/90 px-4 py-3 text-xs sm:text-sm text-amber-950"
          >
            <p className="leading-relaxed">
              <strong className="font-semibold">Bạn chưa cấu hình lịch mong muốn nhận việc cá nhân.</strong>{" "}
              Hãy chọn nhanh một mẫu khung giờ bên dưới, bấm <strong>➕ Thêm giờ nhận việc</strong>, hoặc bấm <strong>Nhận cả tuần</strong> để hệ thống chấm điểm khớp lịch chính xác.
            </p>
          </div>
        )}

        {/* DANH SÁCH 7 NGÀY — CHỈ HIỂN THỊ KHUNG GIỜ NHẬN VIỆC (MÀU XANH / MÀU CHÀM CA ĐÊM) + CA ĐÃ CHỐT */}
        <div className="divide-y divide-rule/80 overflow-hidden rounded-2xl border border-rule bg-white shadow-xs">
          {FRONTEND_DAYS.map((day) => {
            const freeIntervals = getDayFreeIntervals(day, busySet)
            const freeHours = freeIntervals.reduce((acc, item) => acc + item.duration, 0)
            const isAllDayAvailable = freeHours === 24
            const isDaytimeAllAvailable =
              freeHours === 16 &&
              freeIntervals.length === 1 &&
              freeIntervals[0].startTime === "06:00" &&
              freeIntervals[0].endTime === "22:00"
            const isDayOff = freeHours === 0
            const dayConfirmedShifts = confirmedByDay[day] || []

            return (
              <div
                key={day}
                className="transition-colors hover:bg-snow/70"
              >
                {/* Dòng chính của từng ngày */}
                <div className="flex flex-col gap-2.5 p-3.5 sm:flex-row sm:items-center sm:justify-between sm:px-4">
                  {/* Nhóm Trái: Tên thứ + Các Chip Khung giờ nhận việc */}
                  <div className="flex flex-1 min-w-0 flex-col gap-2 sm:flex-row sm:items-center sm:gap-3">
                    {/* Cột 1: Tên thứ & số giờ nhận việc */}
                    <div className="flex items-center gap-2.5 sm:w-36 shrink-0">
                      <span
                        aria-hidden="true"
                        className={`grid size-9 shrink-0 place-items-center rounded-xl border font-display text-xs font-bold ${
                          isDayOff
                            ? "border-rule bg-snow text-ink-soft"
                            : "border-brand/10 bg-sky/65 text-brand-deep"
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
                            <span className="font-semibold text-emerald-800 tabular-nums">
                              Nhận việc: {freeHours}h
                            </span>
                          )}
                        </p>
                      </div>
                    </div>

                    {/* Cột 2: Các Chip khung giờ nhận việc + Nhãn Ca đã chốt (nếu có) */}
                    <div className="flex flex-1 min-w-0 flex-wrap items-center gap-1.5">
                      {isDayOff ? (
                        <span className="rounded-lg border border-rule/80 bg-snow px-2.5 py-1.5 text-xs leading-relaxed text-ink-soft">
                          Chưa đăng ký ca (Bấm Sáng / Chiều / Tối / Đêm bên phải để bật)
                        </span>
                      ) : isAllDayAvailable ? (
                        <span className="inline-flex max-w-full items-center gap-1.5 rounded-lg border border-emerald-200/70 bg-emerald-50 px-2.5 py-1 text-xs leading-relaxed font-semibold text-emerald-900">
                          <span aria-hidden="true" className="size-1.5 shrink-0 rounded-full bg-emerald-600" />
                          <span>Nhận việc trọn ngày 24/24 (gồm cả ca đêm)</span>
                          <button
                            type="button"
                            onClick={() => handleSetDayOff(day)}
                            title="Tắt nhận việc ngày này"
                            className="grid size-5 shrink-0 cursor-pointer place-items-center rounded-md text-xs font-bold text-emerald-800 transition-colors hover:bg-emerald-100"
                          >
                            ×
                          </button>
                        </span>
                      ) : isDaytimeAllAvailable ? (
                        <span className="inline-flex max-w-full items-center gap-1.5 rounded-lg border border-emerald-200/70 bg-emerald-50 px-2.5 py-1 text-xs leading-relaxed font-semibold text-emerald-900">
                          <span aria-hidden="true" className="size-1.5 shrink-0 rounded-full bg-emerald-600" />
                          <span>Nhận việc ca ngày (06:00–22:00)</span>
                          <button
                            type="button"
                            onClick={() => handleSetDayOff(day)}
                            title="Tắt nhận việc ngày này"
                            className="grid size-5 shrink-0 cursor-pointer place-items-center rounded-md text-xs font-bold text-emerald-800 transition-colors hover:bg-emerald-100"
                          >
                            ×
                          </button>
                        </span>
                      ) : (
                        freeIntervals.map((interval) => {
                          const isNight =
                            interval.isNight ||
                            interval.isOvernight ||
                            isNightShift(interval.startTime, interval.endTime)
                          const isOvernight =
                            interval.isOvernight ||
                            isOvernightShift(interval.startTime, interval.endTime)

                          return (
                            <span
                              key={`${day}-${interval.startTime}-${interval.endTime}`}
                              className={`inline-flex max-w-full flex-wrap items-center gap-1.5 rounded-lg border px-2.5 py-1 text-xs font-semibold tabular-nums ${
                                isNight
                                  ? "border-indigo-200/80 bg-indigo-50 text-indigo-900"
                                  : "border-emerald-200/70 bg-emerald-50 text-emerald-900"
                              }`}
                            >
                              <span
                                aria-hidden="true"
                                className={`size-1.5 shrink-0 rounded-full ${isNight ? "bg-indigo-600" : "bg-emerald-600"}`}
                              />
                              <span>
                                {interval.startTime}–{interval.endTime}
                              </span>
                              {isNight && (
                                <span className="rounded-md bg-indigo-100 px-1.5 py-0.5 text-[10px] font-semibold whitespace-nowrap text-indigo-800">
                                  {isOvernight ? "Ca qua đêm" : "Ca đêm"}
                                </span>
                              )}
                              <button
                                type="button"
                                onClick={() => handleRemoveAvailableInterval(day, interval)}
                                title={`Bỏ khung giờ nhận việc ${interval.startTime}–${interval.endTime}`}
                                className={`grid size-5 shrink-0 cursor-pointer place-items-center rounded-md text-xs font-bold transition-colors ${
                                  isNight ? "text-indigo-800 hover:bg-indigo-100" : "text-emerald-800 hover:bg-emerald-100"
                                }`}
                              >
                                ×
                              </button>
                            </span>
                          )
                        })
                      )}

                      {/* Hiển thị trực tiếp các ca đã chốt (CONFIRMED) rơi vào thứ này — Tông Cam Hổ Phách ấm áp */}
                      {dayConfirmedShifts.map((cs) => {
                        const isNight = isNightShift(cs.startTime, cs.endTime)
                        const isOvernight = isOvernightShift(cs.startTime, cs.endTime)
                        return (
                          <a
                            key={`${cs.jobId}:${cs.startTime}:${cs.endTime}`}
                            href="/applications"
                            title={`Đã chốt ca: ${cs.jobTitle} (${cs.companyName})`}
                            className="inline-flex max-w-full min-w-0 flex-wrap items-center gap-x-1.5 gap-y-1 rounded-lg border border-amber-200/80 bg-amber-50/75 px-2.5 py-1.5 text-xs leading-relaxed text-amber-950 transition-colors hover:border-amber-300 hover:bg-amber-50"
                          >
                            <span className="shrink-0 rounded-md bg-amber-100 px-1.5 py-0.5 text-[10px] leading-tight font-semibold whitespace-nowrap text-amber-900">
                              Đã chốt
                            </span>
                            <span className="min-w-0 flex-[1_1_10rem] font-semibold wrap-anywhere tabular-nums">{formatWorkSummary(cs)}</span>
                            {cs.occurrenceCount > 1 && (
                              <span className="shrink-0 rounded-md bg-amber-100 px-1.5 py-0.5 text-[10px] leading-tight font-semibold text-amber-900">
                                ×{cs.occurrenceCount}
                              </span>
                            )}
                            {isNight && (
                              <span className="shrink-0 rounded-md bg-indigo-50 px-1.5 py-0.5 text-[10px] leading-tight font-semibold whitespace-nowrap text-indigo-900">
                                {isOvernight ? "Qua đêm" : "Ca đêm"}
                              </span>
                            )}
                          </a>
                        )
                      })}
                    </div>
                  </div>

                  {/* Cột 3: Bật/tắt nhanh 4 ca (Sáng/Chiều/Tối/Đêm) + Xóa/Nghỉ */}
                  <div className="flex items-center justify-end gap-2 sm:shrink-0">
                    {/* 4 nút chọn nhanh ca nhận việc có gap tách biệt rõ ràng */}
                    <div
                      role="group"
                      aria-label={`Ca nhận việc ${DAY_FULL_NAMES[day]}`}
                      className="inline-flex items-center gap-1 rounded-xl border border-rule bg-snow p-1 text-xs font-semibold"
                    >
                      {WORK_SHIFTS.map((shift) => {
                        const shiftKeys = expandIntervalToKeys([day], shift.startHour, shift.endHour)
                        const availableCountInShift = shiftKeys.filter(
                          (k) => !busySet.has(k)
                        ).length
                        const isFullShift = availableCountInShift === shiftKeys.length
                        const isPartialShift =
                          availableCountInShift > 0 && !isFullShift
                        const isNight = shift.key === "night"

                        return (
                          <button
                            key={shift.key}
                            type="button"
                            aria-pressed={isPartialShift ? "mixed" : isFullShift}
                            onClick={() => handleToggleDayShift(day, shift.startHour, shift.endHour)}
                            title={`Ca ${shift.label} (${shift.rangeLabel}) — Bấm để bật/tắt nhận việc`}
                            className={`min-h-7 cursor-pointer rounded-lg border px-2 py-1 transition-colors ${
                              isFullShift
                                ? isNight
                                  ? "border-indigo-700 bg-indigo-700 text-white hover:bg-indigo-800"
                                  : "border-emerald-700 bg-emerald-700 text-white hover:bg-emerald-800"
                                : isPartialShift
                                ? isNight
                                  ? "border-dashed border-indigo-400 bg-indigo-50 text-indigo-900"
                                  : "border-dashed border-emerald-500 bg-emerald-50 text-emerald-900"
                                : "border-transparent text-ink-soft hover:border-rule hover:bg-white hover:text-navy"
                            }`}
                          >
                            {shift.label}
                          </button>
                        )
                      })}
                    </div>

                    <div className="flex items-center gap-0.5">
                      {!isDayOff && (
                        <button
                          type="button"
                          onClick={() => handleSetDayOff(day)}
                          title={`Đặt ${DAY_FULL_NAMES[day]} thành Nghỉ / Không nhận ca`}
                          className="grid size-8 shrink-0 cursor-pointer place-items-center rounded-lg text-ink-soft/85 transition-colors hover:bg-rose-50 hover:text-rose-700"
                        >
                          <svg aria-hidden="true" className="size-4" fill="none" viewBox="0 0 24 24" stroke="currentColor" strokeWidth={2}>
                            <path strokeLinecap="round" strokeLinejoin="round" d="M19 7l-.867 12.142A2 2 0 0116.138 21H7.862a2 2 0 01-1.995-1.858L5 7m5 4v6m4-6v6m1-10V4a1 1 0 00-1-1h-4a1 1 0 00-1 1v3M4 7h16" />
                          </svg>
                        </button>
                      )}
                    </div>
                  </div>
                </div>
              </div>
            )
          })}
        </div>
      </Card>

      {/* 2. CA LÀM SẮP TỚI ĐÃ CHỐT */}
      <Card
        className="mt-6"
        title="Ca làm và hạn bàn giao đã nhận"
        aside={
          <a
            href="/applications"
            className="text-xs font-semibold text-brand hover:underline"
          >
            Quản lý việc của tôi →
          </a>
        }
      >
        <div className="mb-3 flex flex-wrap items-center gap-3 text-xs"><label>Từ <input aria-label="Lịch từ ngày" type="date" value={calendarFrom} onChange={e=>setCalendarFrom(e.target.value)} /></label><label>Đến <input aria-label="Lịch đến ngày" type="date" min={calendarFrom} value={calendarTo} onChange={e=>setCalendarTo(e.target.value)} /></label>{confirmedError && <button onClick={loadConfirmedShifts} className="text-red-600">{confirmedError}</button>}</div>
        {loadingConfirmed ? (
          <p className="py-2 text-xs text-ink-soft">Đang kiểm tra các ca làm đã chốt...</p>
        ) : confirmedShifts.length > 0 ? (
          <ul className="grid gap-3.5 sm:grid-cols-2">
            {confirmedShifts.map((item) => {
              const dayKey = getDayKeyFromDateStr(item.workDate)
              const fallbackJob = jobsById.get(item.jobId)
              const logoUrl = item.companyLogoUrl || fallbackJob?.companyAvatarUrl || null
              const addressText = item.address || fallbackJob?.address || null

              return (
                <li
                  key={`${item.id}:${item.workDate}`}
                  className="flex items-start gap-3.5 rounded-2xl border border-rule bg-snow/60 p-4 transition hover:border-brand/35 hover:bg-white hover:shadow-xs"
                >
                  {/* Company Logo / Image */}
                  <a
                    href={`/job/${item.jobId}`}
                    className="shrink-0 overflow-hidden rounded-2xl border border-rule bg-white"
                  >
                    {logoUrl ? (
                      <img
                        src={logoUrl}
                        alt={item.companyName}
                        className="size-13 object-cover"
                      />
                    ) : (
                      <span className="grid size-13 place-items-center bg-gradient-to-br from-sky to-brand/15 font-display text-sm font-extrabold text-brand">
                        {initials(item.companyName || "CJ")}
                      </span>
                    )}
                  </a>

                  <div className="min-w-0 flex-1">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <span className="inline-flex items-center gap-1 rounded-lg bg-brand/10 px-2 py-0.5 font-display text-[11px] font-bold text-brand">
                        🗓️ {formatShortDateVi(item.workDate)} · {formatWorkSummary(item)}
                        {isOvernightShift(item.startTime, item.endTime) && (
                          <span className="font-sans font-medium text-indigo-700">
                            ({getOvernightEndPeriodVi(item.endTime)})
                          </span>
                        )}
                      </span>
                      <div className="flex items-center gap-1.5">
                        {isNightShift(item.startTime, item.endTime) && (
                          <span className="rounded-full bg-indigo-50 border border-indigo-200 px-2.5 py-0.5 text-[11px] font-bold text-indigo-700 whitespace-nowrap">
                            {isOvernightShift(item.startTime, item.endTime) ? "🌙 Ca qua đêm" : "🌙 Ca đêm"}
                          </span>
                        )}
                        <span className="rounded-full bg-emerald-50 border border-emerald-200 px-2.5 py-0.5 text-[11px] font-bold text-emerald-700">
                          Đã chốt ca
                        </span>
                      </div>
                    </div>

                    <a
                      href={`/job/${item.jobId}`}
                      className="mt-1.5 block truncate font-display text-base font-bold text-navy hover:text-brand"
                    >
                      {item.jobTitle}
                    </a>
                    <p className="truncate text-xs text-ink-soft">
                      <span className="font-semibold text-ink">{item.companyName}</span>
                      {addressText ? ` · 📍 ${addressText}` : ""}
                    </p>
                    <p className="mt-1 text-xs font-bold text-[#12793a]">
                      💰 {formatShiftSalaryVi(item.salary,item.salaryType)}
                    </p>
                  </div>
                </li>
              )
            })}
          </ul>
        ) : (
          <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-dashed border-rule bg-snow/40 px-4 py-3 text-xs text-ink-soft">
            <span>
              🔒 Bạn chưa có ca làm sắp tới nào ở trạng thái <strong>Đã chốt ca</strong>. Khi bạn xác nhận nhận một ca làm việc, lịch ca sẽ hiển thị tại đây.
            </span>
            <a
              href="/applications?tab=offers"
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
                      {formatBusyDateVi(item.busyDate)}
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

      {/* MODAL 2 BƯỚC: THÊM GIỜ NHẬN VIỆC (CHỌN THỨ TRONG TUẦN & CHỌN KHUNG GIỜ) */}
      {isAddModalOpen && (
        <Modal
          title={addModalStep === 1 ? "Bước 1: Chọn ngày nhận việc trong tuần" : "Bước 2: Chọn khung giờ nhận việc"}
          onClose={() => setIsAddModalOpen(false)}
          className="max-w-2xl sm:max-w-3xl"
        >
          {/* Thanh chỉ báo bước (Step Indicator) */}
          <div className="mb-6 flex items-center justify-between border-b border-rule/70 pb-4">
            <div className="flex items-center gap-2 sm:gap-3">
              <button
                type="button"
                onClick={() => setAddModalStep(1)}
                className={`flex items-center gap-2 rounded-xl px-3.5 py-1.5 text-xs font-bold transition-all cursor-pointer ${
                  addModalStep === 1
                    ? "bg-brand text-white shadow-sm shadow-brand/30"
                    : "bg-sky/60 text-brand hover:bg-sky"
                }`}
              >
                <span className="grid size-5 place-items-center rounded-full bg-white/20 text-[11px] font-extrabold">
                  1
                </span>
                <span>Chọn các ngày trong tuần</span>
              </button>

              <span className="text-xs text-ink-soft">→</span>

              <button
                type="button"
                onClick={() => {
                  if (selectedDays.length > 0) setAddModalStep(2)
                }}
                disabled={selectedDays.length === 0}
                className={`flex items-center gap-2 rounded-xl px-3.5 py-1.5 text-xs font-bold transition-all ${
                  selectedDays.length === 0
                    ? "opacity-40 cursor-not-allowed bg-snow text-ink-soft"
                    : addModalStep === 2
                    ? "bg-brand text-white shadow-sm shadow-brand/30 cursor-pointer"
                    : "bg-snow text-ink-soft hover:bg-sky/50 hover:text-brand cursor-pointer"
                }`}
              >
                <span className="grid size-5 place-items-center rounded-full bg-white/20 text-[11px] font-extrabold">
                  2
                </span>
                <span>Chọn khung giờ nhận việc</span>
              </button>
            </div>

            <span className="text-xs font-semibold text-ink-soft hidden sm:inline">
              {addModalStep === 1 ? "1 / 2" : "2 / 2"}
            </span>
          </div>

          {/* NỘI DUNG BƯỚC 1: HƯỚNG DẪN + 7 NÚT CHỌN NGÀY SIÊU ĐẸP, RỘNG RÃI */}
          {addModalStep === 1 && (
            <div>
              {/* Banner Hướng dẫn / Giải thích */}
              <div className="mb-5 rounded-2xl border border-blue-200/90 bg-gradient-to-r from-blue-50/90 via-sky-50/70 to-indigo-50/60 p-4">
                <div className="flex items-start gap-3.5">
                  <div className="grid size-10 shrink-0 place-items-center rounded-2xl bg-brand text-xl text-white shadow-md shadow-brand/20">
                    🗓️
                  </div>
                  <div className="text-xs leading-relaxed">
                    <p className="font-display text-sm font-bold text-navy">
                      Chọn các ngày bạn sẵn sàng nhận ca làm việc cố định
                    </p>
                    <p className="mt-1 text-ink-soft">
                      Hệ thống tự động sử dụng lịch này để đề xuất các ca làm khớp nhất với bạn (hỗ trợ đầy đủ ca ban ngày, ca tối và <strong>ca đêm qua 00:00 hôm sau</strong>). Bạn có thể chọn nhiều ngày cùng lúc để áp dụng cùng một khung giờ nhận việc tại bước tiếp theo.
                    </p>
                  </div>
                </div>
              </div>

              {/* Các nút chọn nhanh */}
              <div className="mb-4 flex flex-wrap items-center justify-between gap-2 text-xs">
                <span className="font-bold text-navy">Chọn nhanh các nhóm ngày:</span>
                <div className="flex flex-wrap items-center gap-1.5">
                  <button
                    type="button"
                    onClick={() => setSelectedDays(["T2", "T3", "T4", "T5", "T6"])}
                    className="rounded-xl border border-rule bg-snow/80 px-2.5 py-1 font-semibold text-ink hover:border-brand/40 hover:bg-sky/40 hover:text-brand transition-all cursor-pointer"
                  >
                    🏢 Thứ 2 – Thứ 6
                  </button>
                  <button
                    type="button"
                    onClick={() => setSelectedDays(["T7", "CN"])}
                    className="rounded-xl border border-rule bg-snow/80 px-2.5 py-1 font-semibold text-ink hover:border-brand/40 hover:bg-sky/40 hover:text-brand transition-all cursor-pointer"
                  >
                    🏖️ Cuối tuần (T7, CN)
                  </button>
                  <button
                    type="button"
                    onClick={() => setSelectedDays([...FRONTEND_DAYS])}
                    className="rounded-xl border border-emerald-200 bg-emerald-50/80 px-2.5 py-1 font-semibold text-emerald-800 hover:bg-emerald-100 transition-all cursor-pointer"
                  >
                    🌐 Chọn cả tuần (7 ngày)
                  </button>
                  <button
                    type="button"
                    onClick={() => setSelectedDays([])}
                    className="rounded-xl border border-rose-200 bg-rose-50/80 px-2.5 py-1 font-semibold text-rose-700 hover:bg-rose-100 transition-all cursor-pointer"
                  >
                    Bỏ chọn hết
                  </button>
                </div>
              </div>

              {/* 7 Thẻ Chọn Ngày: Rộng rãi, thoáng, hiệu ứng bóng đổ, mượt mà */}
              <div className="grid grid-cols-2 gap-3 sm:grid-cols-4 md:grid-cols-7">
                {FRONTEND_DAYS.map((day) => {
                  const isSelected = selectedDays.includes(day)
                  const freeIntervals = getDayFreeIntervals(day, busySet)
                  const freeHours = freeIntervals.reduce((acc, item) => acc + item.duration, 0)
                  const isWeekend = day === "T7" || day === "CN"

                  return (
                    <button
                      key={day}
                      type="button"
                      onClick={() => toggleSelectedDay(day)}
                      className={`group relative flex flex-col items-center justify-between rounded-2xl p-4 text-center transition-all duration-200 cursor-pointer select-none ${
                        isSelected
                          ? "border-2 border-brand bg-gradient-to-b from-blue-50/90 via-white to-sky-50/60 shadow-lg shadow-brand/15 -translate-y-1 scale-102 ring-2 ring-brand/20"
                          : "border border-rule/90 bg-white hover:border-brand/40 hover:bg-sky/30 hover:shadow-md hover:-translate-y-0.5"
                      }`}
                    >
                      {/* Checkmark badge */}
                      <div className="absolute top-2.5 right-2.5">
                        <span
                          className={`grid size-5 place-items-center rounded-full text-[11px] font-extrabold transition-all ${
                            isSelected
                              ? "bg-brand text-white shadow-xs scale-100"
                              : "border border-rule text-transparent scale-90 group-hover:border-brand/40"
                          }`}
                        >
                          ✓
                        </span>
                      </div>

                      {/* Icon Thứ */}
                      <div
                        className={`grid size-12 place-items-center rounded-2xl font-display text-base font-extrabold transition-all ${
                          isSelected
                            ? "bg-gradient-to-br from-brand to-brand-deep text-white shadow-md shadow-brand/30"
                            : isWeekend
                            ? "bg-amber-50 text-amber-700 border border-amber-200/80"
                            : "bg-snow text-navy border border-rule group-hover:bg-white"
                        }`}
                      >
                        {day}
                      </div>

                      {/* Tên thứ đầy đủ */}
                      <span
                        className={`mt-2 font-display text-xs font-bold transition-colors ${
                          isSelected ? "text-brand-deep" : "text-navy"
                        }`}
                      >
                        {DAY_FULL_NAMES[day]}
                      </span>

                      {/* Trạng thái hiện tại của ngày */}
                      <span
                        className={`mt-1.5 inline-block rounded-full px-2 py-0.5 text-[10px] font-semibold tabular-nums transition-colors ${
                          freeHours > 0
                            ? "bg-emerald-50 text-emerald-700 border border-emerald-200/60"
                            : "bg-slate-100 text-ink-soft border border-rule/50"
                        }`}
                      >
                        {freeHours > 0 ? `Đang có ${freeHours}h` : "Chưa có ca"}
                      </span>
                    </button>
                  )
                })}
              </div>

              {/* Chân bước 1 */}
              <div className="mt-7 flex flex-wrap items-center justify-between gap-3 border-t border-rule/70 pt-5">
                <div className="text-xs text-ink-soft">
                  {selectedDays.length === 0 ? (
                    <span className="font-semibold text-rose-600">
                      ⚠️ Vui lòng chọn ít nhất 1 ngày để tiếp tục
                    </span>
                  ) : (
                    <span>
                      Đã chọn: <strong className="text-navy">{selectedDays.length} ngày</strong> (
                      <span className="font-semibold text-brand">
                        {selectedDays.map((d) => DAY_FULL_NAMES[d]).join(", ")}
                      </span>
                      )
                    </span>
                  )}
                </div>

                <div className="flex items-center gap-2.5">
                  <Button type="button" variant="ghost" onClick={() => setIsAddModalOpen(false)}>
                    Hủy
                  </Button>
                  <button
                    type="button"
                    disabled={selectedDays.length === 0}
                    onClick={() => setAddModalStep(2)}
                    className={`inline-flex items-center gap-2 rounded-xl px-5 py-2.5 font-display text-sm font-bold text-white transition-all cursor-pointer ${
                      selectedDays.length === 0
                        ? "bg-slate-300 opacity-60 cursor-not-allowed"
                        : "bg-gradient-to-r from-brand to-brand-deep shadow-md shadow-brand/25 hover:from-brand-deep hover:to-navy hover:shadow-lg hover:-translate-y-0.5 active:translate-y-0"
                    }`}
                  >
                    <span>Tiếp theo: Chọn giờ nhận việc</span>
                    <span>→</span>
                  </button>
                </div>
              </div>
            </div>
          )}

          {/* NỘI DUNG BƯỚC 2: CHỌN GIỜ NHẬN VIỆC (CÓ ĐIỂM NHẤN ẤN TƯỢNG) */}
          {addModalStep === 2 && (
            <div>
              {/* Thanh tóm tắt ngày đã chọn */}
              <div className="mb-5 flex flex-wrap items-center justify-between gap-2 rounded-2xl border border-brand/20 bg-sky/30 px-4 py-3 text-xs">
                <div className="flex items-center gap-2">
                  <span className="font-bold text-navy">
                    Áp dụng cho ({selectedDays.length} ngày):
                  </span>
                  <div className="flex flex-wrap gap-1">
                    {selectedDays.map((d) => (
                      <span
                        key={d}
                        className="rounded-lg border border-brand/30 bg-white px-2 py-0.5 font-bold text-brand shadow-2xs"
                      >
                        {DAY_FULL_NAMES[d]}
                      </span>
                    ))}
                  </div>
                </div>
                <button
                  type="button"
                  onClick={() => setAddModalStep(1)}
                  className="font-semibold text-brand hover:underline cursor-pointer"
                >
                  ← Đổi ngày khác
                </button>
              </div>

              {/* Phần 1: Chọn nhanh theo các ca tiêu chuẩn */}
              <div className="mb-5">
                <label className="text-xs font-bold text-navy">
                  Cách 1: Chọn nhanh các ca làm việc tiêu chuẩn (Sáng, Chiều, Tối, Đêm)
                </label>
                <div className="mt-2.5 grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-5">
                  {POPUP_SHIFT_PRESETS.map((preset) => {
                    const isCurrent = startHour === preset.start && endHour === preset.end
                    return (
                      <button
                        key={preset.id}
                        type="button"
                        onClick={() => {
                          setStartHour(preset.start)
                          setEndHour(preset.end)
                        }}
                        className={`group flex flex-col items-start justify-between rounded-2xl border p-3.5 text-left transition-all duration-200 cursor-pointer ${
                          isCurrent
                            ? preset.activeClass
                            : "border-rule/90 bg-white hover:border-brand/40 hover:bg-snow/60 hover:shadow-xs"
                        }`}
                      >
                        <div className="flex w-full items-center justify-between">
                          <span className="text-2xl">{preset.icon}</span>
                          <span
                            className={`rounded-full px-2 py-0.5 text-[10px] font-bold ${
                              isCurrent ? preset.badgeClass : "bg-snow text-ink-soft"
                            }`}
                          >
                            {isCurrent ? "✓ Đang chọn" : preset.desc}
                          </span>
                        </div>
                        <div className="mt-3">
                          <p className="font-display text-sm font-bold text-navy">{preset.label}</p>
                          <p className="mt-0.5 tabular-nums text-xs font-semibold text-ink-soft">
                            {preset.timeStr}
                          </p>
                        </div>
                      </button>
                    )
                  })}
                </div>
              </div>

              {/* Phần 2: Chọn khung giờ tùy chỉnh có Điểm Nhấn Ấn Tượng */}
              <div className="rounded-2xl border border-rule/90 bg-snow/50 p-4 sm:p-5">
                <label className="text-xs font-bold text-navy">
                  Cách 2: Tùy chỉnh giờ bắt đầu và kết thúc cụ thể (Hỗ trợ ca qua đêm)
                </label>

                {/* Khối hiển thị đồng hồ điện tử */}
                <div className="mt-3 flex flex-col items-center gap-3 sm:flex-row">
                  {/* Hộp Giờ Bắt Đầu */}
                  <div className="w-full sm:flex-1 rounded-2xl border-2 border-rule bg-white p-3.5 transition-all focus-within:border-brand focus-within:shadow-md focus-within:shadow-brand/10">
                    <span className="text-[11px] font-bold uppercase tracking-wider text-ink-soft">
                      Giờ bắt đầu nhận ca
                    </span>
                    <div className="mt-1 flex items-center justify-between">
                      <select
                        aria-label="Giờ bắt đầu nhận ca"
                        value={startHour}
                        onChange={(e) => handleStartHourChange(Number(e.target.value))}
                        className="w-full bg-transparent font-display text-2xl font-extrabold text-navy tabular-nums focus:outline-none cursor-pointer"
                      >
                        {START_HOURS.map((h) => (
                          <option key={h} value={h}>
                            {formatHour(h)} {h >= 22 || h < 6 ? "🌙 (Đêm)" : h < 12 ? "☀️ (Sáng)" : h < 18 ? "🌤️ (Chiều)" : "🌆 (Tối)"}
                          </option>
                        ))}
                      </select>
                      <span className="text-2xl">{startHour >= 22 || startHour < 6 ? "🌙" : "☀️"}</span>
                    </div>
                  </div>

                  {/* Nhãn thời lượng ở giữa */}
                  <div className="flex flex-col items-center justify-center px-2 py-1">
                    <span className="rounded-full bg-brand/10 px-3 py-1 font-display text-xs font-extrabold text-brand tabular-nums shadow-2xs">
                      {durationHours} tiếng
                    </span>
                    <span className="mt-0.5 text-base font-bold text-brand">→</span>
                  </div>

                  {/* Hộp Giờ Kết Thúc */}
                  <div className="w-full sm:flex-1 rounded-2xl border-2 border-rule bg-white p-3.5 transition-all focus-within:border-brand focus-within:shadow-md focus-within:shadow-brand/10">
                    <span className="text-[11px] font-bold uppercase tracking-wider text-ink-soft">
                      Giờ kết thúc nhận ca
                    </span>
                    <div className="mt-1 flex items-center justify-between">
                      <select
                        aria-label="Giờ kết thúc nhận ca"
                        value={endHour}
                        onChange={(e) => setEndHour(Number(e.target.value))}
                        className="w-full bg-transparent font-display text-2xl font-extrabold text-navy tabular-nums focus:outline-none cursor-pointer"
                      >
                        {availableEndHourOptions.map((opt) => (
                          <option key={opt.value} value={opt.value}>
                            {opt.label}
                          </option>
                        ))}
                      </select>
                      <span className="text-2xl">{endHour <= 6 || endHour >= 22 ? "🌙" : "🌤️"}</span>
                    </div>
                  </div>
                </div>

                {/* Banner Thông báo Ca làm qua đêm (nếu có) */}
                {isSelectedOvernight && (
                  <div className="mt-3 rounded-2xl border border-indigo-200 bg-indigo-50/90 p-3 text-xs font-medium text-indigo-900 shadow-2xs">
                    <div className="flex items-center gap-2">
                      <span className="text-base">🌙</span>
                      <p>
                        <strong>Ca làm qua đêm ({durationHours} tiếng):</strong> Bắt đầu lúc{" "}
                        <strong>{formatHour(startHour)}</strong> và kết thúc lúc{" "}
                        <strong>{formatHour(endHour)} {getOvernightEndPeriodVi(formatHour(endHour))}</strong>.
                      </p>
                    </div>
                  </div>
                )}

                {/* Thước đo thời gian phát sáng 24h (Illuminated 24h Timeline Ruler) */}
                <div className="mt-5 rounded-2xl border border-rule/70 bg-white p-4 shadow-2xs">
                  <div className="mb-2 flex items-center justify-between text-xs">
                    <span className="font-bold text-navy">
                      Mô phỏng trục thời gian nhận việc 24h (Gồm ca ngày & ca đêm):
                    </span>
                    <span className="font-bold text-emerald-700 tabular-nums">
                      {formatHour(startHour)} → {formatHour(endHour)} ({durationHours}h nhận ca)
                      {isSelectedOvernight ? (
                        <span className="ml-1 font-sans text-indigo-700 font-extrabold">· 🌙 Ca qua đêm</span>
                      ) : startHour >= 22 || endHour <= 6 ? (
                        <span className="ml-1 font-sans text-indigo-700 font-extrabold">· 🌙 Ca đêm</span>
                      ) : null}
                    </span>
                  </div>

                  {/* Thanh thời gian 24 slot */}
                  <div className="relative h-6 w-full overflow-hidden rounded-xl bg-slate-100 p-0.5 shadow-inner">
                    <div
                      className="grid h-full w-full gap-0.5"
                      style={{ gridTemplateColumns: "repeat(24, minmax(0, 1fr))" }}
                    >
                      {CYCLE_HOURS.map((hour) => {
                        const inRange =
                          endHour > startHour
                            ? hour >= startHour && hour < endHour
                            : hour >= startHour || hour < endHour
                        const isNightSlot = hour >= 22 || hour < 6

                        return (
                          <div
                            key={hour}
                            title={`${formatHour(hour)} – ${formatHour((hour + 1) % 24)}${
                              isNightSlot ? " (🌙 Ca đêm)" : ""
                            }`}
                            className={`h-full rounded-md transition-all duration-200 ${
                              inRange
                                ? isNightSlot
                                  ? "bg-gradient-to-r from-indigo-500 to-purple-600 shadow-[0_0_8px_rgba(99,102,241,0.6)]"
                                  : "bg-gradient-to-r from-emerald-500 to-teal-500 shadow-[0_0_8px_rgba(16,185,129,0.5)]"
                                : isNightSlot
                                ? "bg-indigo-100/70 border-b-2 border-indigo-200"
                                : "bg-slate-200/60"
                            }`}
                          />
                        )
                      })}
                    </div>
                  </div>

                  {/* Các mốc thời gian */}
                  <div className="mt-1.5 flex justify-between text-[10px] font-bold text-ink-soft tabular-nums">
                    <span>06:00 (Sáng)</span>
                    <span>12:00 (Trưa)</span>
                    <span>18:00 (Tối)</span>
                    <span className="text-indigo-700 font-extrabold">22:00 (🌙 Đêm)</span>
                    <span className="text-indigo-700 font-extrabold">00:00</span>
                    <span>06:00 (+1 ngày)</span>
                  </div>
                </div>
              </div>

              {/* Chân bước 2 */}
              <div className="mt-7 flex flex-wrap items-center justify-between gap-3 border-t border-rule/70 pt-5">
                <Button
                  type="button"
                  variant="ghost"
                  onClick={() => setAddModalStep(1)}
                  className="text-xs"
                >
                  ← Quay lại chọn ngày
                </Button>

                <div className="flex items-center gap-2.5">
                  <Button type="button" variant="ghost" onClick={() => setIsAddModalOpen(false)}>
                    Hủy
                  </Button>
                  <button
                    type="button"
                    onClick={handleAddAvailableRange}
                    className="inline-flex items-center gap-2 rounded-xl bg-gradient-to-r from-emerald-600 via-teal-600 to-emerald-700 px-6 py-2.5 font-display text-sm font-bold text-white shadow-lg shadow-emerald-600/30 hover:from-emerald-700 hover:to-teal-800 hover:shadow-xl hover:-translate-y-0.5 active:translate-y-0 transition-all cursor-pointer"
                  >
                    <span>✓</span>
                    <span>Áp dụng khung giờ nhận việc</span>
                  </button>
                </div>
              </div>
            </div>
          )}
        </Modal>
      )}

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
              min={vietnamDate()}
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
              maxLength={255}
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

      {/* Modal Xác nhận thao tác hàng loạt lịch tuần */}
      <ConfirmDialog
        open={bulkScheduleConfirm !== null}
        title={
          bulkScheduleConfirm === "select_all"
            ? "Bật nhận việc toàn bộ cả tuần?"
            : "Xóa trống toàn bộ lịch nhận việc?"
        }
        description={
          bulkScheduleConfirm === "select_all"
            ? "Hệ thống sẽ xóa toàn bộ khung giờ bận hiện tại và đánh dấu bạn sẵn sàng nhận việc ở tất cả các khung giờ từ T2 đến CN."
            : "Hệ thống sẽ tắt toàn bộ khung giờ nhận việc đã thiết lập từ T2 đến CN."
        }
        details="Thay đổi sẽ được lưu trực tiếp lên máy chủ và ảnh hưởng ngay tới kết quả gợi ý việc làm (Matching Score)."
        confirmLabel={
          bulkScheduleConfirm === "select_all" ? "Bật cả tuần" : "Xóa trống cả tuần"
        }
        cancelLabel="Hủy"
        tone={bulkScheduleConfirm === "clear_all" ? "danger" : "warning"}
        busy={savingSchedule}
        onClose={() => setBulkScheduleConfirm(null)}
        onConfirm={executeBulkScheduleAction}
      />

      {/* Modal Xác nhận xóa ngày nghỉ đột xuất */}
      {dateToDelete && (
        <Modal title="Xác nhận xóa ngày nghỉ" onClose={() => { setDeleteError(""); setDateToDelete(null) }}>
          <div className="space-y-4">
            {deleteError && (
              <p className="rounded-xl bg-danger/10 p-3 text-xs text-danger">{deleteError}</p>
            )}
            <p className="text-sm text-ink-soft">
              Bạn có chắc chắn muốn xóa ngày nghỉ đột xuất này?
            </p>
            <div className="rounded-2xl border border-rule bg-snow p-4 text-xs space-y-2">
              <div className="flex items-center justify-between">
                <span className="text-ink-soft">Ngày:</span>
                <span className="font-semibold text-ink">
                  {formatBusyDateVi(dateToDelete.busyDate)}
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
        <a href="/jobs?tab=matching" className="text-sm font-semibold text-brand hover:underline">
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
          {matchingJobs.map((m) => (
            <li key={m.jobId}>
              <JobCard j={m} />
            </li>
          ))}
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
            href="/preferences"
            className="mt-4 inline-block rounded-full bg-sky px-4 py-2 text-xs font-semibold text-brand hover:bg-sky/80"
          >
            Cấu hình tiêu chí tìm việc →
          </a>
        </div>
      )}
    </SeekerShell>
  )
}
