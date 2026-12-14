import { normalizeWork, type ApplicationWork } from './applicationWork'
import axios from "axios"
import { parseUtcDate } from "./users"
import { apiClient } from "./client"
import {
  type ApplicationStatus,
  formatOfferRemainingVi,
  getApplicationErrorMessage,
  mapApplicationStatusToQueryParam,
  normalizeApplicationStatus,
} from "./applications"

export function formatOfferDeadlineVi(iso?: string | null, includeSeconds = false): string {
  const date = parseUtcDate(iso)
  if (!date) return "—"
  const timeZone = "Asia/Ho_Chi_Minh"
  const clock = date.toLocaleTimeString("vi-VN", {
    timeZone, hourCycle: "h23", hour: "2-digit", minute: "2-digit",
    second: includeSeconds ? "2-digit" : undefined,
  })
  const day = date.toLocaleDateString("vi-VN", {
    timeZone, day: "2-digit", month: "2-digit", year: "numeric",
  })
  return `${clock} · ${day}`
}

export type OfferInboxFilterStatus =
  | ""
  | "OFFERED"
  | "CONFIRMED"
  | "DECLINED"
  | "OFFER_EXPIRED"
  | "CANCELLED_CONFLICT"

export interface OfferInboxItemDto extends ApplicationWork {
  applicationId: number
  jobId: number
  jobTimeSlotId: number | null
  jobTitle: string
  recruiterId: string
  companyName: string
  workDate: string
  startTime: string
  endTime: string
  salary: number | null
  status: ApplicationStatus
  offeredAtUtc: string | null
  offerExpiresAtUtc: string | null
  effectiveDeadlineUtc: string | null
  respondedAtUtc: string | null
  confirmedAtUtc: string | null
  hasValidOfferTerms: boolean
  isExpired: boolean
  hasConfirmedShiftConflict: boolean
  serverTimeUtc?: string | null
  recruitmentExpiresAtUtc?: string | null
  confirmBlockedReason?: string | null
  canConfirm: boolean
  canDecline: boolean
  companyLogoUrl?: string | null
  address?: string | null
}

export interface PaginatedOffersDto {
  items: OfferInboxItemDto[]
  pageNumber: number
  pageSize: number
  totalCount: number
  totalPages: number
  hasPreviousPage: boolean
  hasNextPage: boolean
}

export interface OfferConflictItemDto extends ApplicationWork {
  applicationId: number
  jobId: number
  jobTimeSlotId: number | null
  jobTitle: string
  companyName: string
  workDate: string
  startTime: string
  endTime: string
  status: ApplicationStatus
  resultingStatus: ApplicationStatus | null
}

export interface OfferImpactDto {
  impactVersion: string
  affectedApplications: OfferConflictItemDto[]
  blockingConfirmedApplications: OfferConflictItemDto[]
}

export interface OfferDetailDto extends ApplicationWork {
  applicationId: number
  jobId: number
  jobTimeSlotId: number | null
  jobTitle: string
  companyName: string
  address: string
  workDate: string
  startTime: string
  endTime: string
  status: ApplicationStatus
  effectiveDeadlineUtc: string | null
  serverTimeUtc: string
  recruitmentExpiresAtUtc?: string | null
  confirmBlockedReason?: string | null
  hasValidOfferTerms: boolean
  isExpired: boolean
  canConfirm: boolean
  canDecline: boolean
  impact: OfferImpactDto
}

export interface ConfirmJobOfferPayload {
  impactVersion: string
}

export interface OfferResponseDto {
  applicationId: number
  status: ApplicationStatus
  respondedAtUtc: string | null
  confirmedAtUtc: string | null
  isReplay: boolean
  affectedApplicationIds: number[]
}

export interface GetMyJobOffersParams {
  pageNumber?: number
  pageSize?: number
  status?: ApplicationStatus | null
}

export const OFFER_STATUS_FILTER_OPTIONS: ReadonlyArray<{
  value: OfferInboxFilterStatus
  label: string
}> = [
  { value: "", label: "Tất cả lời mời" },
  { value: "OFFERED", label: "Đang chờ phản hồi" },
  { value: "CONFIRMED", label: "Đã chốt ca" },
  { value: "DECLINED", label: "Đã từ chối" },
  { value: "OFFER_EXPIRED", label: "Quá hạn lời mời" },
  { value: "CANCELLED_CONFLICT", label: "Hủy do trùng lịch" },
]

