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
  period: "morning" | "afternoon" | "evening" | "night"
  periodName: string
}

// 24 khung giờ 60 phút tròn phủ kín cả ngày và đêm (00:00 -> 24:00)
export const HOURLY_SLOTS: HourlySlotDef[] = [
  // Ca đêm & Rạng sáng (00:00 – 06:00)
  { timeStr: "00:00", label: "00:00 – 01:00", period: "night", periodName: "Đêm" },
  { timeStr: "01:00", label: "01:00 – 02:00", period: "night", periodName: "Đêm" },
  { timeStr: "02:00", label: "02:00 – 03:00", period: "night", periodName: "Đêm" },
  { timeStr: "03:00", label: "03:00 – 04:00", period: "night", periodName: "Đêm" },
  { timeStr: "04:00", label: "04:00 – 05:00", period: "night", periodName: "Đêm" },
  { timeStr: "05:00", label: "05:00 – 06:00", period: "night", periodName: "Đêm" },
  // Ca sáng (06:00 – 12:00)
  { timeStr: "06:00", label: "06:00 – 07:00", period: "morning", periodName: "Sáng" },
  { timeStr: "07:00", label: "07:00 – 08:00", period: "morning", periodName: "Sáng" },
  { timeStr: "08:00", label: "08:00 – 09:00", period: "morning", periodName: "Sáng" },
  { timeStr: "09:00", label: "09:00 – 10:00", period: "morning", periodName: "Sáng" },
  { timeStr: "10:00", label: "10:00 – 11:00", period: "morning", periodName: "Sáng" },
  { timeStr: "11:00", label: "11:00 – 12:00", period: "morning", periodName: "Sáng" },
  // Ca chiều (12:00 – 17:00)
  { timeStr: "12:00", label: "12:00 – 13:00", period: "afternoon", periodName: "Chiều" },
  { timeStr: "13:00", label: "13:00 – 14:00", period: "afternoon", periodName: "Chiều" },
  { timeStr: "14:00", label: "14:00 – 15:00", period: "afternoon", periodName: "Chiều" },
  { timeStr: "15:00", label: "15:00 – 16:00", period: "afternoon", periodName: "Chiều" },
  { timeStr: "16:00", label: "16:00 – 17:00", period: "afternoon", periodName: "Chiều" },
  // Ca tối (17:00 – 22:00)
  { timeStr: "17:00", label: "17:00 – 18:00", period: "evening", periodName: "Tối" },
  { timeStr: "18:00", label: "18:00 – 19:00", period: "evening", periodName: "Tối" },
  { timeStr: "19:00", label: "19:00 – 20:00", period: "evening", periodName: "Tối" },
  { timeStr: "20:00", label: "20:00 – 21:00", period: "evening", periodName: "Tối" },
  { timeStr: "21:00", label: "21:00 – 22:00", period: "evening", periodName: "Tối" },
  // Ca đêm trước nửa đêm (22:00 – 24:00)
  { timeStr: "22:00", label: "22:00 – 23:00", period: "night", periodName: "Đêm" },
  { timeStr: "23:00", label: "23:00 – 24:00", period: "night", periodName: "Đêm" },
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
 * Chuẩn hóa các key bận, hỗ trợ mở rộng các ca mẫu: Sáng, Chiều, Tối và Ca Đêm (22:00 – 06:00).
 */
export function normalizeBusyKeys(keys: string[]): string[] {
  const result = new Set<string>()

  for (const key of keys) {
    const parts = key.split("-")
    if (parts.length === 2) {
      const [day, val] = parts
      if (val === "Sáng") {
        ;["06:00", "07:00", "08:00", "09:00", "10:00", "11:00"].forEach((t) => result.add(`${day}-${t}`))
      } else if (val === "Chiều") {
        ;["12:00", "13:00", "14:00", "15:00", "16:00"].forEach((t) => result.add(`${day}-${t}`))
      } else if (val === "Tối") {
        ;["17:00", "18:00", "19:00", "20:00", "21:00"].forEach((t) => result.add(`${day}-${t}`))
      } else if (val === "Đêm") {
        ;["22:00", "23:00", "00:00", "01:00", "02:00", "03:00", "04:00", "05:00"].forEach((t) => result.add(`${day}-${t}`))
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
 * Chuyển đổi dữ liệu JobSeekerScheduleOverviewDto từ backend sang mảng key: ["T2-07:00", ...]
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
 * Chuyển đổi mảng busyKeys từ frontend thành payload UpdateWeeklyScheduleCommand gửi backend.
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
  isOvernight?: boolean
  isNight?: boolean
}

export const formatHour = (h: number): string => `${String(h).padStart(2, "0")}:00`

/**
 * Chu kỳ giờ làm việc tự nhiên (từ 06:00 sáng, qua trưa, chiều, tối đến 22:00 và ca đêm qua 00:00 -> 06:00).
 */
export const CYCLE_HOURS = [
  6, 7, 8, 9, 10, 11,
  12, 13, 14, 15, 16,
  17, 18, 19, 20, 21,
  22, 23, 0, 1, 2, 3, 4, 5,
] as const

/**
 * Gộp các slot 60p liền kề trong một ngày thành danh sách các khoảng thời gian (Bận hoặc Rảnh).
 * Hỗ trợ nhận diện các khoảng ca đêm hoặc ca qua đêm (22:00 -> 06:00).
 */
function buildContiguousIntervals(
  day: FrontendDay,
  busySet: Set<string>,
  targetBusyState: boolean
): TimeInterval[] {
  const matchCount = CYCLE_HOURS.filter(
    (h) => busySet.has(`${day}-${formatHour(h)}`) === targetBusyState
  ).length

  if (matchCount === 24) {
    return [
      {
        startHour: 0,
        endHour: 24,
        startTime: "00:00",
        endTime: "24:00",
        duration: 24,
        isOvernight: false,
        isNight: true,
      },
    ]
  }
  if (matchCount === 0) return []

  const intervals: TimeInterval[] = []
  let currentStart: number | null = null
  let currentDuration = 0

  for (let i = 0; i < CYCLE_HOURS.length; i++) {
    const h = CYCLE_HOURS[i]
    const key = `${day}-${formatHour(h)}`
    const isTarget = busySet.has(key) === targetBusyState

    if (isTarget) {
      if (currentStart === null) {
        currentStart = h
        currentDuration = 1
      } else {
        currentDuration++
      }
    } else {
      if (currentStart !== null) {
        const nextH = h
        const isOvernight = (currentStart >= 20 && nextH <= 12) || (currentStart > nextH && nextH !== 0)
        const isNight = isOvernight || currentStart >= 22 || nextH <= 6 || currentStart < 6
        intervals.push({
          startHour: currentStart,
          endHour: nextH,
          startTime: formatHour(currentStart),
          endTime: nextH === 0 ? "24:00" : formatHour(nextH),
          duration: currentDuration,
          isOvernight,
          isNight,
        })
        currentStart = null
        currentDuration = 0
      }
    }
  }

  if (currentStart !== null) {
    const endH = 6
    const isOvernight = (currentStart >= 20 && endH <= 12) || currentStart > endH
    intervals.push({
      startHour: currentStart,
      endHour: endH,
      startTime: formatHour(currentStart),
      endTime: formatHour(endH),
      duration: currentDuration,
      isOvernight,
      isNight: true,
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
 * Hỗ trợ cả ca ban ngày (endHour > startHour) và ca đêm qua 00:00 (endHour <= startHour, ví dụ 22:00 -> 06:00).
 */
export function expandIntervalToKeys(
  days: FrontendDay[],
  startHour: number,
  endHour: number
): string[] {
  const keys: string[] = []
  if (startHour === endHour) return keys

  const hours: number[] = []
  if (endHour > startHour) {
    for (let h = startHour; h < endHour; h++) {
      hours.push(h)
    }
  } else {
    // Ca làm việc qua đêm (vượt qua 00:00 rạng sáng hôm sau), ví dụ 22:00 -> 06:00
    for (let h = startHour; h <= 23; h++) {
      hours.push(h)
    }
    for (let h = 0; h < endHour; h++) {
      hours.push(h)
    }
  }

  for (const d of days) {
    for (const h of hours) {
      if (h >= 0 && h <= 23) {
        keys.push(`${d}-${formatHour(h)}`)
      }
    }
  }
  return keys
}
