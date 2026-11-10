import { apiClient } from "./client"
import { normalizeProfileWorkExperience, type ProfileWorkExperienceDto } from "./workExperiences"
import type { PaginatedResult } from "./savedJobs"

export interface RecruiterProfileDto {
  id: string
  companyName: string
  companyAddress?: string | null
  description?: string | null
  logoUrl?: string | null
  websiteUrl?: string | null
  isVerified: boolean
  citizenIdMasked?: string | null
  verifiedFullName?: string | null
  cccdExpiryDate?: string | null
  faceMatchScore?: number | null
  verifiedAtUtc?: string | null
  privacyConsentAtUtc?: string | null
}

export interface UpdateRecruiterProfilePayload {
  companyName: string
  companyAddress?: string | null
  description?: string | null
  websiteUrl?: string | null
  logoUrl?: string | null
}

export interface VerifyRecruiterEkycPayload {
  cardImage: File
  selfieImage: File
  agreePrivacyPolicy: boolean
  declaredIdNumber?: string
  declaredFullName?: string
  declaredDateOfBirth?: string
  declaredGender?: string
  declaredExpiryDate?: string
}

export interface RecruiterEkycVerificationResultDto {
  isVerified: boolean
  message: string
  citizenIdMasked?: string | null
  verifiedFullName?: string | null
  cccdExpiryDate?: string | null
  faceMatchScore?: number | null
  verifiedAtUtc?: string | null
  privacyConsentAtUtc?: string | null
}

// --- Job Posting Types ---

export type SalaryType = "HOURLY" | "SHIFT" | "DAILY" | "MONTHLY"

export interface CreateJobShiftPayload {
  workDate: string // YYYY-MM-DD
  startTime: string // HH:mm:ss or HH:mm
  endTime: string // HH:mm:ss or HH:mm
  vacancies: number
}

export interface CreateJobCriterionPayload {
  criterionName: string
  criterionValue: string
  isRequired: boolean
}

export interface CreateJobSkillPayload {
  skillId: number
  minimumLevel?: number | string | null
}

export interface CreateJobPayload {
  categoryId: number
  title: string
  description: string
  requirements?: string | null
  urgent: boolean
  address: string
  latitude?: number | null
  longitude?: number | null
  salary?: number | null
  salaryType?: SalaryType
  expiredAtUtc?: string | null
  publishNow: boolean
  shifts: CreateJobShiftPayload[]
  requiredSkills?: CreateJobSkillPayload[]
  candidateCriteria: CreateJobCriterionPayload[]
}

export interface UpdateJobShiftPayload {
  id?: number
  workDate: string
  startTime: string
  endTime: string
  vacancies: number
}

export interface UpdateJobCriterionPayload {
  id?: number
  criterionName: string
  criterionValue: string
  isRequired: boolean
}

export interface UpdateJobPayload {
  categoryId: number
  title: string
  description: string
  requirements?: string | null
  urgent: boolean
  address: string
  latitude?: number | null
  longitude?: number | null
  salary?: number | null
  salaryType?: SalaryType
  expiredAtUtc?: string | null
  publishNow: boolean
  shifts: UpdateJobShiftPayload[]
  requiredSkills?: CreateJobSkillPayload[]
  candidateCriteria: UpdateJobCriterionPayload[]
}

export interface RecruiterJobSummaryDto {
  id: number
  categoryId: number
  categoryName: string
  title: string
  urgent: boolean
  address: string
  salary?: number | null
  salaryType?: SalaryType | string
  status: "Draft" | "Open" | "Closed" | "Expired" | number | string
  isHidden: boolean
  aiModerationStatus: number | string
  managerModerationStatus: number | string
  createdAtUtc: string
  expiredAtUtc?: string | null
  totalShifts: number
  totalVacancies: number
  totalApplications: number
}

