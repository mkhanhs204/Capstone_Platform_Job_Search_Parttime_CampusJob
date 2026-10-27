import type {
  JobSeekerScheduleOverviewDto,
  TimeSlotItemDto,
  UpdateWeeklyScheduleCommand,
  WeeklyDayBusySlotsInput,
} from "./schedules"

export const FRONTEND_DAYS = ["T2", "T3", "T4", "T5", "T6", "T7", "CN"] as const
export type FrontendDay = typeof FRONTEND_DAYS[number]

export const FRONTEND_SLOTS = ["Sáng", "Chiều", "Tối"] as const
export type FrontendSlot = typeof FRONTEND_SLOTS[number]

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
  // Also support lowercase/capitalized
  Monday: "T2",
  Tuesday: "T3",
  Wednesday: "T4",
  Thursday: "T5",
  Friday: "T6",
  Saturday: "T7",
  Sunday: "CN",
}

/**
 * Determines whether a TimeSlotItemDto corresponds to Sáng, Chiều, or Tối.
 */
export function slotNameFromTime(slot: TimeSlotItemDto, index: number): FrontendSlot {
  const startHour = parseInt(slot.startTime.split(":")[0], 10)
  if (!isNaN(startHour)) {
    if (startHour < 12) return "Sáng"
    if (startHour < 17) return "Chiều"
    return "Tối"
  }
  return FRONTEND_SLOTS[index % 3]
}

/**
 * Converts backend JobSeekerScheduleOverviewDto into frontend busy keys array: ["T2-Sáng", ...]
 */
export function mapBackendToBusyKeys(overview: JobSeekerScheduleOverviewDto): string[] {
  const busyKeys: string[] = []
  const availableSlots = overview.availableGridSlots || []

  // Create lookup by timeSlotId to slotName
  const slotMap = new Map<number, FrontendSlot>()
  availableSlots.forEach((slot, idx) => {
    slotMap.set(slot.timeSlotId, slotNameFromTime(slot, idx))
  })

  for (const daySchedule of overview.weeklySchedule || []) {
    const day = BACKEND_TO_DAY[daySchedule.dayOfWeek]
    if (!day) continue

    for (const busySlot of daySchedule.busySlots || []) {
      const slotName = slotMap.get(busySlot.timeSlotId) || slotNameFromTime(busySlot, 0)
      const key = `${day}-${slotName}`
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
  // If no available slots returned by server, use fallback ids 1, 2, 3
  const effectiveSlots: TimeSlotItemDto[] = availableSlots.length >= 3
    ? availableSlots
    : [
        { timeSlotId: 1, startTime: "07:00:00", endTime: "12:00:00" },
        { timeSlotId: 2, startTime: "12:00:00", endTime: "17:00:00" },
        { timeSlotId: 3, startTime: "17:00:00", endTime: "22:00:00" },
      ]

  // Map each FrontendSlot ("Sáng", "Chiều", "Tối") to its timeSlotId
  const slotNameToId: Record<FrontendSlot, number> = {
    Sáng: effectiveSlots[0]?.timeSlotId ?? 1,
    Chiều: effectiveSlots[1]?.timeSlotId ?? 2,
    Tối: effectiveSlots[2]?.timeSlotId ?? 3,
  }

  effectiveSlots.forEach((slot, idx) => {
    const name = slotNameFromTime(slot, idx)
    slotNameToId[name] = slot.timeSlotId
  })

  const days: WeeklyDayBusySlotsInput[] = FRONTEND_DAYS.map((d) => {
    const backendDay = DAY_TO_BACKEND[d]
    const slotIds: number[] = []

    for (const slotName of FRONTEND_SLOTS) {
      if (busyKeys.includes(`${d}-${slotName}`)) {
        slotIds.push(slotNameToId[slotName])
      }
    }

    return {
      dayOfWeek: backendDay,
      timeSlotIds: slotIds,
    }
  })

  return { days }
}
