/** Giờ "về trước" từ 00:00 đến hết 06:00 được hiểu là rạng sáng hôm sau ngày làm. */
const LAST_EARLY_MORNING = "06:00"
const WEEKDAYS = ["Chủ nhật", "thứ Hai", "thứ Ba", "thứ Tư", "thứ Năm", "thứ Sáu", "thứ Bảy"]

// Cộng ngày theo UTC để không phụ thuộc múi giờ của máy người dùng.
function toUtcDate(isoDate: string): Date {
  const [year, month, day] = isoDate.split("-").map(Number)
  return new Date(Date.UTC(year, month - 1, day))
}

/** "HH:mm" → "YYYY-MM-DDTHH:mm" theo ngày làm; chưa chọn giờ thì null. */
export function resolveHomeBy(workDate: string, homeBy: string | null | undefined): string | null {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(workDate) || !/^([01]\d|2[0-3]):[0-5]\d$/.test(homeBy ?? "")) return null
  const date = toUtcDate(workDate)
  if (homeBy! <= LAST_EARLY_MORNING) date.setUTCDate(date.getUTCDate() + 1)
  return `${date.toISOString().slice(0, 10)}T${homeBy}`
}

/** "2026-12-30T01:00" → "trước 01:00 thứ Tư 30/12". */
export function describeHomeBy(resolved: string): string {
  const [day, time] = resolved.split("T")
  const [, month, date] = day.split("-")
  return `trước ${time.slice(0, 5)} ${WEEKDAYS[toUtcDate(day).getUTCDay()]} ${date}/${month}`
}