export interface RecruiterJobShiftDetailDto {
  id: number
  workDate: string
  startTime: string
  endTime: string
  vacancies: number
  totalApplications: number
  confirmedCount: number
  activeOfferedCount: number
  hasApplications: boolean
}

export interface JobRequiredSkillDetailDto {
  skillId: number
  skillName: string
  minimumLevel?: number | string | null
}

export interface JobCandidateCriterionDetailDto {
  id: number
  criterionName: string
  criterionValue: string
  isRequired: boolean
}

export interface RecruiterJobDetailDto {
  id: number
  recruiterId: string
  categoryId: number
  categoryName: string
  title: string
  description: string
  requirements?: string | null
  urgent: boolean
  address: string
  latitude: number
  longitude: number
  salary?: number | null
  salaryType?: SalaryType | string
  status: "Draft" | "Open" | "Closed" | "Expired" | number | string
  isHidden: boolean
  aiModerationStatus: number | string
  aiConfidenceScore?: number | null
  managerModerationStatus: number | string
  createdAtUtc: string
  expiredAtUtc?: string | null
  shifts: RecruiterJobShiftDetailDto[]
  requiredSkills: JobRequiredSkillDetailDto[]
  candidateCriteria: JobCandidateCriterionDetailDto[]
}

export interface CreateJobPostingResultDto {
  jobId: number
  status: string | number
  aiModerationStatus: string | number
  managerModerationStatus: string | number
  quotaConsumed: boolean
  message?: string
}

export interface JobVisibilityResultDto {
  jobId: number
  isHidden: boolean
  updatedAtUtc: string
}

export interface CloseJobPostingResultDto {
  jobId: number
  status: "Closed" | string
  message: string
}

export interface GetRecruiterJobsQueryParams {
  keyword?: string
  status?: string | number
  isHidden?: boolean
  aiModerationStatus?: string | number
  pageNumber?: number
  pageSize?: number
}

// --- Module 10 Part 2: AI Criteria Management Types (Task 10.03) ---

export interface JobCriterionStatsItemDto {
  id: number
  criterionName: string
  criterionValue: string
  isRequired: boolean
  matchedCount: number
  noMatchCount: number
  unknownCount: number
}

export interface JobCriteriaManagementDto {
  jobId: number
  jobStatus: string | number
  totalApplicationsCount: number
  isLocked: boolean
  lockReason?: string | null
  aiModerationStatus: string | number
  managerModerationStatus: string | number
  criteria: JobCriterionStatsItemDto[]
}

export interface JobCriterionInputDto {
  id?: number | null
  criterionName: string
  criterionValue: string
  isRequired: boolean
}

// --- Candidate Recruitment Workspace Types (Module 10 Part 1 & Part 2) ---

export interface GetJobCandidatesQueryParams {
  jobTimeSlotId?: number
  status?: string | number
  keyword?: string
  matchedCriterionIds?: number[]
  matchMode?: "AND" | "OR"
  aiScreeningStatus?: string | number
  onlyRequiredCriteriaMatched?: boolean
  pageNumber?: number
  pageSize?: number
}

export interface CandidateCriterionBadgeDto {
  criterionId: number
  criterionName: string
  isRequired: boolean
  matchStatus: "MATCH" | "NO_MATCH" | "UNKNOWN" | "UNPROCESSED" | number | string
}