function normalizeTimeString(raw: unknown): string {
  const text = String(raw ?? "").trim()
  if (!text) return ""
  const parts = text.split(":")
  if (parts.length >= 2) {
    return `${parts[0].padStart(2, "0")}:${parts[1].padStart(2, "0")}`
  }
  return text
}

function normalizeOfferInboxItemDto(raw: any): OfferInboxItemDto {
  return {
    applicationId: Number(raw.applicationId ?? raw.id),
    jobId: Number(raw.jobId),
    ...normalizeWork(raw),
    jobTimeSlotId: raw.jobTimeSlotId == null ? null : Number(raw.jobTimeSlotId),
    jobTitle: raw.jobTitle ?? "",
    recruiterId: raw.recruiterId ?? "",
    companyName: raw.companyName ?? "",
    workDate: String(raw.workDate ?? ""),
    startTime: normalizeTimeString(raw.startTime),
    endTime: normalizeTimeString(raw.endTime),
    salary: raw.salary === null || raw.salary === undefined ? null : Number(raw.salary),
    status: normalizeApplicationStatus(raw.status),
    offeredAtUtc: raw.offeredAtUtc ?? null,
    offerExpiresAtUtc: raw.offerExpiresAtUtc ?? null,
    effectiveDeadlineUtc: raw.effectiveDeadlineUtc ?? null,
    respondedAtUtc: raw.respondedAtUtc ?? null,
    confirmedAtUtc: raw.confirmedAtUtc ?? null,
    hasValidOfferTerms: Boolean(raw.hasValidOfferTerms),
    isExpired: Boolean(raw.isExpired),
    hasConfirmedShiftConflict: Boolean(raw.hasConfirmedShiftConflict),
    serverTimeUtc: raw.serverTimeUtc ?? null,
    recruitmentExpiresAtUtc: raw.recruitmentExpiresAtUtc ?? null,
    confirmBlockedReason: raw.confirmBlockedReason ?? null,
    canConfirm: Boolean(raw.canConfirm),
    canDecline: Boolean(raw.canDecline),
    companyLogoUrl: raw.companyLogoUrl ?? raw.companyAvatarUrl ?? null,
    address: raw.address ?? null,
  }
}

function normalizeOfferConflictItemDto(raw: any): OfferConflictItemDto {
  return {
    applicationId: Number(raw.applicationId ?? raw.id),
    jobId: Number(raw.jobId),
    ...normalizeWork(raw),
    jobTimeSlotId: raw.jobTimeSlotId == null ? null : Number(raw.jobTimeSlotId),
    jobTitle: raw.jobTitle ?? "",
    companyName: raw.companyName ?? "",
    workDate: String(raw.workDate ?? ""),
    startTime: normalizeTimeString(raw.startTime),
    endTime: normalizeTimeString(raw.endTime),
    status: normalizeApplicationStatus(raw.status),
    resultingStatus:
      raw.resultingStatus === null || raw.resultingStatus === undefined || raw.resultingStatus === ""
        ? null
        : normalizeApplicationStatus(raw.resultingStatus),
  }
}

function normalizeOfferImpactDto(raw: any): OfferImpactDto {
  return {
    impactVersion: String(raw?.impactVersion ?? ""),
    affectedApplications: Array.isArray(raw?.affectedApplications)
      ? raw.affectedApplications.map(normalizeOfferConflictItemDto)
      : [],
    blockingConfirmedApplications: Array.isArray(raw?.blockingConfirmedApplications)
      ? raw.blockingConfirmedApplications.map(normalizeOfferConflictItemDto)
      : [],
  }
}

