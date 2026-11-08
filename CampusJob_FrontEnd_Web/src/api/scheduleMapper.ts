import type {
  JobSeekerScheduleOverviewDto,
  TimeSlotItemDto,
  UpdateWeeklyScheduleCommand,
  WeeklyDayBusySlotsInput,
} from "./schedules"

export const FRONTEND_DAYS = ["T2", "T3", "T4", "T5", "T6", "T7", "CN"] as const
export type FrontendDay = typeof FRONTEND_DAYS[number]

export interface HourlySlotDef {
  timeStr: string // "07:00"
  label: string   // "07:00 – 08:00"
  period: "morning" | "afternoon" | "evening"
  periodName: string
}

export const HOURLY_SLOTS: HourlySlotDef[] = [
  { timeStr: "06:00", label: "06:00 – 07:00", period: "morning", periodName: "Sáng" },
  { timeStr: "07:00", label: "07:00 – 08:00", period: "morning", periodName: "Sáng" },
  { timeStr: "08:00", label: "08:00 – 09:00", period: "morning", periodName: "Sáng" },
  { timeStr: "09:00", label: "09:00 – 10:00", period: "morning", periodName: "Sáng" },
  { timeStr: "10:00", label: "10:00 – 11:00", period: "morning", periodName: "Sáng" },
  { timeStr: "11:00", label: "11:00 – 12:00", period: "morning", periodName: "Sáng" },
  { timeStr: "12:00", label: "12:00 – 13:00", period: "afternoon", periodName: "Chiều" },
  { timeStr: "13:00", label: "13:00 – 14:00", period: "afternoon", periodName: "Chiều" },
  { timeStr: "14:00", label: "14:00 – 15:00", period: "afternoon", periodName: "Chiều" },
  { timeStr: "15:00", label: "15:00 – 16:00", period: "afternoon", periodName: "Chiều" },
  { timeStr: "16:00", label: "16:00 – 17:00", period: "afternoon", periodName: "Chiều" },
  { timeStr: "17:00", label: "17:00 – 18:00", period: "evening", periodName: "Tối" },
  { timeStr: "18:00", label: "18:00 – 19:00", period: "evening", periodName: "Tối" },
  { timeStr: "19:00", label: "19:00 – 20:00", period: "evening", periodName: "Tối" },
  { timeStr: "20:00", label: "20:00 – 21:00", period: "evening", periodName: "Tối" },
  { timeStr: "21:00", label: "21:00 – 22:00", period: "evening", periodName: "Tối" },
]

export const DAY_TO_BACKEND: Record<FrontendDay, string> = {
  T2: "MONDAY",
  T3: "TUESDAY",
  T4: "WEDNESDAY",
  T5: "THURSDAY",
  T6: "FRIDAY",
  T7: "SATURDAY",
  CN: "SUNDAY",
}

export const BACKEND_TO_DAY: Record<string, FrontendDay> = {
  MONDAY: "T2",
  TUESDAY: "T3",
  WEDNESDAY: "T4",
  THURSDAY: "T5",
  FRIDAY: "T6",
  SATURDAY: "T7",
  SUNDAY: "CN",
  Monday: "T2",
  Tuesday: "T3",
  Wednesday: "T4",
  Thursday: "T5",
  Friday: "T6",
  Saturday: "T7",
  Sunday: "CN",
}

/**
 * Normalizes busy keys (expanding legacy keys like "T2-Sáng" to 60-min hourly keys)
 */
export function normalizeBusyKeys(keys: string[]): string[] {
  const result = new Set<string>()

  for (const key of keys) {
    const parts = key.split("-")
    if (parts.length === 2) {
      const [day, val] = parts
      if (val === "Sáng") {
        ;["07:00", "08:00", "09:00", "10:00", "11:00"].forEach((t) => result.add(`${day}-${t}`))
      } else if (val === "Chiều") {
        ;["12:00", "13:00", "14:00", "15:00", "16:00"].forEach((t) => result.add(`${day}-${t}`))
      } else if (val === "Tối") {
        ;["17:00", "18:00", "19:00", "20:00", "21:00"].forEach((t) => result.add(`${day}-${t}`))
      } else {
        result.add(key)
      }
    } else {
      result.add(key)
    }
  }

  return Array.from(result)
}

/**
 * Converts backend JobSeekerScheduleOverviewDto into frontend busy keys array: ["T2-07:00", ...]
 */