export interface JobCandidateItemDto {
  applicationId: number
  jobId: number
  jobTimeSlotId: number
  workDate: string
  startTime: string
  endTime: string
  // Thống kê sức chứa ca làm
  shiftVacancies: number
  shiftConfirmedCount: number
  shiftActiveOfferedCount: number
  // Thông tin ứng viên
  jobSeekerId: string
  fullName: string
  email?: string | null
  phoneNumber?: string | null
  avatarUrl?: string | null
  skills: string[]
  // Lịch sử làm việc và uy tín
  averageRating?: number | null
  totalReviewsCount: number
  completedShiftsCount: number
  noShowCount: number
  // Trạng thái đơn ứng tuyển và thời hạn Offer
  status:
    | "Pending"
    | "Offered"
    | "Confirmed"
    | "Completed"
    | "Rejected"
    | "NoShow"
    | "Withdrawn"
    | "CancelledConflict"
    | "OfferExpired"
    | "Declined"
    | number
    | string
  statusReason?: string | null
  hasCvSnapshot: boolean
  appliedAtUtc: string
  offeredAtUtc?: string | null
  offerExpiresAtUtc?: string | null
  confirmedAtUtc?: string | null
  completedAtUtc?: string | null
  // AI Screening
  aiScreeningStatus: "PENDING" | "COMPLETED" | "FAILED" | "NOT_REQUIRED" | number | string
  matchedCriteriaCount: number
  totalCriteriaCount: number
  criteriaResults: CandidateCriterionBadgeDto[]
  hasReview: boolean
}

export interface CandidateSkillItemDto {
  skillId: number
  skillName: string
  proficiencyLevel?: number | string | null
}

export interface CandidatePortfolioItemDto {
  id: number
  mediaType?: number | string
  mediaUrl: string
  caption?: string | null
  title?: string | null
  displayOrder?: number
}

export interface CandidateCriterionEvaluationDto {
  criterionId: number
  criterionName: string
  criterionValue?: string
  isRequired: boolean
  matchStatus?: "MATCH" | "NO_MATCH" | "UNKNOWN" | number | string | null
  aiReason?: string | null
  evaluatedAtUtc?: string | null
  // Legacy fallback fields
  status?: string
  reason?: string | null
}

export interface RecruiterApplicationStatusHistoryDto {
  id: number
  oldStatus?: string | null
  newStatus: string
  reasonCode?: string | null
  details?: string | null
  createdAtUtc: string
  actorUserId?: string | null
}

export interface CandidateApplicationReviewDto {
  reviewId: number
  rating: number
  comment?: string | null
  createdAtUtc: string
}

export interface CandidateHistoricalReviewDto {
  reviewId: number
  rating: number
  comment?: string | null
  createdAtUtc: string
  jobId: number
  jobTitle: string
  companyName: string
  companyLogoUrl?: string | null
  isCompanyVerified: boolean
  isCurrentRecruiter: boolean
}

// --- Recruiter Dashboard DTOs ---
export interface RecruiterDashboardQuotaDto {
  normalPostsRemaining: number
  urgentPostsRemaining: number
}

export interface RecruiterDashboardPendingCandidateDto {
  applicationId: number
  jobId: number
  jobTitle: string
  jobSeekerId: string
  fullName: string
  avatarUrl?: string | null
  appliedAtUtc: string
  aiScreeningStatus?: string | null
  matchedCriteriaCount: number
  totalCriteriaCount: number
}

export interface RecruiterDashboardRecentJobDto {
  id: number
  title: string
  status: number
  statusName: string
  createdAtUtc: string
  totalApplications: number
  shiftsCount: number
}

export interface RecruiterDashboardTrendDto {
  date: string
  dayLabel: string
  count: number
}

export interface RecruiterDashboardDto {
  openJobsCount: number
  totalJobsCount: number
  pendingApplicationsCount: number
  offeredApplicationsCount: number
  confirmedApplicationsCount: number
  completedApplicationsCount: number
  rejectedApplicationsCount: number
  totalApplicationsCount: number
  quota: RecruiterDashboardQuotaDto
  recentPendingCandidates: RecruiterDashboardPendingCandidateDto[]
  recentJobs: RecruiterDashboardRecentJobDto[]
  weeklyTrends: RecruiterDashboardTrendDto[]
}

export interface GeocodeResultDto {
  latitude: number
  longitude: number
  inputAddress: string
  formattedAddress?: string | null
  oldFormattedAddress?: string | null
}

