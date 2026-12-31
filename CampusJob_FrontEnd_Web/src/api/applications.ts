import { normalizeWork, type ApplicationWork } from './applicationWork'
import axios from "axios"
import { apiClient, getErrorMessage } from "./client"
import { parseUtcDate } from "./users"
import { jobsApi } from "./jobs"
import { isOvernightShift, getNextWorkDateShortVi } from "../utils/shiftTimeHelper"

export type ApplicationStatus =
  | "PENDING"
  | "OFFERED"
  | "CONFIRMED"
  | "DECLINED"
  | "OFFER_EXPIRED"
  | "CANCELLED_CONFLICT"
  | "REJECTED"
  | "WITHDRAWN"
  | "COMPLETED"
  | "NO_SHOW"

export type AiScreeningTaskStatus = "PENDING" | "PROCESSING" | "COMPLETED" | "FAILED" | "MANUAL_REVIEW"

export type CriteriaMatchStatus = "MATCH" | "NO_MATCH" | "UNKNOWN"

export interface RecruiterContact {
  phoneNumber?: string | null
  email?: string | null
}

export function canViewRecruiterContact(status: ApplicationStatus) {
  return status === "CONFIRMED" || status === "COMPLETED" || status === "NO_SHOW"
}

// Legacy discovery/calendar consumers keep their original numeric shift contract.
export type ApplicationSummaryDto = Omit<SeekerApplicationSummaryDto, "jobTimeSlotId"> & { jobTimeSlotId: number }
export type SeekerPaginatedApplicationsDto = Omit<PaginatedApplicationsDto, "items"> & { items: SeekerApplicationSummaryDto[] }

export interface SeekerApplicationSummaryDto extends ApplicationWork {
  id: number
  jobId: number
  jobTimeSlotId: number | null
  jobTitle: string
  companyName: string
  workDate: string
  startTime: string
  endTime: string
  salary: number | null
  status: ApplicationStatus
  appliedAtUtc: string
  offerExpiresAtUtc: string | null
  companyLogoUrl?: string | null
  address?: string | null
  recruiterContact?: RecruiterContact | null
}

export interface PaginatedApplicationsDto {
  items: ApplicationSummaryDto[]
  pageNumber: number
  pageSize: number
  totalCount: number
  totalPages: number
  hasPreviousPage: boolean
  hasNextPage: boolean
}

export interface ApplicationStatusHistoryDto {
  id: number
  oldStatus: ApplicationStatus | null
  newStatus: ApplicationStatus
  reasonCode: string | null
  createdAtUtc: string
}

export interface ApplicationCriterionResultDto {
  criterionId: number
  criterionName: string
  matchStatus: CriteriaMatchStatus
  evaluatedAtUtc: string
}

export interface ApplicationDetailDto extends ApplicationWork {
  id: number
  jobId: number
  jobTimeSlotId: number | null
  jobTitle: string
  jobDescription: string
  address: string
  companyName: string
  companyLogoUrl: string | null
  companyWebsiteUrl: string | null
  recruiterContact?: RecruiterContact | null
  workDate: string
  startTime: string
  endTime: string
  salary: number | null
  coverNote: string | null
  status: ApplicationStatus
  appliedAtUtc: string
  updatedAtUtc: string
  offeredAtUtc: string | null
  offerExpiresAtUtc: string | null
  respondedAtUtc: string | null
  confirmedAtUtc: string | null
  completedAtUtc: string | null
  hasCvSnapshot: boolean
  aiScreeningStatus: AiScreeningTaskStatus | null
  statusHistory: ApplicationStatusHistoryDto[]
  criteriaResults: ApplicationCriterionResultDto[]
}

export interface ApplicationCvAccessDto {
  accessUrl: string
  expiresAtUtc: string
}

export interface GetMyApplicationsParams {
  pageNumber?: number
  pageSize?: number
  status?: ApplicationStatus | null
  jobId?: number
}

export interface ApplyForShiftPayload {
  jobId?: number
  jobRecurringShiftId?: number | null
  jobTimeSlotId: number | null
  coverNote?: string | null
  attachCurrentCv?: boolean
  /** Chỉ true khi sinh viên tự đánh dấu cho phép AI đánh giá hồ sơ. */
  aiScreeningConsent?: boolean
}

export interface JobShiftOptionDto {
  id: number
  workDate: string
  startTime: string
  endTime: string
  vacancies: number
  remainingVacancies: number
}

export interface PublicJobCriterionDto {
  id: number
  criterionName: string
  criterionValue: string
  isRequired: boolean
}

export interface PublicJobRecruiterSummaryDto {
  id: string
  companyName: string
  companyAddress: string | null
  avatarUrl: string | null
  isVerified?: boolean
  verifiedEmployerType?: string | null
  verificationBadgeLabel?: string | null
}

