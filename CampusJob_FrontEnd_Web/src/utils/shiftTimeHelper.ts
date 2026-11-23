/**
 * Shared utility for work shift time calculations and formatting on the Frontend.
 * Supports normal same-day shifts, night shifts (22:00 - 06:00), and cross-midnight / overnight shifts.
 */

export const MIN_SHIFT_DURATION_MINUTES = 60
export const MAX_SHIFT_DURATION_MINUTES = 10 * 60

/**
 * Normalizes a time string ("HH:mm" or "HH:mm:ss") to "HH:mm".
 */
export function toShortTime(timeStr?: string | null): string {
  if (!timeStr) return ""
  return timeStr.slice(0, 5)
}

/**
 * Normalizes a time string ("HH:mm" or "HH:mm:ss") to "HH:mm:ss" for Backend TimeSpan payload.
 */
export function toTimeSpanString(timeStr: string): string {
  const trimmed = timeStr.trim()
  return trimmed.length === 5 ? `${trimmed}:00` : trimmed
}

/**
 * Formats an ISO date string ("YYYY-MM-DD") to Vietnamese "DD/MM/YYYY".
 */
export function formatWorkDateVi(workDate?: string | null): string {
  if (!workDate) return ""
  const parts = workDate.slice(0, 10).split("-")
  if (parts.length !== 3) return workDate
  return `${parts[2]}/${parts[1]}/${parts[0]}`
}

/**
 * Formats an ISO date string ("YYYY-MM-DD") with Vietnamese weekday, e.g. "Thứ Năm, 12/11/2026".
 */
export function formatWorkDateWithWeekdayVi(workDate?: string | null): string {
  if (!workDate) return ""
  const parts = workDate.slice(0, 10).split("-").map(Number)
  if (parts.length !== 3 || parts.some(Number.isNaN)) return formatWorkDateVi(workDate)
  const dt = new Date(parts[0], parts[1] - 1, parts[2])
  const weekdays = ["Chủ Nhật", "Thứ Hai", "Thứ Ba", "Thứ Tư", "Thứ Năm", "Thứ Sáu", "Thứ Bảy"]
  return `${weekdays[dt.getDay()]}, ${formatWorkDateVi(workDate)}`
}

/**
 * Returns the short "DD/MM" string for the day after workDate (used for overnight shift badges).
 */
export function getNextWorkDateShortVi(workDate?: string | null): string {
  if (!workDate) return "hôm sau"
  const parts = workDate.slice(0, 10).split("-").map(Number)
  if (parts.length !== 3 || parts.some(Number.isNaN)) return "hôm sau"
  const nextDt = new Date(parts[0], parts[1] - 1, parts[2] + 1)
  const dd = String(nextDt.getDate()).padStart(2, "0")
  const mm = String(nextDt.getMonth() + 1).padStart(2, "0")
  return `${dd}/${mm}`
}

/**
 * Formats shift duration in natural Vietnamese, e.g. "8 tiếng" or "4 tiếng 30 phút".
 */
export function formatShiftDurationVi(startTime?: string | null, endTime?: string | null): string {
  const s = toShortTime(startTime)
  const e = toShortTime(endTime)
  if (!s || !e) return ""
  const mins = getShiftDurationMinutes(s, e)
  const h = Math.floor(mins / 60)
  const m = mins % 60
  if (h === 0) return `${m} phút`
  if (m === 0) return `${h} tiếng`
  return `${h} tiếng ${m} phút`
}

/**
 * Formats the night/overnight badge text, e.g. "Qua đêm → sáng 13/11" or "Ca đêm".
 */
export function getShiftNightBadgeLabelVi(
  workDate?: string | null,
  startTime?: string | null,
  endTime?: string | null
): string {
  if (isOvernightShift(startTime, endTime)) {
    const e = toShortTime(endTime)
    const [h] = e ? e.split(":").map(Number) : [6]
    const period = h < 11 ? "sáng" : h < 14 ? "trưa" : "chiều"
    const nextDate = workDate ? ` ${getNextWorkDateShortVi(workDate)}` : " hôm sau"
    return `Qua đêm → ${period}${nextDate}`
  }
  return "Ca đêm"
}