export interface CandidateHistoricalReviewsResponseDto {
  averageRating?: number | null
  totalReviewsCount: number
  reviews: CandidateHistoricalReviewDto[]
}

export interface RecruiterCandidateDetailDto {
  workExperiences: ProfileWorkExperienceDto[]
  applicationId: number
  jobId: number
  jobTitle: string
  jobTimeSlotId: number
  workDate: string
  startTime: string
  endTime: string
  shiftVacancies: number
  shiftConfirmedCount: number
  shiftActiveOfferedCount: number
  status: number | string
  statusReason?: string | null
  coverLetter?: string | null
  cvSnapshotUrl?: string | null
  appliedAtUtc: string
  offeredAtUtc?: string | null
  offerExpiresAtUtc?: string | null
  respondedAtUtc?: string | null
  confirmedAtUtc?: string | null
  completedAtUtc?: string | null
  // Thông tin ứng viên
  jobSeekerId: string
  fullName: string
  email?: string | null
  phoneNumber?: string | null
  gender?: number | string | null
  dateOfBirth?: string | null
  avatarUrl?: string | null
  address?: string | null
  selfIntroduction?: string | null
  profileVisibility?: number | string
  // Uy tín và thống kê
  averageRating?: number | null
  totalReviewsCount: number
  completedShiftsCount: number
  noShowCount: number
  // Kỹ năng, Portfolio, AI, Lịch sử, Review
  skills: Array<CandidateSkillItemDto | string>
  portfolioMedia: CandidatePortfolioItemDto[]
  aiScreeningStatus: string | number
  criteriaEvaluations: CandidateCriterionEvaluationDto[]
  statusHistory: RecruiterApplicationStatusHistoryDto[]
  review?: CandidateApplicationReviewDto | null
}

export interface CandidateDecisionResultDto {
  applicationId: number
  jobId: number
  jobTimeSlotId: number
  jobSeekerId: string
  previousStatus: string | number
  currentStatus: string | number
  statusReason?: string | null
  offeredAtUtc?: string | null
  offerExpiresAtUtc?: string | null
  completedAtUtc?: string | null
  updatedAtUtc: string
  shiftVacancies: number
  shiftConfirmedCount: number
  shiftActiveOfferedCount: number
  shiftAvailableVacancies: number
  message?: string
}

export interface SubmitCandidateReviewPayload {
  rating: number // 1..5
  comment?: string | null
}

export interface ReviewResultDto {
  reviewId: number
  applicationId?: number
  jobId?: number
  reviewerUserId?: string
  targetUserId?: string
  reviewType?: string
  rating: number
  comment?: string | null
  createdAtUtc: string
}

export interface CreateReportDto {
  targetType: "JOB" | "APPLICATION" | "USER" | "REVIEW" | "POST" | "COMMENT" | number
  targetId: string
  reason: string
}

export interface CreateReportResultDto {
  id: number
}

// --- Enum Normalizers & Badge Helpers (BE C# Integer <-> String) ---

export type NormalizedJobStatus = "Draft" | "Open" | "Closed" | "Expired"

export function normalizeJobStatus(status: unknown): NormalizedJobStatus {
  if (status === 0 || status === "0") return "Draft"
  if (status === 1 || status === "1") return "Open"
  if (status === 2 || status === "2") return "Closed"
  if (status === 3 || status === "3") return "Expired"
  const upper = String(status ?? "").toUpperCase()
  if (upper === "DRAFT") return "Draft"
  if (upper === "OPEN") return "Open"
  if (upper === "CLOSED") return "Closed"
  if (upper === "EXPIRED") return "Expired"
  return "Draft"
}

export function getJobStatusBadge(status: unknown): [string, string] {
  const norm = normalizeJobStatus(status)
  switch (norm) {
    case "Open":
      return ["Đang tuyển", "bg-mint text-[#12793a]"]
    case "Draft":
      return ["Bản nháp", "bg-mist text-ink-soft"]
    case "Closed":
      return ["Đã đóng", "bg-pink text-[#b4235a]"]
    case "Expired":
      return ["Hết hạn", "bg-mist text-ink-soft"]
  }
}