export interface PublicJobDetailDto extends ApplicationWork {
  recurringShifts?: import("./recruiters").JobRecurringShiftDto[]
  remainingVacancies?: number
  vacancies?: number
  id: number
  title: string
  coverImageUrl?: string | null
  description: string
  requirements: string | null
  urgent: boolean
  address: string
  latitude: number | null
  longitude: number | null
  salaryPerHour: number | null
  createdAtUtc: string
  expiredAtUtc: string | null
  categoryId: number
  categoryName: string
  recruiter: PublicJobRecruiterSummaryDto
  shifts: JobShiftOptionDto[]
  candidateCriteria: PublicJobCriterionDto[]
  isSaved: boolean
  hasApplied: boolean
}

export const MAX_COVER_NOTE_LENGTH = 1000

const APPLICATION_STATUS_BY_NUMBER: Record<number, ApplicationStatus> = {
  0: "PENDING",
  1: "OFFERED",
  2: "CONFIRMED",
  3: "DECLINED",
  4: "OFFER_EXPIRED",
  5: "CANCELLED_CONFLICT",
  6: "REJECTED",
  7: "WITHDRAWN",
  8: "COMPLETED",
  9: "NO_SHOW",
}

const APPLICATION_STATUS_QUERY_VALUE: Record<ApplicationStatus, string> = {
  PENDING: "Pending",
  OFFERED: "Offered",
  CONFIRMED: "Confirmed",
  DECLINED: "Declined",
  OFFER_EXPIRED: "OfferExpired",
  CANCELLED_CONFLICT: "CancelledConflict",
  REJECTED: "Rejected",
  WITHDRAWN: "Withdrawn",
  COMPLETED: "Completed",
  NO_SHOW: "NoShow",
}

const TERMINAL_APPLICATION_STATUSES = new Set<ApplicationStatus>([
  "DECLINED",
  "OFFER_EXPIRED",
  "CANCELLED_CONFLICT",
  "REJECTED",
  "WITHDRAWN",
  "COMPLETED",
  "NO_SHOW",
])

export function normalizeApplicationStatus(raw?: string | number | null): ApplicationStatus {
  if (typeof raw === "number" && raw in APPLICATION_STATUS_BY_NUMBER) {
    return APPLICATION_STATUS_BY_NUMBER[raw]
  }
  const text = String(raw ?? "").trim()
  if (/^\d+$/.test(text)) {
    const num = Number(text)
    if (num in APPLICATION_STATUS_BY_NUMBER) return APPLICATION_STATUS_BY_NUMBER[num]
  }
  const normalized = text.replace(/[\s-]+/g, "_").toUpperCase()
  switch (normalized) {
    case "PENDING":
      return "PENDING"
    case "OFFERED":
      return "OFFERED"
    case "CONFIRMED":
      return "CONFIRMED"
    case "DECLINED":
      return "DECLINED"
    case "OFFER_EXPIRED":
    case "OFFEREXPIRED":
      return "OFFER_EXPIRED"
    case "CANCELLED_CONFLICT":
    case "CANCELLEDCONFLICT":
      return "CANCELLED_CONFLICT"
    case "REJECTED":
      return "REJECTED"
    case "WITHDRAWN":
      return "WITHDRAWN"
    case "COMPLETED":
      return "COMPLETED"
    case "NO_SHOW":
    case "NOSHOW":
      return "NO_SHOW"
    default:
      return "PENDING"
  }
}

export function mapApplicationStatusToQueryParam(
  status?: ApplicationStatus | string | number | null,
): string | undefined {
  if (status === null || status === undefined || status === "") return undefined
  const canonical = normalizeApplicationStatus(status)
  return APPLICATION_STATUS_QUERY_VALUE[canonical]
}

export function normalizeAiScreeningStatus(
  raw?: string | number | null,
): AiScreeningTaskStatus | null {
  if (raw === null || raw === undefined || raw === "") return null
  if (raw === 0) return "PENDING"
  if (raw === 1) return "PROCESSING"
  if (raw === 2) return "COMPLETED"
  if (raw === 3) return "FAILED"
  if (raw === 4) return "MANUAL_REVIEW"

  const norm = String(raw).trim().toUpperCase()
  if (norm === "PENDING" || norm === "0") return "PENDING"
  if (norm === "PROCESSING" || norm === "1") return "PROCESSING"
  if (norm === "COMPLETED" || norm === "2") return "COMPLETED"
  if (norm === "FAILED" || norm === "3") return "FAILED"
  if (norm === "MANUAL_REVIEW" || norm === "MANUALREVIEW" || norm === "4") return "MANUAL_REVIEW"
  return null
}

export function normalizeCriteriaMatchStatus(raw?: string | number | null): CriteriaMatchStatus {
  if (raw === 0) return "MATCH"
  if (raw === 1) return "NO_MATCH"
  if (raw === 2) return "UNKNOWN"

  const norm = String(raw ?? "").trim().replace(/[\s-]+/g, "_").toUpperCase()
  if (norm === "MATCH" || norm === "0") return "MATCH"
  if (norm === "NO_MATCH" || norm === "NOMATCH" || norm === "1") return "NO_MATCH"
  return "UNKNOWN"
}