function normalizeOfferDetailDto(raw: any): OfferDetailDto {
  return {
    applicationId: Number(raw.applicationId ?? raw.id),
    jobId: Number(raw.jobId),
    ...normalizeWork(raw),
    jobTimeSlotId: raw.jobTimeSlotId == null ? null : Number(raw.jobTimeSlotId),
    jobTitle: raw.jobTitle ?? "",
    companyName: raw.companyName ?? "",
    address: raw.address ?? "",
    workDate: String(raw.workDate ?? ""),
    startTime: normalizeTimeString(raw.startTime),
    endTime: normalizeTimeString(raw.endTime),
    status: normalizeApplicationStatus(raw.status),
    effectiveDeadlineUtc: raw.effectiveDeadlineUtc ?? null,
    serverTimeUtc: raw.serverTimeUtc ?? new Date().toISOString(),
    recruitmentExpiresAtUtc: raw.recruitmentExpiresAtUtc ?? null,
    confirmBlockedReason: raw.confirmBlockedReason ?? null,
    hasValidOfferTerms: Boolean(raw.hasValidOfferTerms),
    isExpired: Boolean(raw.isExpired),
    canConfirm: Boolean(raw.canConfirm),
    canDecline: Boolean(raw.canDecline),
    impact: normalizeOfferImpactDto(raw.impact),
  }
}

function normalizeOfferResponseDto(raw: any): OfferResponseDto {
  return {
    applicationId: Number(raw.applicationId ?? raw.id),
    status: normalizeApplicationStatus(raw.status),
    respondedAtUtc: raw.respondedAtUtc ?? null,
    confirmedAtUtc: raw.confirmedAtUtc ?? null,
    isReplay: Boolean(raw.isReplay),
    affectedApplicationIds: Array.isArray(raw.affectedApplicationIds)
      ? raw.affectedApplicationIds.map((item: unknown) => Number(item))
      : [],
  }
}

export function getOfferErrorCode(error: unknown): number | null {
  if (axios.isAxiosError(error)) {
    const data = error.response?.data as any
    const code = Number(data?.code ?? data?.Code)
    if (!Number.isNaN(code) && code > 0) return code
  }
  return null
}

export function isOfferImpactChangedError(error: unknown): boolean {
  return getOfferErrorCode(error) === 3030
}

export function getOfferErrorMessage(error: unknown): string {
  return getApplicationErrorMessage(error)
}

export function isConflictImpactAcknowledged(
  acknowledgedImpactVersion: string | null | undefined,
  currentImpactVersion: string | null | undefined,
): boolean {
  if (!acknowledgedImpactVersion || !currentImpactVersion) return false
  return acknowledgedImpactVersion.trim() === currentImpactVersion.trim()
}

export function computeEffectiveOfferServerNowMs(
  serverTimeUtc: string | null | undefined,
  loadedAtClientMs: number,
  currentClientMs: number = Date.now(),
): number {
  const elapsedMs = Math.max(0, currentClientMs - loadedAtClientMs)
  if (!serverTimeUtc) return currentClientMs
  const baseServerMs = parseUtcDate(serverTimeUtc)?.getTime() ?? NaN
  if (Number.isNaN(baseServerMs)) return currentClientMs
  return baseServerMs + elapsedMs
}

export interface LiveOfferWindowState {
  notice: string | null
  serverNowMs: number
  isExpired: boolean
  canConfirm: boolean
  canDecline: boolean
  countdownText: string | null
}

const blockMessages: Record<string, string> = {
  JOB_EXPIRED: "Tin đã hết hạn tuyển nên bạn không thể nhận việc.",
  JOB_CLOSED: "Nhà tuyển dụng đã đóng tin nên bạn không thể nhận việc.",
  JOB_REJECTED: "Tin không còn đáp ứng điều kiện kiểm duyệt nên bạn không thể nhận việc.",
  CONFIRMED_SHIFT_CONFLICT: "Bạn đã nhận một ca khác trùng lịch.",
  INVALID_OFFER_TERMS: "Thời hạn lời mời chưa hợp lệ.",
}

