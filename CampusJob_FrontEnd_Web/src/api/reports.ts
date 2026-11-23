import { apiClient } from "./client"

export type BackendReportTargetType =
  | "USER"
  | "JOB"
  | "APPLICATION"
  | "REVIEW"
  | "POST"
  | "COMMENT"
  | 0
  | 1
  | 2
  | 3
  | 4
  | 5

export type BackendReportStatus =
  | "PENDING"
  | "IN_REVIEW"
  | "ACCEPTED"
  | "REJECTED"
  | "RESOLVED"
  | 0
  | 1
  | 2
  | 3
  | 4

export interface ReportItemDto {
  id: number
  reporterId: string
  reporterName?: string | null
  reporterEmail?: string | null
  targetType: BackendReportTargetType
  targetId: string
  targetTitle?: string | null
  reason: string
  status: BackendReportStatus
  createdAtUtc: string
  resolutionAction?: string | null
  resolutionNote?: string | null
  resolvedBy?: string | null
  resolvedAtUtc?: string | null
}

export interface ReportsListResponse {
  items: ReportItemDto[]
  hasMore: boolean
  nextAfterId: number | null
}

export interface ReportQueryFilters {
  status?: string | number
  targetType?: string | number
  targetId?: string
  search?: string
  limit?: number
  afterId?: number
}

export function normalizeReportStatus(
  status: BackendReportStatus | string,
): "PENDING" | "RESOLVED" | "REJECTED" {
  if (status === 0 || status === "PENDING" || status === "Pending") return "PENDING"
  if (status === 1 || status === "IN_REVIEW" || status === "InReview") return "PENDING"
  if (status === 2 || status === "ACCEPTED" || status === "Accepted") return "RESOLVED"
  if (status === 3 || status === "REJECTED" || status === "Rejected") return "REJECTED"
  if (status === 4 || status === "RESOLVED" || status === "Resolved") return "RESOLVED"
  return "PENDING"
}

export function normalizeReportTargetType(
  targetType: BackendReportTargetType | string,
): "USER" | "JOB" | "APPLICATION" | "REVIEW" | "POST" | "COMMENT" {
  if (targetType === 0 || targetType === "USER" || targetType === "User") return "USER"
  if (targetType === 1 || targetType === "JOB" || targetType === "Job") return "JOB"
  if (targetType === 2 || targetType === "APPLICATION" || targetType === "Application") return "APPLICATION"
  if (targetType === 3 || targetType === "REVIEW" || targetType === "Review") return "REVIEW"
  if (targetType === 4 || targetType === "POST" || targetType === "Post") return "POST"
  if (targetType === 5 || targetType === "COMMENT" || targetType === "Comment") return "COMMENT"
  return "POST"
}

export const reportsApi = {
  async getReports(filters?: ReportQueryFilters): Promise<ReportsListResponse> {
    const params: ReportQueryFilters = {
      ...filters,
      limit: Math.min(Math.max(filters?.limit ?? 50, 1), 50),
    }
    const { data } = await apiClient.get<ReportsListResponse>("/reports", {
      params,
    })
    return data
  },

  async getReportById(id: number): Promise<ReportItemDto> {
    const { data } = await apiClient.get<ReportItemDto>(`/reports/${id}`)
    return data
  },

  async updateReportStatus(
    id: number,
    status: number | string,
    payload?: { reason?: string; action?: string },
  ): Promise<void> {
    await apiClient.patch(`/reports/${id}/status`, {
      status,
      reason: payload?.reason,
      action: payload?.action,
    })
  },

  async createModerationAction(
    id: number,
    payload: {
      action: number | string
      reason?: string
      newStatus?: string
    },
  ): Promise<{ id: number }> {
    const { data } = await apiClient.post<{ id: number }>(
      `/reports/${id}/moderation-actions`,
      payload,
    )
    return data
  },
}