export function canWithdrawApplication(status: ApplicationStatus): boolean {
  return status === "PENDING"
}

export function isTerminalApplicationStatus(status: ApplicationStatus): boolean {
  return TERMINAL_APPLICATION_STATUSES.has(status)
}

export interface ApplicationStatusMeta {
  label: string
  shortLabel: string
  badgeClass: string
  description: string
}

export const APPLICATION_STATUS_META: Record<ApplicationStatus, ApplicationStatusMeta> = {
  PENDING: {
    label: "Đang chờ duyệt",
    shortLabel: "Chờ duyệt",
    badgeClass: "bg-sky text-brand",
    description: "Nhà tuyển dụng đang xem xét hồ sơ của bạn cho ca làm việc này.",
  },
  OFFERED: {
    label: "Chờ phản hồi lời mời",
    shortLabel: "Chờ phản hồi",
    badgeClass: "bg-butter text-[#8a6a00]",
    description: "Nhà tuyển dụng đã gửi lời mời nhận ca. Vui lòng phản hồi trước thời hạn.",
  },
  CONFIRMED: {
    label: "Đã chốt ca",
    shortLabel: "Đã chốt ca",
    badgeClass: "bg-mint text-[#12793a]",
    description: "Bạn đã xác nhận nhận ca làm việc này.",
  },
  COMPLETED: {
    label: "Hoàn thành",
    shortLabel: "Hoàn thành",
    badgeClass: "bg-lilac text-[#5b34c9]",
    description: "Ca làm việc đã hoàn tất.",
  },
  DECLINED: {
    label: "Đã từ chối lời mời",
    shortLabel: "Từ chối lời mời",
    badgeClass: "bg-mist text-ink-soft",
    description: "Bạn đã từ chối lời mời nhận ca này.",
  },
  OFFER_EXPIRED: {
    label: "Quá hạn lời mời",
    shortLabel: "Quá hạn lời mời",
    badgeClass: "bg-peach text-[#a24b00]",
    description: "Lời mời nhận ca đã hết thời hạn phản hồi.",
  },
  CANCELLED_CONFLICT: {
    label: "Hủy do trùng lịch",
    shortLabel: "Trùng lịch",
    badgeClass: "bg-peach text-[#a24b00]",
    description: "Đơn được tự động đóng do trùng khung giờ với một ca khác bạn đã chốt.",
  },
  REJECTED: {
    label: "Không phù hợp",
    shortLabel: "Không phù hợp",
    badgeClass: "bg-pink text-[#b4235a]",
    description: "Nhà tuyển dụng chưa chọn hồ sơ cho ca làm việc này.",
  },
  WITHDRAWN: {
    label: "Đã rút hồ sơ",
    shortLabel: "Đã rút",
    badgeClass: "bg-mist text-ink-soft",
    description: "Bạn đã chủ động rút đơn ứng tuyển.",
  },
  NO_SHOW: {
    label: "Vắng mặt / Không bàn giao",
    shortLabel: "Vắng / Bỏ việc",
    badgeClass: "bg-pink text-[#b4235a]",
    description: "Nhà tuyển dụng ghi nhận vắng mặt tại ca làm việc hoặc không bàn giao dự án đúng hạn.",
  },
}

export const APPLICATION_STATUS_FILTER_OPTIONS: ReadonlyArray<{
  value: "" | ApplicationStatus
  label: string
}> = [
  { value: "", label: "Tất cả trạng thái" },
  { value: "PENDING", label: "Đang chờ duyệt" },
  { value: "OFFERED", label: "Chờ phản hồi lời mời" },
  { value: "CONFIRMED", label: "Đã chốt ca" },
  { value: "COMPLETED", label: "Hoàn thành" },
  { value: "WITHDRAWN", label: "Đã rút hồ sơ" },
  { value: "DECLINED", label: "Đã từ chối lời mời" },
  { value: "OFFER_EXPIRED", label: "Quá hạn lời mời" },
  { value: "CANCELLED_CONFLICT", label: "Hủy do trùng lịch" },
  { value: "REJECTED", label: "Không phù hợp" },
  { value: "NO_SHOW", label: "Vắng mặt / Không bàn giao" },
]

export const AI_SCREENING_STATUS_META: Record<
  AiScreeningTaskStatus,
  { label: string; badgeClass: string }
> = {
  PENDING: { label: "Chờ đối chiếu tiêu chí", badgeClass: "bg-mist text-ink-soft" },
  PROCESSING: { label: "Đang đối chiếu tiêu chí", badgeClass: "bg-sky text-brand" },
  COMPLETED: { label: "Đã đối chiếu tiêu chí", badgeClass: "bg-mint text-[#12793a]" },
  FAILED: { label: "Duyệt hồ sơ thủ công", badgeClass: "bg-butter text-[#8a6a00]" },
  MANUAL_REVIEW: { label: "Cần xem thủ công", badgeClass: "bg-butter text-[#8a6a00]" },
}

