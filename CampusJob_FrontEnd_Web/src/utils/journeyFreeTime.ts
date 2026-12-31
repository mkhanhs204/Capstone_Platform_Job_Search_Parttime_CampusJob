import type { JobSeekerScheduleOverviewDto } from "../api/schedules"

export type FreeTimeSuggestion =
  | { kind: "suggest"; time: string }
  | { kind: "conflict"; from: string; to: string }
  | { kind: "none" }

const DAY_NAMES = ["SUNDAY", "MONDAY", "TUESDAY", "WEDNESDAY", "THURSDAY", "FRIDAY", "SATURDAY"]

/** Đọc thời khóa biểu (chỉ đọc) để biết trước ca này bạn bận đến mấy giờ. */
export function suggestFreeTime(
  schedule: JobSeekerScheduleOverviewDto,
  workDate: string,
  shiftStart: string,
): FreeTimeSuggestion {
  const [year, month, day] = workDate.split("-").map(Number)
  const dayName = DAY_NAMES[new Date(Date.UTC(year, month - 1, day)).getUTCDay()]
  const busy = [
    ...(schedule.weeklySchedule ?? [])
      .filter((item) => item.dayOfWeek?.toUpperCase() === dayName)
      .flatMap((item) => item.busySlots ?? []),
    ...(schedule.specificBusyDates ?? []).filter((item) => item.busyDate?.slice(0, 10) === workDate),
  ]
    .map((item) => ({ from: item.startTime.slice(0, 5), to: item.endTime.slice(0, 5) }))
    .sort((a, b) => a.from.localeCompare(b.from))

  // Gộp các khoảng chồng hoặc nối tiếp nhau thành một khoảng bận liền.
  const merged: Array<{ from: string; to: string }> = []
  for (const item of busy) {
    const last = merged[merged.length - 1]
    if (last && item.from <= last.to) {
      if (item.to > last.to) last.to = item.to
    } else {
      merged.push({ ...item })
    }
  }

  const start = shiftStart.slice(0, 5)
  const overlap = merged.find((item) => item.from <= start && start < item.to)
  if (overlap) return { kind: "conflict", ...overlap }
  const before = merged.filter((item) => item.to <= start)
  return before.length ? { kind: "suggest", time: before[before.length - 1].to } : { kind: "none" }
}
