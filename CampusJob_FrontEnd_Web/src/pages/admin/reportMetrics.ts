import type { AdminReportData } from "../../api/admin"

export type GrowthUnit = "month" | "week"
export interface GrowthBucket { label: string; fromDate: string; toDate: string; seekers: number; recruiters: number }

const iso = (date: Date) => date.toISOString().slice(0, 10)
export const reportDate = (value: string) => value.split("-").reverse().join("/")
export const reportPercent = (value: number, total: number) =>
  (total ? value * 100 / total : 0).toLocaleString("vi-VN", { maximumFractionDigits: 1 }) + "%"

export function reportGrowthBuckets(rows: AdminReportData["growth"], toDate: string, unit: GrowthUnit, fromDate?: string): GrowthBucket[] {
  const anchor = new Date(toDate + "T00:00:00Z")
  if (Number.isNaN(anchor.getTime())) return []
  if (unit === "month") anchor.setUTCDate(1)
  else anchor.setUTCDate(anchor.getUTCDate() - (anchor.getUTCDay() + 6) % 7)
  return Array.from({ length: 6 }, (_, index) => {
    const start = new Date(anchor)
    if (unit === "month") start.setUTCMonth(start.getUTCMonth() - 5 + index)
    else start.setUTCDate(start.getUTCDate() - (5 - index) * 7)
    const end = new Date(start)
    if (unit === "month") end.setUTCMonth(end.getUTCMonth() + 1)
    else end.setUTCDate(end.getUTCDate() + 7)
    end.setUTCDate(end.getUTCDate() - 1)
    const first = fromDate && fromDate > iso(start) ? fromDate : iso(start)
    const last = iso(end) > toDate ? toDate : iso(end)
    const included = rows.filter(row => row.date >= first && row.date <= last)
    return {
      label: unit === "month" ? `T${start.getUTCMonth() + 1}` : iso(start).slice(5).split("-").reverse().join("/"),
      fromDate: first, toDate: last,
      seekers: included.reduce((sum, row) => sum + row.newJobSeekers, 0),
      recruiters: included.reduce((sum, row) => sum + row.newRecruiters, 0),
    }
  }).filter(bucket => bucket.fromDate <= bucket.toDate)
}