export const CRITERIA_MATCH_STATUS_META: Record<
  CriteriaMatchStatus,
  { label: string; badgeClass: string }
> = {
  MATCH: { label: "Đạt tiêu chí", badgeClass: "bg-mint text-[#12793a]" },
  NO_MATCH: { label: "Chưa khớp", badgeClass: "bg-pink text-[#b4235a]" },
  UNKNOWN: { label: "Cần xem thêm", badgeClass: "bg-butter text-[#8a6a00]" },
}

const STATUS_REASON_LABELS: Record<string, string> = {
  JOBSEEKER_APPLIED: "Ứng viên nộp hồ sơ ứng tuyển",
  INITIAL_APPLICATION: "Nộp hồ sơ ứng tuyển ban đầu",
  MANUAL_WITHDRAWAL: "Ứng viên chủ động rút hồ sơ",
  AUTO_COMPLETED_AFTER_72H: "Hệ thống tự động hoàn tất sau 72 giờ kết thúc ca / lịch làm việc",
  CONFLICT_AUTO_RESOLVED: "Tự động đóng do trùng lịch với ca đã chốt",
  AUTO_WITHDRAWN_CONFLICT: "Hệ thống tự động rút đơn do trùng lịch với ca đã chốt",
  AUTO_CANCELLED_CONFLICT: "Hệ thống tự động hủy lời mời do trùng lịch với ca đã chốt",
  RECRUITER_SENT_OFFER: "Nhà tuyển dụng gửi lời mời nhận ca",
  OFFER_SENT: "Nhà tuyển dụng gửi lời mời nhận ca",
  OFFER_CONFIRMED: "Ứng viên xác nhận nhận ca làm việc",
  OFFER_DECLINED: "Ứng viên từ chối lời mời nhận ca",
  OFFER_EXPIRED: "Quá thời hạn phản hồi lời mời nhận ca",
  RECRUITER_REJECTED: "Nhà tuyển dụng từ chối hồ sơ",
  SHIFT_COMPLETED: "Nhà tuyển dụng xác nhận hoàn thành công việc / ca làm việc",
  CANDIDATE_NO_SHOW: "Nhà tuyển dụng ghi nhận vắng mặt hoặc không bàn giao công việc",
}

export function formatStatusReasonVi(reasonCode?: string | null): string | null {
  if (!reasonCode || !reasonCode.trim()) return null
  const key = reasonCode.trim().toUpperCase()
  return STATUS_REASON_LABELS[key] ?? reasonCode.trim()
}

export function formatWorkDateVi(workDate?: string | null): string {
  if (!workDate) return "—"
  const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(workDate.trim())
  if (match) {
    return `${match[3]}/${match[2]}/${match[1]}`
  }
  const parsed = new Date(workDate)
  if (!Number.isNaN(parsed.getTime())) {
    return parsed.toLocaleDateString("vi-VN", {
      day: "2-digit",
      month: "2-digit",
      year: "numeric",
    })
  }
  return workDate
}

export function formatShiftWindowVi(
  workDate?: string | null,
  startTime?: string | null,
  endTime?: string | null,
): string {
  const datePart = formatWorkDateVi(workDate)
  const start = normalizeTimeString(startTime)
  const end = normalizeTimeString(endTime)
  if (start && end) return `${datePart} · ${start} – ${end}${isOvernightShift(start, end) ? ` (${getNextWorkDateShortVi(workDate)}, hôm sau)` : ""}`
  if (start) return `${datePart} · ${start}`
  return datePart
}

export function formatShiftSalaryVi(
  salary?: number | null,
  salaryType?: string | unknown,
  jobTitle?: string,
): string {
  if (salary === null || salary === undefined || Number.isNaN(Number(salary))) {
    return "Thỏa thuận"
  }
  const num = Number(salary)
  const st = String(salaryType ?? "").trim().toUpperCase()
  const title = String(jobTitle ?? "").toUpperCase()

  let unit = " VNĐ/giờ"
  const hasExplicitType =
    st === "HOURLY" ||
    st === "PER_HOUR" ||
    st === "THEO GIỜ" ||
    st === "0" ||
    st === "SHIFT" ||
    st === "1" ||
    st === "DAILY" ||
    st === "2" ||
    st === "MONTHLY" ||
    st === "3" ||
    st === "PROJECT" ||
    st === "4"

  if (hasExplicitType) {
    if (st === "PROJECT" || st === "4") unit = " VNĐ/dự án"
    else if (st === "MONTHLY" || st === "3") unit = " VNĐ/tháng"
    else if (st === "DAILY" || st === "2") unit = " VNĐ/ngày"
    else if (st === "SHIFT" || st === "1") unit = " VNĐ/ca"
    else unit = " VNĐ/giờ"
  } else if (title.includes("DỰ ÁN") || title.includes("FREELANCE") || title.includes("DEADLINE")) {
    unit = " VNĐ/dự án"
  } else if (title.includes("THÁNG") || num >= 2000000) {
    unit = " VNĐ/tháng"
  } else if (title.includes("NGÀY")) {
    unit = " VNĐ/ngày"
  } else if ((num >= 80000 && num <= 500000) || (num >= 60000 && title.includes("CA "))) {
    unit = " VNĐ/ca"
  }

  return `${num.toLocaleString("vi-VN")}${unit}`
}

