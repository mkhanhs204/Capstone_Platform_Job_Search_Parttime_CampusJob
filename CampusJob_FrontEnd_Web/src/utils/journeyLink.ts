/** Lối vào chung "Xem đường đi". Chỉ mang mã việc, mã ca và ngày giờ của ca, không bao giờ mang tọa độ. */
export interface JourneyLink {
  jobId: number
  shiftRef?: string
  /** Ngày làm (yyyy-MM-dd) và giờ ca (HH:mm). Có đủ ca, ngày và giờ vào thì vẽ đường luôn. */
  date?: string
  start?: string
  end?: string
  /** Mở thẳng "Tìm ca 2 cùng ngày". */
  second?: boolean
}

const SHIFT_REF = /^(slot|recurring):[1-9]\d*$/
const DATE = /^\d{4}-\d{2}-\d{2}$/
const TIME = /^([01]\d|2[0-3]):[0-5]\d$/

export function buildJourneyLink(
  jobId: number,
  shiftRef?: string | null,
  options: Pick<JourneyLink, "date" | "start" | "end" | "second"> = {},
): string {
  const params = new URLSearchParams({ view: "map", journeyJob: String(jobId) })
  if (shiftRef && SHIFT_REF.test(shiftRef)) {
    params.set("journeyShift", shiftRef)
    const { date, start, end, second } = options
    if (date && DATE.test(date) && start && TIME.test(start.slice(0, 5))) {
      params.set("journeyDate", date)
      params.set("journeyStart", start.slice(0, 5))
      if (end && TIME.test(end.slice(0, 5))) params.set("journeyEnd", end.slice(0, 5))
      if (second) params.set("journeyStep", "second")
    }
  }
  return `/jobs?${params.toString()}`
}

export function parseJourneyLink(params: URLSearchParams): JourneyLink | null {
  const rawJob = params.get("journeyJob") ?? ""
  if (!/^[1-9]\d*$/.test(rawJob) || !Number.isSafeInteger(Number(rawJob))) return null
  const shiftRef = params.get("journeyShift") ?? ""
  if (!SHIFT_REF.test(shiftRef)) return { jobId: Number(rawJob) }
  const date = params.get("journeyDate") ?? ""
  const start = params.get("journeyStart") ?? ""
  if (!DATE.test(date) || !TIME.test(start)) return { jobId: Number(rawJob), shiftRef }
  const end = params.get("journeyEnd") ?? ""
  return {
    jobId: Number(rawJob),
    shiftRef,
    date,
    start,
    ...(TIME.test(end) && { end }),
    ...(params.get("journeyStep") === "second" && { second: true }),
  }
}

const pad = (value: number) => String(value).padStart(2, "0")
const isoDate = (day: Date) => `${day.getFullYear()}-${pad(day.getMonth() + 1)}-${pad(day.getDate())}`

/**
 * Ngày làm gần nhất còn đi được của một ca: ca một ngày thì chính ngày đó, ca hằng tuần thì buổi kế tiếp.
 * Trả null khi ca đã qua hết. Thứ trong tuần tính 1 = Thứ Hai.
 */
export function upcomingWorkDate(
  shift: {
    startTime: string
    workDate?: string | null
    recurring?: { startDate?: string | null; endDate?: string | null; daysOfWeek?: string | null } | null
  },
  now = new Date(),
): string | null {
  const today = isoDate(now)
  const clock = `${pad(now.getHours())}:${pad(now.getMinutes())}`
  const stillAhead = (date: string) => date > today || (date === today && shift.startTime.slice(0, 5) > clock)

  if (!shift.recurring) {
    const date = (shift.workDate ?? "").slice(0, 10)
    return DATE.test(date) && stillAhead(date) ? date : null
  }

  const { startDate, endDate, daysOfWeek } = shift.recurring
  const from = (startDate ?? "").slice(0, 10)
  const to = (endDate ?? "").slice(0, 10)
  const days = String(daysOfWeek ?? "").match(/[1-7]/g)?.map(Number) ?? []
  if (!DATE.test(from) || !DATE.test(to) || days.length === 0) return null

  const day = new Date(`${from > today ? from : today}T00:00:00`)
  // Hai tuần là đủ để gặp mọi thứ trong tuần, kể cả khi hôm nay đã qua giờ.
  for (let step = 0; step < 14; step += 1, day.setDate(day.getDate() + 1)) {
    const date = isoDate(day)
    if (date > to) break
    if (days.includes(day.getDay() || 7) && stillAhead(date)) return date
  }
  return null
}
