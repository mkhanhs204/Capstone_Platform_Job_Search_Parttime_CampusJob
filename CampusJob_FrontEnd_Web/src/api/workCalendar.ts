import { normalizeJobType } from "./recruiters"
import type { ApplicationWork } from "./applicationWork"
export const vietnamDate = (date = new Date()) => new Intl.DateTimeFormat("en-CA", {timeZone:"Asia/Ho_Chi_Minh"}).format(date)
export function isCalendarRangeValid(from: string, to: string): boolean {
  const first = Date.parse(from + "T00:00:00Z"), last = Date.parse(to + "T00:00:00Z")
  return /^\d{4}-\d{2}-\d{2}$/.test(from) && /^\d{4}-\d{2}-\d{2}$/.test(to) &&
    Number.isFinite(first) && Number.isFinite(last) && last >= first && last - first <= 366 * 86400000
}
export function workOccurrences<T extends ApplicationWork>(work: T, from: string, to: string): T[] {
  if (from > to) return []
  const type = normalizeJobType(work.jobType)
  if (type === 3) {
    if (!work.deadline) return []
    const instant = new Date(/(Z|[+-]\d{2}:\d{2})$/.test(work.deadline) ? work.deadline : work.deadline + "Z")
    if (!Number.isFinite(instant.getTime())) return []
    const workDate = vietnamDate(instant)
    return workDate >= from && workDate <= to ? [{...work,workDate,startTime:"",endTime:""}] : []
  }
  if (type !== 2) return work.workDate && work.workDate >= from && work.workDate <= to ? [work] : []
  let days: unknown
  try { days = JSON.parse(work.recurringDaysOfWeek || "[]") } catch { return [] }
  if (!Array.isArray(days) || !days.length || days.some(d => !Number.isInteger(d) || d < 1 || d > 7)) return []
  const start = [from,work.recurringStartDate || from].sort().at(-1)!
  const end = [to,work.recurringEndDate || to].sort()[0]
  const cursor = new Date(start + "T00:00:00Z"), result: T[] = []
  if (!Number.isFinite(cursor.getTime())) return []
  for (let n=0;n<367 && cursor.toISOString().slice(0,10)<=end;n++,cursor.setUTCDate(cursor.getUTCDate()+1)) {
    if(days.includes(cursor.getUTCDay() || 7))result.push({...work,workDate:cursor.toISOString().slice(0,10)})
  }
  return result
}