export function formatOfferRemainingVi(
  offerExpiresAtUtc?: string | null,
  nowMs: number = Date.now(),
): string | null {
  const deadline = parseUtcDate(offerExpiresAtUtc)
  if (!deadline) return null
  const diffMs = deadline.getTime() - nowMs
  if (diffMs <= 0) return "Lời mời đã hết hạn phản hồi"
  const hours = Math.floor(diffMs / 3600000)
  const minutes = Math.floor((diffMs % 3600000) / 60000)
  if (hours > 0) {
    return `Còn ${hours} giờ ${minutes} phút để phản hồi lời mời`
  }
  return minutes > 0 ? `Còn ${minutes} phút để phản hồi lời mời` : "Còn dưới 1 phút để phản hồi lời mời"
}

function normalizeTimeString(raw: unknown): string {
  const text = String(raw ?? "").trim()
  if (!text) return ""
  const parts = text.split(":")
  if (parts.length >= 2) {
    return `${parts[0].padStart(2, "0")}:${parts[1].padStart(2, "0")}`
  }
  return text
}

function normalizeApplicationSummaryDto(raw: any): SeekerApplicationSummaryDto {
  const status = normalizeApplicationStatus(raw.status)
  return {
    id: Number(raw.id),
    jobId: Number(raw.jobId),
    ...normalizeWork(raw),
    jobTimeSlotId: raw.jobTimeSlotId == null ? null : Number(raw.jobTimeSlotId),
    jobTitle: raw.jobTitle ?? "",
    companyName: raw.companyName ?? "",
    workDate: String(raw.workDate ?? ""),
    startTime: normalizeTimeString(raw.startTime),
    endTime: normalizeTimeString(raw.endTime),
    salary: raw.salary === null || raw.salary === undefined ? null : Number(raw.salary),
    status,
    appliedAtUtc: raw.appliedAtUtc ?? "",
    offerExpiresAtUtc: raw.offerExpiresAtUtc ?? null,
    companyLogoUrl: raw.companyLogoUrl ?? raw.companyAvatarUrl ?? null,
    address: raw.address ?? null,
    recruiterContact: canViewRecruiterContact(status) ? raw.recruiterContact ?? null : null,
  }
}

function normalizeStatusHistoryDto(raw: any): ApplicationStatusHistoryDto {
  return {
    id: Number(raw.id),
    oldStatus:
      raw.oldStatus === null || raw.oldStatus === undefined || raw.oldStatus === ""
        ? null
        : normalizeApplicationStatus(raw.oldStatus),
    newStatus: normalizeApplicationStatus(raw.newStatus),
    reasonCode: raw.reasonCode ?? null,
    createdAtUtc: raw.createdAtUtc ?? "",
  }
}

function normalizeCriterionResultDto(raw: any): ApplicationCriterionResultDto {
  return {
    criterionId: Number(raw.criterionId),
    criterionName: raw.criterionName ?? "",
    matchStatus: normalizeCriteriaMatchStatus(raw.matchStatus),
    evaluatedAtUtc: raw.evaluatedAtUtc ?? "",
  }
}

function normalizeApplicationDetailDto(raw: any): ApplicationDetailDto {
  const status = normalizeApplicationStatus(raw.status)
  return {
    id: Number(raw.id),
    jobId: Number(raw.jobId),
    ...normalizeWork(raw),
    jobTimeSlotId: raw.jobTimeSlotId == null ? null : Number(raw.jobTimeSlotId),
    jobTitle: raw.jobTitle ?? "",
    jobDescription: raw.jobDescription ?? "",
    address: raw.address ?? "",
    companyName: raw.companyName ?? "",
    companyLogoUrl: raw.companyLogoUrl ?? null,
    companyWebsiteUrl: raw.companyWebsiteUrl ?? null,
    recruiterContact: canViewRecruiterContact(status) ? raw.recruiterContact ?? null : null,
    workDate: String(raw.workDate ?? ""),
    startTime: normalizeTimeString(raw.startTime),
    endTime: normalizeTimeString(raw.endTime),
    salary: raw.salary === null || raw.salary === undefined ? null : Number(raw.salary),
    coverNote: raw.coverNote ?? null,
    status,
    appliedAtUtc: raw.appliedAtUtc ?? "",
    updatedAtUtc: raw.updatedAtUtc ?? "",
    offeredAtUtc: raw.offeredAtUtc ?? null,
    offerExpiresAtUtc: raw.offerExpiresAtUtc ?? null,
    respondedAtUtc: raw.respondedAtUtc ?? null,
    confirmedAtUtc: raw.confirmedAtUtc ?? null,
    completedAtUtc: raw.completedAtUtc ?? null,
    hasCvSnapshot: Boolean(raw.hasCvSnapshot),
    aiScreeningStatus: normalizeAiScreeningStatus(raw.aiScreeningStatus),
    statusHistory: Array.isArray(raw.statusHistory)
      ? raw.statusHistory.map(normalizeStatusHistoryDto)
      : [],
    criteriaResults: Array.isArray(raw.criteriaResults)
      ? raw.criteriaResults.map(normalizeCriterionResultDto)
      : [],
  }
}