export function getAiModerationBadge(status: unknown): [string, string] {
  const upper = String(status ?? "").toUpperCase()
  if (status === 0 || status === "0" || upper === "PENDING") {
    return ["AI: Đang quét", "bg-butter text-[#8a6a00]"]
  }
  if (status === 1 || status === "1" || upper === "PASSED" || upper === "APPROVED") {
    return ["AI: Hợp lệ", "bg-mint text-[#12793a]"]
  }
  if (status === 2 || status === "2" || upper === "FLAGGED") {
    return ["AI: Gắn cờ", "bg-pink text-[#b4235a]"]
  }
  if (status === 3 || status === "3" || upper === "REJECTED") {
    return ["AI: Từ chối", "bg-danger text-white"]
  }
  return ["AI: Hợp lệ", "bg-mint text-[#12793a]"]
}

export function getManagerModerationBadge(status: unknown): [string, string] {
  const upper = String(status ?? "").toUpperCase()
  if (status === 0 || status === "0" || upper === "NOT_REQUIRED") {
    return ["Tự động duyệt", "bg-sky text-brand"]
  }
  if (status === 1 || status === "1" || upper === "PENDING") {
    return ["Chờ Quản trị duyệt", "bg-butter text-[#8a6a00]"]
  }
  if (status === 2 || status === "2" || upper === "APPROVED") {
    return ["Quản trị đã duyệt", "bg-mint text-[#12793a]"]
  }
  if (status === 3 || status === "3" || upper === "REJECTED") {
    return ["Quản trị từ chối", "bg-pink text-[#b4235a]"]
  }
  if (status === 4 || status === "4" || upper === "CHANGES_REQUESTED") {
    return ["Cần chỉnh sửa", "bg-amber-100 text-amber-900 border border-amber-300 font-bold"]
  }
  return ["Tự động duyệt", "bg-sky text-brand"]
}

export type NormalizedApplicationStatus =
  | "Pending"
  | "Offered"
  | "Confirmed"
  | "Completed"
  | "Rejected"
  | "NoShow"
  | "Withdrawn"
  | "CancelledConflict"
  | "OfferExpired"
  | "Declined"

export function normalizeApplicationStatus(status: unknown): NormalizedApplicationStatus {
  if (status === 0 || status === "0") return "Pending"
  if (status === 1 || status === "1") return "Offered"
  if (status === 2 || status === "2") return "Confirmed"
  if (status === 3 || status === "3") return "Declined"
  if (status === 4 || status === "4") return "OfferExpired"
  if (status === 5 || status === "5") return "CancelledConflict"
  if (status === 6 || status === "6") return "Rejected"
  if (status === 7 || status === "7") return "Withdrawn"
  if (status === 8 || status === "8") return "Completed"
  if (status === 9 || status === "9") return "NoShow"
  const upper = String(status ?? "").toUpperCase()
  if (upper === "PENDING") return "Pending"
  if (upper === "OFFERED") return "Offered"
  if (upper === "CONFIRMED") return "Confirmed"
  if (upper === "DECLINED") return "Declined"
  if (upper === "OFFEREXPIRED" || upper === "OFFER_EXPIRED") return "OfferExpired"
  if (upper === "CANCELLEDCONFLICT" || upper === "CANCELLED_CONFLICT") return "CancelledConflict"
  if (upper === "REJECTED") return "Rejected"
  if (upper === "WITHDRAWN") return "Withdrawn"
  if (upper === "COMPLETED") return "Completed"
  if (upper === "NOSHOW" || upper === "NO_SHOW") return "NoShow"
  return "Pending"
}