export function mapBackendToBusyKeys(overview: JobSeekerScheduleOverviewDto): string[] {
  const busyKeys: string[] = []

  for (const daySchedule of overview.weeklySchedule || []) {
    const day = BACKEND_TO_DAY[daySchedule.dayOfWeek]
    if (!day) continue

    for (const busySlot of daySchedule.busySlots || []) {
      const timeStr = busySlot.startTime.slice(0, 5) // "07:00"
      const key = `${day}-${timeStr}`
      if (!busyKeys.includes(key)) {
        busyKeys.push(key)
      }
    }
  }

  return busyKeys
}

/**
 * Converts frontend busyKeys array into backend UpdateWeeklyScheduleCommand.
 */
export function mapBusyKeysToBackend(
  busyKeys: string[],
  availableSlots: TimeSlotItemDto[]
): UpdateWeeklyScheduleCommand {
  const slotMapByTime = new Map<string, number>()
  availableSlots.forEach((slot) => {
    const timeStr = slot.startTime.slice(0, 5) // "07:00"
    slotMapByTime.set(timeStr, slot.timeSlotId)
  })

  const normalizedKeys = normalizeBusyKeys(busyKeys)

  const days: WeeklyDayBusySlotsInput[] = FRONTEND_DAYS.map((d) => {
    const backendDay = DAY_TO_BACKEND[d]
    const slotIds: number[] = []

    for (const key of normalizedKeys) {
      if (key.startsWith(`${d}-`)) {
        const timeStr = key.slice(d.length + 1) // "07:00"
        const slotId = slotMapByTime.get(timeStr)
        if (slotId !== undefined) {
          slotIds.push(slotId)
        } else {
          // If server haven't seeded slots, generate deterministic fallback ID
          const hour = parseInt(timeStr.split(":")[0], 10)
          if (!isNaN(hour)) {
            slotIds.push(hour)
          }
        }
      }
    }

    return {
      dayOfWeek: backendDay,
      timeSlotIds: slotIds,
    }
  })

  return { days }
}

export const DAY_FULL_NAMES: Record<FrontendDay, string> = {
  T2: "Thứ Hai",
  T3: "Thứ Ba",
  T4: "Thứ Tư",
  T5: "Thứ Năm",
  T6: "Thứ Sáu",
  T7: "Thứ Bảy",
  CN: "Chủ Nhật",
}

export interface TimeInterval {
  startHour: number
  endHour: number
  startTime: string // "07:00"
  endTime: string   // "11:00"
  duration: number  // 4
}

export const formatHour = (h: number): string => `${String(h).padStart(2, "0")}:00`

/**
 * Gộp các slot 60p liền kề trong một ngày thành danh sách các khoảng thời gian (Bận hoặc Rảnh)
 */
function buildContiguousIntervals(
  day: FrontendDay,
  busySet: Set<string>,
  targetBusyState: boolean
): TimeInterval[] {
  const intervals: TimeInterval[] = []
  let currentStart: number | null = null

  // Các slot từ 6h sáng đến 21h tối (tương ứng khoảng 06:00 -> 22:00)
  for (let h = 6; h <= 21; h++) {
    const key = `${day}-${formatHour(h)}`
    const isBusy = busySet.has(key)

    if (isBusy === targetBusyState) {
      if (currentStart === null) {
        currentStart = h
      }
    } else {
      if (currentStart !== null) {
        intervals.push({
          startHour: currentStart,
          endHour: h,
          startTime: formatHour(currentStart),
          endTime: formatHour(h),
          duration: h - currentStart,
        })
        currentStart = null
      }
    }
  }

  if (currentStart !== null) {
    intervals.push({
      startHour: currentStart,
      endHour: 22,
      startTime: formatHour(currentStart),
      endTime: formatHour(22),
      duration: 22 - currentStart,
    })
  }

  return intervals
}

export function getDayBusyIntervals(day: FrontendDay, busySet: Set<string>): TimeInterval[] {
  return buildContiguousIntervals(day, busySet, true)
}

export function getDayFreeIntervals(day: FrontendDay, busySet: Set<string>): TimeInterval[] {
  return buildContiguousIntervals(day, busySet, false)
}

/**
 * Tách một khoảng giờ [startHour, endHour) cho danh sách các ngày thành mảng keys: ["T2-07:00", ...]
 */
export function expandIntervalToKeys(
  days: FrontendDay[],
  startHour: number,
  endHour: number
): string[] {
  const keys: string[] = []
  if (endHour <= startHour) return keys
  for (const d of days) {
    for (let h = startHour; h < endHour; h++) {
      if (h >= 6 && h <= 21) {
        keys.push(`${d}-${formatHour(h)}`)
      }
    }
  }
  return keys
}