/**
 * Returns true when a shift crosses midnight into the next calendar day (endTime <= startTime).
 */
export function isOvernightShift(startTime?: string | null, endTime?: string | null): boolean {
  const s = toShortTime(startTime)
  const e = toShortTime(endTime)
  return Boolean(s && e && e <= s)
}

/**
 * Returns true when a shift falls within or crosses the night-work window (22:00 - 06:00).
 */
export function isNightShift(startTime?: string | null, endTime?: string | null): boolean {
  const s = toShortTime(startTime)
  const e = toShortTime(endTime)
  if (!s || !e) return false
  return e <= s || s >= "22:00" || e > "22:00" || s < "06:00"
}

/**
 * Calculates the duration of a shift in minutes, accounting for overnight shifts crossing midnight.
 */
export function getShiftDurationMinutes(startTime: string, endTime: string): number {
  const [sH, sM] = toShortTime(startTime).split(":").map(Number)
  const [eH, eM] = toShortTime(endTime).split(":").map(Number)
  const startMins = sH * 60 + sM
  const endMins = eH * 60 + eM
  return endMins > startMins ? endMins - startMins : 24 * 60 - startMins + endMins
}

/**
 * Computes the local [startMs, endMs) epoch timestamps for a shift on a given workDate ("YYYY-MM-DD").
 * Automatically adds 1 calendar day to endMs when the shift is an overnight shift.
 */
export function getShiftIntervalMs(
  workDate: string,
  startTime: string,
  endTime: string
): { startMs: number; endMs: number } {
  const [y, mon, d] = workDate.slice(0, 10).split("-").map(Number)
  const [sH, sM] = toShortTime(startTime).split(":").map(Number)
  const [eH, eM] = toShortTime(endTime).split(":").map(Number)
  const startMs = new Date(y, mon - 1, d, sH, sM).getTime()
  const addDay = eH * 60 + eM <= sH * 60 + sM ? 1 : 0
  const endMs = new Date(y, mon - 1, d + addDay, eH, eM).getTime()
  return { startMs, endMs }
}

/**
 * Computes the exact epoch timestamp (ms) when a shift ends, or null if inputs are incomplete/invalid.
 */
export function getShiftEndMs(
  workDate?: string | null,
  startTime?: string | null,
  endTime?: string | null
): number | null {
  if (!workDate || !endTime) return null
  try {
    const [h, m] = toShortTime(endTime).split(":").map(Number)
    const [y, mon, d] = workDate.slice(0, 10).split("-").map(Number)
    const addDay = isOvernightShift(startTime, endTime) ? 1 : 0
    return new Date(y, mon - 1, d + addDay, h, m).getTime()
  } catch {
    return null
  }
}

/**
 * Returns natural Vietnamese phrasing for the next-day end time of an overnight shift.
 */
export function getOvernightEndPeriodVi(endTime?: string | null): string {
  const e = toShortTime(endTime)
  if (!e) return "hôm sau"
  const [h] = e.split(":").map(Number)
  if (h < 11) return "sáng hôm sau"
  if (h < 14) return "trưa hôm sau"
  return "hôm sau"
}

/**
 * Formats a shift time range as "HH:mm – HH:mm" or "HH:mm – HH:mm sáng hôm sau" for overnight shifts.
 */
export function formatShiftTimeRange(
  startTime?: string | null,
  endTime?: string | null,
  separator = " – ",
  overnightSuffix?: string
): string {
  const s = toShortTime(startTime)
  const e = toShortTime(endTime)
  if (!s && !e) return ""
  const suffix = overnightSuffix ?? ` ${getOvernightEndPeriodVi(e)}`
  return `${s}${separator}${e}${isOvernightShift(s, e) ? suffix : ""}`
}