const APPLICATION_ERROR_MESSAGES: Record<number, string> = {
  2001: "Không tìm thấy hồ sơ ứng viên của bạn.",
  2031: "Bạn chưa có CV trong hồ sơ. Vui lòng tải CV lên trước hoặc bỏ chọn đính kèm CV.",
  2032: "Tệp CV hiện tại cần được tải lại lên hệ thống lưu trữ bảo mật trước khi sử dụng.",
  3001: "Không tìm thấy đơn ứng tuyển hoặc lời mời nhận ca này.",
  3002: "Trạng thái hiện tại của đơn ứng tuyển không cho phép thực hiện thao tác này.",
  3003: "Không thể gửi hoặc phản hồi lời mời vì ca làm việc đã bắt đầu hoặc đã qua.",
  3004: "Ca làm việc này đã đủ số lượng người xác nhận.",
  3017: "Tham số phân trang lịch sử ứng tuyển không hợp lệ.",
  3018: "Bộ lọc trạng thái đơn ứng tuyển không hợp lệ.",
  3019: "Đơn ứng tuyển này không có bản lưu CV đính kèm.",
  3020: "Bạn đã ứng tuyển vào ca làm việc này rồi.",
  3021: "Ca làm việc đã bắt đầu hoặc không còn khả dụng để ứng tuyển.",
  3022: "Ca làm việc này bị trùng giờ với một ca làm việc khác bạn đã chốt.",
  3023: "Vui lòng chọn một ca làm việc hợp lệ.",
  3024: "Lời nhắn gửi nhà tuyển dụng không được vượt quá 1000 ký tự.",
  3025: "Dữ liệu đơn ứng tuyển vừa thay đổi, vui lòng tải lại trước khi thử lại.",
  3026: "Tham số phân trang danh sách lời mời không hợp lệ.",
  3027: "Bộ lọc trạng thái lời mời không hợp lệ.",
  3028: "Thông tin thời hạn lời mời không hợp lệ. Vui lòng tải lại dữ liệu.",
  3029: "Lời mời nhận ca đã hết thời hạn phản hồi.",
  3030: "Danh sách đơn trùng lịch vừa thay đổi. Hệ thống đã tải lại tác động mới nhất, vui lòng kiểm tra lại trước khi xác nhận.",
  3031: "Cần kiểm tra tác động trùng lịch trước khi xác nhận lời mời.",
  3038: "Không tìm thấy cặp ca.",
  3039: "Hai ca này không ghép được với nhau.",
  3040: "Ca này đã được ghép với một ca khác.",
  4001: "Không tìm thấy tin tuyển dụng này.",
  4003: "Ca làm việc được chọn không thuộc tin tuyển dụng này.",
  9001: "Hệ thống lưu trữ tài liệu bảo mật tạm thời chưa sẵn sàng.",
}

export function getApplicationErrorMessage(error: unknown): string {
  if (axios.isAxiosError(error)) {
    const data = error.response?.data as any
    const code = Number(data?.code ?? data?.Code)
    if (!Number.isNaN(code) && code in APPLICATION_ERROR_MESSAGES) {
      return APPLICATION_ERROR_MESSAGES[code]
    }
  }
  return getErrorMessage(error)
}

export function isCvNotFoundError(error: unknown): boolean {
  if (!axios.isAxiosError(error)) return false
  if (error.response?.status === 404) return true
  const data = error.response?.data as any
  const code = Number(data?.code ?? data?.Code)
  return code === 2031
}

export function isJobNotFoundError(error: unknown): boolean {
  if (!axios.isAxiosError(error)) return false
  if (error.response?.status === 404) return true
  const data = error.response?.data as any
  const code = Number(data?.code ?? data?.Code)
  return code === 4001
}

function normalizeJobShiftOptionDto(raw: any): JobShiftOptionDto {
  return {
    id: Number(raw.id),
    workDate: String(raw.workDate ?? ""),
    startTime: normalizeTimeString(raw.startTime),
    endTime: normalizeTimeString(raw.endTime),
    vacancies: Number(raw.vacancies ?? 1),
    remainingVacancies: Number(raw.remainingVacancies ?? raw.vacancies ?? 1),
  }
}