export function getApplicationStatusBadge(status: unknown): [string, string] {
  const norm = normalizeApplicationStatus(status)
  switch (norm) {
    case "Pending":
      return ["Chờ duyệt", "bg-sky text-brand"]
    case "Offered":
      return ["Đã gửi lời mời", "bg-butter text-[#8a6a00]"]
    case "Confirmed":
      return ["Đã chốt ca", "bg-mint text-[#12793a]"]
    case "Completed":
      return ["Hoàn thành", "bg-lilac text-[#5b34c9]"]
    case "Rejected":
      return ["Đã từ chối", "bg-pink text-[#b4235a]"]
    case "NoShow":
      return ["Vắng mặt (No-Show)", "bg-pink text-[#b4235a]"]
    case "Withdrawn":
      return ["Đã rút đơn", "bg-mist text-ink-soft"]
    case "CancelledConflict":
      return ["Hủy do trùng ca", "bg-mist text-ink-soft"]
    case "OfferExpired":
      return ["Hết hạn lời mời", "bg-mist text-ink-soft"]
    case "Declined":
      return ["Từ chối lời mời", "bg-pink text-[#b4235a]"]
  }
}

export function normalizeCriterionMatchStatus(status: unknown): "MATCH" | "NO_MATCH" | "UNKNOWN" {
  if (status === 0 || status === "0") return "MATCH"
  if (status === 1 || status === "1") return "NO_MATCH"
  if (status === 2 || status === "2") return "UNKNOWN"
  const upper = String(status ?? "").toUpperCase()
  if (upper === "MATCH") return "MATCH"
  if (upper === "NO_MATCH" || upper === "NOMATCH") return "NO_MATCH"
  return "UNKNOWN"
}

export function getProficiencyLabel(level: unknown): string {
  if (level === 2 || level === "2" || String(level ?? "").toUpperCase() === "ADVANCED") {
    return "Nâng cao"
  }
  if (level === 1 || level === "1" || String(level ?? "").toUpperCase() === "INTERMEDIATE") {
    return "Trung cấp"
  }
  return "Cơ bản"
}

const REPORT_TARGET_TYPE_MAP: Record<string, number> = {
  USER: 0,
  JOB: 1,
  APPLICATION: 2,
  REVIEW: 3,
  POST: 4,
  COMMENT: 5,
}

