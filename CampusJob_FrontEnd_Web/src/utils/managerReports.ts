import { normalizeReportStatus, type ReportItemDto } from "../api/reports"

export type ReportFilter = "ALL" | ReturnType<typeof normalizeReportStatus>

export function groupManagerReports(items: ReportItemDto[]) {
  const groups: Record<ReportFilter, ReportItemDto[]> = {
    ALL: [], PENDING: [], RESOLVED: [], REJECTED: [],
  }
  // Pages can overlap. A report must have one React key and belong to just one status.
  const byId = new Map<string, ReportItemDto>()
  for (const item of items) byId.set(String(item.id), item)
  for (const item of byId.values()) {
    groups.ALL.push(item)
    groups[normalizeReportStatus(item.status)].push(item)
  }
  return groups
}
