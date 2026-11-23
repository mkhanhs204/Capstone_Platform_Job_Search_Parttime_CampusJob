import type { SavedJobDto } from "../api/savedJobs"

export const SAVED_SALARY_UNITS = ["HOURLY", "SHIFT", "DAILY", "MONTHLY", "PROJECT"] as const
export type SavedSalaryUnit = typeof SAVED_SALARY_UNITS[number]
export type SavedSortOrder = "newest" | "salary-desc" | "salary-asc" | "title"
export const SAVED_SALARY_LABELS: Record<SavedSalaryUnit, string> = {
  HOURLY: "giờ", SHIFT: "ca", DAILY: "ngày", MONTHLY: "tháng", PROJECT: "dự án",
}

export function getSavedSalaryUnit(value: unknown): SavedSalaryUnit | null {
  if (value === null || value === undefined || String(value).trim() === "") return null
  const normalized = String(value).trim().toUpperCase()
  const index = SAVED_SALARY_UNITS.indexOf(normalized as SavedSalaryUnit)
  if (index >= 0) return SAVED_SALARY_UNITS[index]
  return /^[0-4]$/.test(normalized) ? SAVED_SALARY_UNITS[Number(normalized)] : null
}

function amount(job: SavedJobDto): number | null {
  const value = job.salaryPerHour
  return value !== null && value !== undefined && Number.isFinite(Number(value)) && Number(value) >= 0
    ? Number(value) : null
}

export function formatSavedSalary(job: SavedJobDto): string {
  const value = amount(job)
  if (value === null) return "Thỏa thuận"
  const unit = getSavedSalaryUnit(job.salaryType)
  return `${value.toLocaleString("vi-VN")}đ${unit ? "/" + SAVED_SALARY_LABELS[unit] : " (chưa rõ đơn vị)"}`
}

function newest(a: SavedJobDto, b: SavedJobDto): number {
  const aDate = Date.parse(a.savedAtUtc), bDate = Date.parse(b.savedAtUtc)
  return (Number.isFinite(bDate) ? bDate : 0) - (Number.isFinite(aDate) ? aDate : 0) || b.jobId - a.jobId
}

export function filterSavedJobs(jobs: SavedJobDto[], options: {
  query: string; category: string; salaryUnit: SavedSalaryUnit | "all"; minPay: number; sort: SavedSortOrder
}): SavedJobDto[] {
  const query = options.query.trim().toLocaleLowerCase("vi-VN")
  const minimum = Number.isFinite(options.minPay) ? Math.max(0, options.minPay) : 0
  return jobs.filter(job => {
    if (query && ![job.title, job.companyName, job.address, job.categoryName]
      .some(text => text?.toLocaleLowerCase("vi-VN").includes(query))) return false
    if (options.category !== "all" && job.categoryName !== options.category) return false
    if (options.salaryUnit !== "all" && getSavedSalaryUnit(job.salaryType) !== options.salaryUnit) return false
    if (options.salaryUnit !== "all" && minimum > 0 && (amount(job) === null || amount(job)! < minimum)) return false
    return true
  }).sort((a, b) => {
    if (options.sort === "newest") return newest(a, b)
    if (options.sort === "title") return a.title.localeCompare(b.title, "vi") || newest(a, b)
    const aAmount = amount(a), bAmount = amount(b)
    if (aAmount === null || bAmount === null) {
      if (aAmount !== bAmount) return aAmount === null ? 1 : -1
      return newest(a, b)
    }
    const aUnit = getSavedSalaryUnit(a.salaryType), bUnit = getSavedSalaryUnit(b.salaryType)
    const rank = (unit: SavedSalaryUnit | null) => unit === null ? SAVED_SALARY_UNITS.length : SAVED_SALARY_UNITS.indexOf(unit)
    if (aUnit !== bUnit) return rank(aUnit) - rank(bUnit)
    if (aUnit === null) return newest(a, b)
    return (options.sort === "salary-asc" ? aAmount - bAmount : bAmount - aAmount) || newest(a, b)
  })
}