export const recruitersApi = {
  // --- Recruiter Dashboard ---
  async getDashboard(): Promise<RecruiterDashboardDto> {
    const { data } = await apiClient.get<RecruiterDashboardDto>("/dashboards/recruiter")
    return data
  },

  // --- Location Geocoding ---
  async geocodeAddress(address: string): Promise<GeocodeResultDto> {
    const { data } = await apiClient.post<GeocodeResultDto>("/locations/geocode", { address })
    return data
  },

  // --- Profile & eKYC ---
  async getMyProfile(): Promise<RecruiterProfileDto> {
    const { data } = await apiClient.get<RecruiterProfileDto>("/recruiters/me/profile")
    return data
  },

  async updateMyProfile(payload: UpdateRecruiterProfilePayload): Promise<RecruiterProfileDto> {
    const { data } = await apiClient.put<RecruiterProfileDto>("/recruiters/me/profile", payload)
    return data
  },

  async verifyEkyc(payload: VerifyRecruiterEkycPayload): Promise<RecruiterEkycVerificationResultDto> {
    const formData = new FormData()
    formData.append("cardImage", payload.cardImage)
    formData.append("selfieImage", payload.selfieImage)
    formData.append("agreePrivacyPolicy", String(payload.agreePrivacyPolicy))

    if (payload.declaredIdNumber?.trim()) {
      formData.append("declaredIdNumber", payload.declaredIdNumber.trim())
    }
    if (payload.declaredFullName?.trim()) {
      formData.append("declaredFullName", payload.declaredFullName.trim())
    }
    if (payload.declaredDateOfBirth?.trim()) {
      formData.append("declaredDateOfBirth", payload.declaredDateOfBirth.trim())
    }
    if (payload.declaredGender?.trim()) {
      formData.append("declaredGender", payload.declaredGender.trim())
    }
    if (payload.declaredExpiryDate?.trim()) {
      formData.append("declaredExpiryDate", payload.declaredExpiryDate.trim())
    }

    const { data } = await apiClient.post<RecruiterEkycVerificationResultDto>("/recruiters/me/ekyc", formData, {
      headers: {
        "Content-Type": "multipart/form-data",
      },
      timeout: 65000,
    })
    return data
  },

  // --- Job Postings Management ---
  async getMyJobs(params?: GetRecruiterJobsQueryParams): Promise<PaginatedResult<RecruiterJobSummaryDto>> {
    const { data } = await apiClient.get<PaginatedResult<RecruiterJobSummaryDto>>("/jobs/my-jobs", {
      params,
    })
    return data
  },

  async getJobManageDetail(id: number): Promise<RecruiterJobDetailDto> {
    const { data } = await apiClient.get<RecruiterJobDetailDto>(`/jobs/${id}/manage`)
    return data
  },

  async createJob(payload: CreateJobPayload): Promise<CreateJobPostingResultDto> {
    const { data } = await apiClient.post<CreateJobPostingResultDto>("/jobs", payload)
    return data
  },

  async updateJob(id: number, payload: UpdateJobPayload): Promise<RecruiterJobDetailDto> {
    const { data } = await apiClient.put<RecruiterJobDetailDto>(`/jobs/${id}`, payload)
    return data
  },

  async toggleJobVisibility(id: number, isHidden: boolean): Promise<JobVisibilityResultDto> {
    const { data } = await apiClient.patch<JobVisibilityResultDto>(`/jobs/${id}/visibility`, {
      isHidden,
    })
    return data
  },

  // Module 08: Dong tin tuyen dung (Close Job Posting)
  async closeJob(id: number): Promise<CloseJobPostingResultDto> {
    const { data } = await apiClient.post<CloseJobPostingResultDto>(`/jobs/${id}/close`)
    return data
  },

  // --- Module 10 Part 2: AI Criteria Management (Task 10.03) ---
  async getJobCriteria(jobId: number): Promise<JobCriteriaManagementDto> {
    const { data } = await apiClient.get<JobCriteriaManagementDto>(`/jobs/${jobId}/criteria`)
    return data
  },

  async updateJobCriteria(jobId: number, criteria: JobCriterionInputDto[]): Promise<JobCriteriaManagementDto> {
    const { data } = await apiClient.put<JobCriteriaManagementDto>(`/jobs/${jobId}/criteria`, {
      criteria,
    })
    return data
  },

  // --- Candidate Recruitment Workspace (Module 10 Part 1 & Task 10.04) ---
  async getJobCandidates(jobId: number, params?: GetJobCandidatesQueryParams): Promise<PaginatedResult<JobCandidateItemDto>> {
    const searchParams = new URLSearchParams()
    if (params) {
      if (params.jobTimeSlotId !== undefined && params.jobTimeSlotId > 0) {
        searchParams.append("jobTimeSlotId", String(params.jobTimeSlotId))
      }
      if (params.status !== undefined && params.status !== "") {
        searchParams.append("status", String(params.status))
      }
      if (params.keyword?.trim()) {
        searchParams.append("keyword", params.keyword.trim())
      }
      if (params.matchedCriterionIds && params.matchedCriterionIds.length > 0) {
        for (const cid of params.matchedCriterionIds) {
          searchParams.append("matchedCriterionIds", String(cid))
        }
      }
      if (params.matchMode) {
        searchParams.append("matchMode", params.matchMode)
      }
      if (params.aiScreeningStatus !== undefined && params.aiScreeningStatus !== "") {
        searchParams.append("aiScreeningStatus", String(params.aiScreeningStatus))
      }
      if (params.onlyRequiredCriteriaMatched !== undefined) {
        searchParams.append("onlyRequiredCriteriaMatched", String(params.onlyRequiredCriteriaMatched))
      }
      if (params.pageNumber !== undefined) {
        searchParams.append("pageNumber", String(params.pageNumber))
      }
      if (params.pageSize !== undefined) {
        searchParams.append("pageSize", String(params.pageSize))
      }
    }
    const queryStr = searchParams.toString()
    const url = queryStr ? `/jobs/${jobId}/candidates?${queryStr}` : `/jobs/${jobId}/candidates`
    const { data } = await apiClient.get<PaginatedResult<JobCandidateItemDto>>(url)
    return data
  },

  async getCandidateApplicationDetail(jobId: number, applicationId: number): Promise<RecruiterCandidateDetailDto> {
    const { data } = await apiClient.get<RecruiterCandidateDetailDto>(`/jobs/${jobId}/applications/${applicationId}`)
    return { ...data, workExperiences: Array.isArray(data.workExperiences) ? data.workExperiences.map(normalizeProfileWorkExperience) : [] }
  },

  async getCandidateCvAccess(jobId: number, applicationId: number, download = false, signal?: AbortSignal): Promise<{ accessUrl: string; expiresAtUtc: string }> {
    const { data } = await apiClient.get<{ accessUrl: string; expiresAtUtc: string }>(
      `/jobs/${jobId}/applications/${applicationId}/cv/access`, { params: { download }, signal },
    )
    return data
  },

  async sendJobOffer(jobId: number, applicationId: number): Promise<CandidateDecisionResultDto> {
    const { data } = await apiClient.post<CandidateDecisionResultDto>(`/jobs/${jobId}/applications/${applicationId}/offer`)
    return data
  },

  async rejectCandidate(jobId: number, applicationId: number, reason?: string | null): Promise<CandidateDecisionResultDto> {
    const { data } = await apiClient.post<CandidateDecisionResultDto>(`/jobs/${jobId}/applications/${applicationId}/reject`, {
      reason: reason?.trim() || null,
    })
    return data
  },

  async confirmJobCompletion(jobId: number, applicationId: number): Promise<CandidateDecisionResultDto> {
    const { data } = await apiClient.post<CandidateDecisionResultDto>(`/jobs/${jobId}/applications/${applicationId}/complete`)
    return data
  },

  async reportCandidateNoShow(jobId: number, applicationId: number, reason: string): Promise<CandidateDecisionResultDto> {
    const { data } = await apiClient.post<CandidateDecisionResultDto>(`/jobs/${jobId}/applications/${applicationId}/no-show`, {
      reason,
    })
    return data
  },

  async reviewCandidate(jobId: number, applicationId: number, payload: SubmitCandidateReviewPayload): Promise<ReviewResultDto> {
    const { data } = await apiClient.post<ReviewResultDto>(`/jobs/${jobId}/applications/${applicationId}/review`, payload)
    return data
  },

  async getCandidateReviews(jobId: number, applicationId: number): Promise<CandidateHistoricalReviewsResponseDto> {
    const { data } = await apiClient.get<CandidateHistoricalReviewsResponseDto>(
      `/jobs/${jobId}/applications/${applicationId}/candidate-reviews`
    )
    return data
  },

  /**
   * Gửi báo cáo sự cố hoặc vi phạm (POST /api/reports)
   */
  async createReport(dto: CreateReportDto): Promise<CreateReportResultDto> {
    const numericType =
      typeof dto.targetType === "number"
        ? dto.targetType
        : (REPORT_TARGET_TYPE_MAP[String(dto.targetType).toUpperCase()] ?? 1)
    const { data } = await apiClient.post<CreateReportResultDto>("/reports", {
      targetType: numericType,
      targetId: String(dto.targetId),
      reason: dto.reason,
    })
    return data
  },
}