export function evaluateLiveOfferWindow(
  detail: Pick<
    OfferInboxItemDto,
    "isExpired" | "canConfirm" | "canDecline" | "effectiveDeadlineUtc" | "serverTimeUtc"
    | "recruitmentExpiresAtUtc" | "confirmBlockedReason"
  > | null,
  loadedAtClientMs: number,
  currentClientMs: number = Date.now(),
): LiveOfferWindowState {
  if (!detail) {
    return {
      serverNowMs: currentClientMs,
      notice: null,
      isExpired: false,
      canConfirm: false,
      canDecline: false,
      countdownText: null,
    }
  }
  const serverNowMs = computeEffectiveOfferServerNowMs(
    detail.serverTimeUtc,
    loadedAtClientMs,
    currentClientMs,
  )
  const deadlineMs = parseUtcDate(detail.effectiveDeadlineUtc)?.getTime() ?? NaN
  const reachedDeadline = !Number.isNaN(deadlineMs) && serverNowMs >= deadlineMs
  const isExpired = Boolean(detail.isExpired) || reachedDeadline
  const cutoff = parseUtcDate(detail.recruitmentExpiresAtUtc)?.getTime() ?? NaN
  const reason = detail.confirmBlockedReason ?? (serverNowMs >= cutoff ? "JOB_EXPIRED" : null)
  const canConfirm = detail.canConfirm && !reason && !isExpired
  const canDecline = detail.canDecline && !isExpired
  let notice = null
  if (canConfirm && cutoff < deadlineMs) {
    notice = `Để nhận việc, hãy xác nhận trước khi tin hết hạn tuyển lúc ${formatOfferDeadlineVi(detail.recruitmentExpiresAtUtc)}.`
  } else if (!canConfirm && !isExpired) {
    const message = blockMessages[reason ?? ""] ?? "Hiện bạn không thể xác nhận nhận việc."
    notice = canDecline
      ? `${message} Bạn vẫn có thể từ chối trước ${formatOfferDeadlineVi(detail.effectiveDeadlineUtc)}.`
      : message
  }
  return {
    serverNowMs,
    notice,
    isExpired,
    canConfirm,
    canDecline,
    countdownText: detail.effectiveDeadlineUtc
      ? formatOfferRemainingVi(detail.effectiveDeadlineUtc, serverNowMs)
      : null,
  }
}

export const offersApi = {
  /**
   * 11.01 — Xem hộp thư lời mời nhận ca của ứng viên (UC-90, SRS III.10.1)
   */
  async getMyOffers(params?: GetMyJobOffersParams): Promise<PaginatedOffersDto> {
    const queryParams: Record<string, string | number> = {}
    if (params?.pageNumber !== undefined) queryParams.pageNumber = params.pageNumber
    if (params?.pageSize !== undefined) queryParams.pageSize = params.pageSize
    const statusParam = mapApplicationStatusToQueryParam(params?.status)
    if (statusParam) queryParams.status = statusParam

    const { data } = await apiClient.get<any>("/offers/my-offers", {
      params: queryParams,
    })

    const items = Array.isArray(data?.items)
      ? data.items.map(normalizeOfferInboxItemDto)
      : []

    return {
      items,
      pageNumber: Number(data?.pageNumber ?? params?.pageNumber ?? 1),
      pageSize: Number(data?.pageSize ?? params?.pageSize ?? 20),
      totalCount: Number(data?.totalCount ?? items.length),
      totalPages: Number(data?.totalPages ?? 0),
      hasPreviousPage: Boolean(data?.hasPreviousPage),
      hasNextPage: Boolean(data?.hasNextPage),
    }
  },

  /**
   * 11.02 — Xem chi tiết lời mời nhận ca và danh sách đơn trùng lịch bị ảnh hưởng (UC-90, SRS III.10.2)
   */
  async getOfferDetail(id: number): Promise<OfferDetailDto> {
    const { data } = await apiClient.get<any>(`/offers/${id}`)
    return normalizeOfferDetailDto(data)
  },

  /**
   * 11.03 & 11.05 — Xác nhận lời mời nhận ca và tự động xử lý các đơn trùng lịch (UC-90, BR-19, BR-33)
   */
  async confirmOffer(id: number, impactVersion: string): Promise<OfferResponseDto> {
    const { data } = await apiClient.post<any>(`/offers/${id}/confirm`, {
      impactVersion: impactVersion.trim(),
    })
    return normalizeOfferResponseDto(data)
  },

  /**
   * 11.03 — Từ chối lời mời nhận ca (UC-90, BR-18, BR-19)
   */
  async declineOffer(id: number): Promise<OfferResponseDto> {
    const { data } = await apiClient.post<any>(`/offers/${id}/decline`)
    return normalizeOfferResponseDto(data)
  },
}