function normalizePublicJobDetailDto(raw: any, fallbackJobId: number): PublicJobDetailDto {
  const recruiterRaw = raw?.recruiter ?? {}
  const rawSalary = raw?.salaryPerHour ?? raw?.salary
  const shifts = Array.isArray(raw?.shifts)
    ? raw.shifts.map(normalizeJobShiftOptionDto).filter((s: JobShiftOptionDto) => s.id > 0)
    : []
  const candidateCriteria = Array.isArray(raw?.candidateCriteria ?? raw?.criteria)
    ? (raw.candidateCriteria ?? raw.criteria).map((c: any) => ({
        id: Number(c.id ?? 0),
        criterionName: String(c.criterionName ?? ""),
        criterionValue: String(c.criterionValue ?? ""),
        isRequired: Boolean(c.isRequired),
      }))
    : []

  return {
    ...normalizeWork(raw),
    recurringShifts: raw.recurringShifts ?? [], remainingVacancies: raw.remainingVacancies ?? 0, vacancies: raw.vacancies,
    id: Number(raw?.id ?? fallbackJobId),
    title: String(raw?.title ?? ""),
    coverImageUrl:
      typeof (raw?.coverImageUrl ?? raw?.CoverImageUrl) === "string" &&
      String(raw?.coverImageUrl ?? raw?.CoverImageUrl).trim() !== ""
        ? String(raw?.coverImageUrl ?? raw?.CoverImageUrl).trim()
        : null,
    description: String(raw?.description ?? ""),
    requirements:
      raw?.requirements === null || raw?.requirements === undefined
        ? null
        : String(raw.requirements),
    urgent: Boolean(raw?.urgent),
    address: String(raw?.address ?? ""),
    latitude:
      raw?.latitude === null || raw?.latitude === undefined ? null : Number(raw.latitude),
    longitude:
      raw?.longitude === null || raw?.longitude === undefined ? null : Number(raw.longitude),
    salaryPerHour:
      rawSalary === null || rawSalary === undefined || Number.isNaN(Number(rawSalary))
        ? null
        : Number(rawSalary),
    createdAtUtc: String(raw?.createdAtUtc ?? ""),
    expiredAtUtc: raw?.expiredAtUtc ?? null,
    categoryId: Number(raw?.categoryId ?? 0),
    categoryName: String(raw?.categoryName ?? ""),
    recruiter: {
      id: String(recruiterRaw.id ?? recruiterRaw.recruiterId ?? raw?.recruiterId ?? ""),
      companyName: String(recruiterRaw.companyName ?? raw?.companyName ?? ""),
      companyAddress: recruiterRaw.companyAddress ?? null,
      avatarUrl: recruiterRaw.avatarUrl ?? recruiterRaw.logoUrl ?? null,
      isVerified: Boolean(recruiterRaw.isVerified ?? raw?.recruiterIsVerified ?? raw?.isVerified),
    },
    shifts,
    candidateCriteria,
    isSaved: Boolean(raw?.isSaved),
    hasApplied: Boolean(raw?.hasApplied),
  }
}

