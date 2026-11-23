import { apiClient } from "./client"

export type PolicyScope = "ALL" | "JOB" | "POST" | "COMMENT" | "REVIEW"
export type PolicyModerationAction = "PENDING_REVIEW" | "FLAG" | "HIDE"

export interface AIModerationPolicyDto {
  id: number
  ruleName: string
  ruleScope: PolicyScope | string
  confidenceThreshold: number
  moderationAction: PolicyModerationAction | string
  isActive: boolean
  createdAtUtc: string
  updatedAtUtc: string
}

export interface AIModerationPoliciesPageDto {
  items: AIModerationPolicyDto[]
  pageNumber: number
  pageSize: number
  totalCount: number
  totalPages: number
  hasPreviousPage: boolean
  hasNextPage: boolean
}

export interface GetAIModerationPoliciesParams {
  search?: string
  scope?: string
  moderationAction?: PolicyModerationAction | string
  isActive?: boolean
  pageNumber?: number
  pageSize?: number
}

export interface SaveAIModerationPolicyPayload {
  ruleName: string
  ruleScope: PolicyScope
  confidenceThreshold: number
  moderationAction: PolicyModerationAction
  isActive: boolean
}

export function normalizePolicyScope(raw?: string | null): PolicyScope {
  const norm = (raw || "").trim().toUpperCase()
  if (norm === "JOB" || norm === "POST" || norm === "COMMENT" || norm === "REVIEW" || norm === "ALL") {
    return norm
  }
  return "ALL"
}

export function normalizePolicyAction(raw?: string | null): PolicyModerationAction {
  const norm = (raw || "").trim().toUpperCase()
  if (norm === "FLAG" || norm === "HIDE" || norm === "PENDING_REVIEW") {
    return norm
  }
  return "PENDING_REVIEW"
}

export const aiModerationPoliciesApi = {
  /**
   * Lấy danh sách quy tắc / chính sách kiểm duyệt AI (phân trang, tìm kiếm, lọc theo phạm vi & trạng thái)
   */
  async getPolicies(params: GetAIModerationPoliciesParams = {}): Promise<AIModerationPoliciesPageDto> {
    const query: Record<string, string | number | boolean> = {
      pageNumber: params.pageNumber ?? 1,
      pageSize: params.pageSize ?? 20,
    }
    if (params.search?.trim()) query.search = params.search.trim().slice(0, 100)
    if (params.scope?.trim()) query.scope = params.scope.trim().toUpperCase()
    if (params.moderationAction?.trim()) query.moderationAction = params.moderationAction.trim().toUpperCase()
    if (typeof params.isActive === "boolean") query.isActive = params.isActive

    const { data } = await apiClient.get<AIModerationPoliciesPageDto>("/admin/ai-moderation-policies", {
      params: query,
    })
    return data
  },

  /**
   * Tạo mới quy tắc kiểm duyệt AI
   */
  async createPolicy(payload: SaveAIModerationPolicyPayload): Promise<{ id: number; message: string }> {
    const { data } = await apiClient.post<{ id: number; message: string }>("/admin/ai-moderation-policies", {
      ruleName: payload.ruleName.trim(),
      ruleScope: payload.ruleScope,
      confidenceThreshold: Number(payload.confidenceThreshold.toFixed(2)),
      moderationAction: payload.moderationAction,
      isActive: payload.isActive,
    })
    return data
  },

  /**
   * Cập nhật thông tin quy tắc kiểm duyệt AI
   */
  async updatePolicy(id: number, payload: SaveAIModerationPolicyPayload): Promise<{ id: number; message: string }> {
    const { data } = await apiClient.put<{ id: number; message: string }>(`/admin/ai-moderation-policies/${id}`, {
      ruleName: payload.ruleName.trim(),
      ruleScope: payload.ruleScope,
      confidenceThreshold: Number(payload.confidenceThreshold.toFixed(2)),
      moderationAction: payload.moderationAction,
      isActive: payload.isActive,
    })
    return data
  },

  /**
   * Bật / Tắt nhanh trạng thái quy tắc kiểm duyệt AI
   */
  async updatePolicyStatus(id: number, isActive: boolean): Promise<{ id: number; isActive: boolean; message: string }> {
    const { data } = await apiClient.patch<{ id: number; isActive: boolean; message: string }>(
      `/admin/ai-moderation-policies/${id}/status`,
      { isActive },
    )
    return data
  },
}