export const applicationsApi = {
  /**
   * 09.01 — Xem lịch sử ứng tuyển của chính mình có lọc theo trạng thái và phân trang (UC-28, UC-40)
   */
  async getMyApplications(params?: GetMyApplicationsParams): Promise<PaginatedApplicationsDto> {
    const page = await applicationsApi.getSeekerApplications(params)
    return { ...page, items: page.items.map(item => ({ ...item, jobTimeSlotId: item.jobTimeSlotId ?? 0 })) }
  },

  async getSeekerApplications(params?: GetMyApplicationsParams, signal?: AbortSignal): Promise<SeekerPaginatedApplicationsDto> {
    const queryParams: Record<string, string | number> = {}
    if (params?.pageNumber !== undefined) queryParams.pageNumber = params.pageNumber
    if (params?.pageSize !== undefined) queryParams.pageSize = params.pageSize
    if (params?.jobId !== undefined) queryParams.jobId = params.jobId
    const statusParam = mapApplicationStatusToQueryParam(params?.status)
    if (statusParam) queryParams.status = statusParam

    const { data } = await apiClient.get<any>("/applications/my-applications", {
      params: queryParams,
      signal,
    })

    if (!data || !Array.isArray(data.items)) {
      throw new Error("Không thể xác nhận danh sách đơn ứng tuyển. Vui lòng tải lại.")
    }
    const items = data.items.map(normalizeApplicationSummaryDto)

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

  /** Load the complete owned history for one posting, including withdrawn targets. */
  async getApplicationsForJob(jobId: number, signal?: AbortSignal): Promise<SeekerApplicationSummaryDto[]> {
    if (!Number.isSafeInteger(jobId) || jobId <= 0) throw new Error("Tin tuyển dụng không hợp lệ.")
    return applicationsApi.getAllSeekerApplications({ jobId }, signal)
  },

  async getAllSeekerApplications(
    filters: Pick<GetMyApplicationsParams, "jobId" | "status">,
    signal?: AbortSignal,
  ): Promise<SeekerApplicationSummaryDto[]> {
    const items = new Map<number, SeekerApplicationSummaryDto>()
    const { jobId } = filters
    let pageNumber = 1
    while (true) {
      signal?.throwIfAborted()
      const page = await applicationsApi.getSeekerApplications({ ...filters, pageNumber, pageSize: 50 }, signal)
      signal?.throwIfAborted()
      if (page.pageNumber !== pageNumber || !Number.isSafeInteger(page.totalCount) || page.totalCount < 0 ||
          !Number.isSafeInteger(page.totalPages) || page.totalPages < 0 ||
          page.items.some(item => (jobId !== undefined && item.jobId !== jobId) || !Number.isSafeInteger(item.id) || item.id <= 0)) {
        throw new Error("Dữ liệu ứng tuyển chưa đầy đủ. Vui lòng tải lại.")
      }
      const previousSize = items.size
      for (const item of page.items) items.set(item.id, item)
      if (!page.hasNextPage) {
        if (items.size < page.totalCount) throw new Error("Chưa tải đủ đơn ứng tuyển. Vui lòng thử lại.")
        return [...items.values()]
      }
      if (items.size === previousSize || pageNumber * 50 > Number.MAX_SAFE_INTEGER ||
          page.totalPages > 0 && pageNumber >= page.totalPages) {
        throw new Error("Không thể tải tiếp danh sách đơn ứng tuyển. Vui lòng thử lại.")
      }
      pageNumber++
    }
  },

  /**
   * 09.02 — Xem chi tiết đơn ứng tuyển của chính mình theo ca làm việc (UC-28, UC-40)
   */
  async getApplicationDetail(id: number): Promise<ApplicationDetailDto> {
    const { data } = await apiClient.get<any>(`/applications/${id}`)
    return normalizeApplicationDetailDto(data)
  },

  /**
   * 09.02 — Lấy đường dẫn Signed URL có thời hạn để Xem hoặc Tải xuống CV Snapshot đã nộp cùng đơn (UC-28, BR-34)
   */
  async getApplicationCvAccess(
    id: number,
    download: boolean = false,
  ): Promise<ApplicationCvAccessDto> {
    const { data } = await apiClient.get<ApplicationCvAccessDto>(`/applications/${id}/cv/access`, {
      params: { download },
    })
    return {
      accessUrl: data.accessUrl,
      expiresAtUtc: data.expiresAtUtc,
    }
  },

  /**
   * 09.03 & 09.06 — Nộp đơn ứng tuyển cho một ca cụ thể với tùy chọn đính kèm CV hiện tại (UC-21, UC-40, BR-24, BR-34)
   */
  async applyForShift(payload: ApplyForShiftPayload): Promise<number> {
    const trimmedNote = payload.coverNote?.trim() ?? null
    const { data } = await apiClient.post<any>("/applications", {
      jobTimeSlotId: payload.jobTimeSlotId,
      jobId: payload.jobId, jobRecurringShiftId: payload.jobRecurringShiftId,
      coverNote: trimmedNote ? trimmedNote : null,
      attachCurrentCv: Boolean(payload.attachCurrentCv),
      // Chỉ gửi khi sinh viên đã đồng ý; vắng trường này máy chủ hiểu là không đồng ý.
      ...(payload.aiScreeningConsent === true ? { aiScreeningConsent: true } : {}),
    })
    if (typeof data === "number") return data
    if (typeof data === "string" && /^\d+$/.test(data.trim())) return Number(data.trim())
    if (data && typeof data === "object" && "id" in data) return Number(data.id)
    return Number(data)
  },

  /**
   * 09.04 & 09.05 — Rút đơn ứng tuyển khi đang ở trạng thái PENDING (UC-41, BR-18)
   */
  async withdrawApplication(id: number): Promise<void> {
    await apiClient.post(`/applications/${id}/withdraw`)
  },

  /**
   * Lấy chi tiết tin tuyển dụng và danh sách ca làm việc từ GET /api/jobs/{id} (phục vụ 09.03 & 09.06)
   */
  async getPublicJobDetail(jobId: number): Promise<PublicJobDetailDto> {
    const data = await jobsApi.getJobDetail(jobId)
    return normalizePublicJobDetailDto(data, jobId)
  },

  /**
   * Lấy danh sách ca làm việc khả dụng của một tin tuyển dụng từ GET /api/jobs/{id} (phục vụ 09.03 & 09.06)
   */
  async getJobShifts(jobId: number): Promise<JobShiftOptionDto[]> {
    const detail = await this.getPublicJobDetail(jobId)
    return detail.shifts
  },
}
