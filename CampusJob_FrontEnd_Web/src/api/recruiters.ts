import { apiClient } from "./client"
import { normalizeProfileWorkExperience, type ProfileWorkExperienceDto } from "./workExperiences"
import type { PaginatedResult } from "./savedJobs"
import type { JobSummaryDto } from "./jobs"

export type RecruiterEmployerType = "INDIVIDUAL" | "HOUSEHOLD_STORE" | "ENTERPRISE"

export type PublicRecruiterJobDto = Pick<JobSummaryDto,
  "id" | "title" | "jobType" | "salaryType" | "salaryPerHour" | "address" | "isRemote" | "urgent" |
  "deadline" | "nextWorkDate" | "nextStartTime" | "nextEndTime"
> & { status?: number | string }

export interface PublicRecruiterProfileDto {
  id: string
  companyName: string
  companyAddress?: string | null
  latitude?: number | null
  longitude?: number | null
  description?: string | null
  logoUrl?: string | null
  websiteUrl?: string | null
  employerType?: RecruiterEmployerType | null
  isVerified: boolean
  verificationBadgeLabel?: string | null
  activeJobCount?: number
  jobs: Omit<PaginatedResult<PublicRecruiterJobDto>, "page"> & { pageNumber: number }
}

export type RecruiterVerificationStatus =
  | "UNVERIFIED"
  | "PENDING_REVIEW"
  | "VERIFIED"
  | "CHANGES_REQUESTED"
  | "REJECTED"
  | "REVOKED"

export type RecruiterVerificationDocumentType =
  | "BUSINESS_LICENSE"
  | "STOREFRONT_PHOTO"
  | "AUTHORIZATION_LETTER"
  | "REPRESENTATIVE_ID_CARD"
  | "OTHER_PROOF"

export interface RecruiterProfileDto {
  id: string
  companyName: string
  companyAddress?: string | null
  latitude?: number | null
  longitude?: number | null
  description?: string | null
  logoUrl?: string | null
  websiteUrl?: string | null
  contactPhone?: string | null
  contactEmail?: string | null
  hasContactMethod?: boolean
  isVerified: boolean
  employerType?: RecruiterEmployerType | null
  verificationStatus?: RecruiterVerificationStatus | string
  verifiedEmployerType?: RecruiterEmployerType | null
  verifiedBadgeLabel?: string | null
  verifiedTaxCode?: string | null
  citizenIdMasked?: string | null
  verifiedFullName?: string | null
  cccdExpiryDate?: string | null
  faceMatchScore?: number | null
  verifiedAtUtc?: string | null
  privacyConsentAtUtc?: string | null
}

export interface RecruiterVerificationDocumentDto {
  id: number
  documentType: RecruiterVerificationDocumentType | string
  originalFileName: string
  contentType: string
  fileSizeBytes: number
  uploadedAtUtc: string
}

export interface RecruiterVerificationRequestDto {
  id: number
  recruiterId: string
  companyName: string
  companyLogoUrl?: string | null
  recruiterEmail?: string | null
  employerType: RecruiterEmployerType
  status: RecruiterVerificationStatus
  badgeLabel?: string | null
  contactPersonName: string
  contactPersonRole: string
  contactPhone: string
  contactEmail: string
  workplaceAddress: string
  relationToJob?: string | null
  recruitmentPurpose?: string | null
  socialProfileUrl?: string | null
  backupContactPhone?: string | null
  citizenIdMaskedSnapshot?: string | null
  storeName?: string | null
  ownerOrManagerName?: string | null
  householdTaxCode?: string | null
  storefrontPublicUrl?: string | null
  legalCompanyName?: string | null
  brandName?: string | null
  enterpriseTaxCode?: string | null
  registeredHeadquartersAddress?: string | null
  branchAddress?: string | null
  legalRepresentativeName?: string | null
  companyWebsiteUrl?: string | null
  privacyConsentAtUtc: string
  submittedAtUtc: string
  reviewedByManagerId?: string | null
  reviewedAtUtc?: string | null
  reviewNotes?: string | null
  rejectionReason?: string | null
  version: string
  hasEkycVerified: boolean
  verifiedFullName?: string | null
  documents: RecruiterVerificationDocumentDto[]
}

export interface RecruiterVerificationSummaryDto {
  isVerified: boolean
  employerType?: RecruiterEmployerType | null
  verificationStatus: RecruiterVerificationStatus
  verifiedEmployerType?: RecruiterEmployerType | null
  verifiedBadgeLabel?: string | null
  verifiedTaxCode?: string | null
  verifiedAtUtc?: string | null
  citizenIdMasked?: string | null
  verifiedFullName?: string | null
  latestRequest?: RecruiterVerificationRequestDto | null
  history: RecruiterVerificationRequestDto[]
}

export interface RecruiterVerificationQueueResponseDto {
  items: RecruiterVerificationRequestDto[]
  totalCount: number
  page: number
  pageSize: number
  pendingCount: number
  verifiedCount: number
  changesRequestedCount: number
  rejectedCount: number
  revokedCount: number
}

export interface SubmitRecruiterVerificationPayload {
  employerType: RecruiterEmployerType
  agreePrivacyPolicy: boolean
  contactPersonName: string
  contactPersonRole: string
  contactPhone: string
  contactEmail: string
  workplaceAddress: string
  relationToJob?: string
  recruitmentPurpose?: string
  socialProfileUrl?: string
  backupContactPhone?: string
  declaredCitizenId?: string
  storeName?: string
  ownerOrManagerName?: string
  householdTaxCode?: string
  storefrontPublicUrl?: string
  legalCompanyName?: string
  brandName?: string
  enterpriseTaxCode?: string
  registeredHeadquartersAddress?: string
  branchAddress?: string
  legalRepresentativeName?: string
  companyWebsiteUrl?: string
  documents?: Array<{ file: File; documentType: RecruiterVerificationDocumentType }>
}

export interface ReviewRecruiterVerificationPayload {
  decision: "APPROVED" | "CHANGES_REQUESTED" | "REJECTED" | "REVOKED"
  reviewNotes?: string | null
  rejectionReason?: string | null
  expectedVersion?: string | null
}

export interface UpdateRecruiterProfilePayload {
  companyName: string
  companyAddress?: string | null
  latitude?: number | null
  longitude?: number | null
  description?: string | null
  websiteUrl?: string | null
  contactPhone?: string
  contactEmail?: string
  logoUrl?: string | null
  employerType?: RecruiterEmployerType | null
}

// --- Job Posting Types ---

export enum JobType {
  SpecificShift = 1,
  RecurringParttime = 2,
  ProjectDeadline = 3,
}

export type SalaryType = "HOURLY" | "SHIFT" | "DAILY" | "MONTHLY" | "PROJECT"

export interface CreateJobShiftPayload {
  workDate: string // YYYY-MM-DD
  startTime: string // HH:mm:ss or HH:mm
  endTime: string // HH:mm:ss or HH:mm
  vacancies: number
}

export interface CreateRecurringShiftPayload {
  shiftName: string
  daysOfWeek: string // JSON string e.g. "[1,2,3,4,5]"
  startTime: string // HH:mm:ss or HH:mm
  endTime: string // HH:mm:ss or HH:mm
  startDate: string // YYYY-MM-DD
  endDate: string // YYYY-MM-DD
  vacancies: number
}

export interface CreateJobCriterionPayload {
  criterionName: string
  criterionValue: string
  isRequired: boolean
}

export type JobLocationOriginPayload =
  | "Unchanged"
  | "RecruiterConfirmedPin"
  | "GeocodedAddress"
  | "FallbackCoordinate"

export interface CreateJobPayload {
  jobType?: number
  vacancies?: number | null
  deadline?: string | null
  isRemote?: boolean
  categoryId: number
  title: string
  description: string
  requirements?: string | null
  urgent: boolean
  address: string
  latitude?: number | null
  longitude?: number | null
  locationOrigin?: JobLocationOriginPayload
  isGeocodeFallback?: boolean
  salary?: number | null
  salaryType?: SalaryType
  expiredAtUtc?: string | null
  publishNow: boolean
  hasPendingCoverImage?: boolean
  shifts?: CreateJobShiftPayload[]
  recurringShifts?: CreateRecurringShiftPayload[]
  candidateCriteria: CreateJobCriterionPayload[]
}

export interface UpdateJobShiftPayload {
  id?: number
  workDate: string
  startTime: string
  endTime: string
  vacancies: number
}

export interface UpdateRecurringShiftPayload {
  id?: number | null
  shiftName: string
  daysOfWeek: string
  startTime: string
  endTime: string
  startDate: string
  endDate: string
  vacancies: number
}

export interface UpdateJobCriterionPayload {
  id?: number
  criterionName: string
  criterionValue: string
  isRequired: boolean
}

export interface UpdateJobPayload {
  jobType?: number
  vacancies?: number | null
  deadline?: string | null
  isRemote?: boolean
  categoryId: number
  title: string
  description: string
  requirements?: string | null
  urgent: boolean
  address: string
  latitude?: number | null
  longitude?: number | null
  locationOrigin?: JobLocationOriginPayload
  isGeocodeFallback?: boolean
  salary?: number | null
  salaryType?: SalaryType
  expiredAtUtc?: string | null
  publishNow: boolean
  hasPendingCoverImage?: boolean
  hasPendingCoverRemoval?: boolean
  shifts?: UpdateJobShiftPayload[]
  recurringShifts?: UpdateRecurringShiftPayload[]
  candidateCriteria: UpdateJobCriterionPayload[]
}

export interface RecruiterJobSummaryDto {
  id: number
  categoryId: number
  categoryName: string
  title: string
  coverImageUrl?: string | null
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
  totalRecurringShifts?: number
  totalVacancies: number
  totalConfirmed?: number
  totalApplications: number
  jobType?: number | string
  vacancies?: number | null
  deadline?: string | null
  isRemote?: boolean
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

export interface JobRecurringShiftDto {
  id: number
  jobId: number
  shiftName: string
  daysOfWeek: string
  startTime: string
  endTime: string
  startDate: string
  endDate: string
  vacancies: number
  confirmedCount: number
  activeOfferedCount: number
  availableVacancies: number
  totalApplications?: number
}

export interface JobCandidateCriterionDetailDto {
  id: number
  criterionName: string
  criterionValue: string
  isRequired: boolean
  evaluatedBy?: "AI" | "SYSTEM" | "RECRUITER" | string
}

export interface RecruiterJobDetailDto {
  id: number
  recruiterId: string
  categoryId: number
  categoryName: string
  title: string
  coverImageUrl?: string | null
  description: string
  requirements?: string | null
  urgent: boolean
  address: string
  latitude: number
  longitude: number
  locationSource?: string
  locationConfirmedAtUtc?: string | null
  provinceCode?: string | null
  wardCode?: string | null
  legacyDistrictCode?: string | null
  salary?: number | null
  salaryType?: SalaryType | string
  status: "Draft" | "Open" | "Closed" | "Expired" | number | string
  isHidden: boolean
  aiModerationStatus: number | string
  aiConfidenceScore?: number | null
  managerModerationStatus: number | string
  moderationReason?: string | null
  moderationReasonSource?: "AI" | "MANAGER" | string | null
  aiModerationReason?: string | null
  managerModerationNote?: string | null
  isResubmittedAfterChangesRequested?: boolean
  createdAtUtc: string
  expiredAtUtc?: string | null
  jobType?: number | string
  vacancies?: number | null
  deadline?: string | null
  isRemote?: boolean
  totalApplications?: number
  totalConfirmed?: number
  recurringShifts?: JobRecurringShiftDto[]
  shifts: RecruiterJobShiftDetailDto[]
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

export type RecruiterJobModerationFilter = "Pending" | "Approved" | "ChangesRequested" | "Rejected"

export interface GetRecruiterJobsQueryParams {
  keyword?: string
  status?: string | number
  isHidden?: boolean
  aiModerationStatus?: string | number
  moderationFilter?: RecruiterJobModerationFilter
  publicOnly?: boolean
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

export type JobCandidateSort = "AI_SCORE" | "NEWEST" | "OLDEST" | "RATING" | "COMPLETED"
export type CandidateScreeningRecommendation = "PRIORITY_REVIEW" | "REVIEW" | "NEEDS_VERIFICATION" | "REQUIRED_CRITERIA_NOT_MET"

export interface GetJobCandidatesQueryParams {
  jobTimeSlotId?: number
  jobRecurringShiftId?: number
  status?: string | number
  keyword?: string
  matchedCriterionIds?: number[]
  matchMode?: "AND" | "OR"
  aiScreeningStatus?: string | number
  onlyRequiredCriteriaMatched?: boolean
  sortBy?: JobCandidateSort
  pageNumber?: number
  pageSize?: number
}

export interface CandidateCriterionBadgeDto {
  criterionId: number
  criterionName: string
  isRequired: boolean
  matchStatus: "MATCH" | "NO_MATCH" | "UNKNOWN" | "UNPROCESSED" | number | string
  evaluatedBy?: "AI" | "SYSTEM" | "RECRUITER" | string
}

export interface JobCandidateItemDto {
  applicationId: number
  jobId: number
  jobTimeSlotId?: number | null
  jobRecurringShiftId?: number | null
  recurringShiftName?: string | null
  recurringDaysOfWeek?: string | null
  recurringStartDate?: string | null
  recurringEndDate?: string | null
  jobType?: number | string
  deadline?: string | null
  isRemote?: boolean
  workDate?: string | null
  startTime?: string | null
  endTime?: string | null
  workStartsAtUtc?: string | null
  workEndsAtUtc?: string | null
  firstShiftEndsAtUtc?: string | null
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
  aiMatchPercentage?: number | null
  aiScreeningRecommendation?: CandidateScreeningRecommendation | null
  matchedCriteriaCount: number
  totalCriteriaCount: number
  criteriaResults: CandidateCriterionBadgeDto[]
  hasReview: boolean
  isReviewEligible?: boolean
  reviewDeadlineUtc?: string | null
  canSubmitReview?: boolean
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
  matchPercentage?: number | null
  weightPercentage?: number | null
  /** Ai chấm tiêu chí này: AI, hệ thống, hay nhà tuyển dụng tự xem. */
  evaluatedBy?: "AI" | "SYSTEM" | "RECRUITER" | string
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
  isHidden?: boolean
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
  rangePendingApplicationsCount?: number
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
  isFallback?: boolean
}

export interface CandidateHistoricalReviewsResponseDto {
  averageRating?: number | null
  totalReviewsCount: number
  pageNumber?: number
  pageSize?: number
  hasMore?: boolean
  reviews: CandidateHistoricalReviewDto[]
}

export interface RecruiterCandidateDetailDto {
  workExperiences: ProfileWorkExperienceDto[]
  applicationId: number
  jobId: number
  jobTitle: string
  jobStatus?: string | number
  canSendOffer?: boolean
  jobTimeSlotId?: number | null
  jobRecurringShiftId?: number | null
  recurringShiftName?: string | null
  recurringDaysOfWeek?: string | null
  recurringStartDate?: string | null
  recurringEndDate?: string | null
  workStartsAtUtc?: string | null
  workEndsAtUtc?: string | null
  firstShiftEndsAtUtc?: string | null
  jobType?: number | string
  deadline?: string | null
  isRemote?: boolean
  workDate?: string | null
  startTime?: string | null
  endTime?: string | null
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
  // Uy tín và thống kê
  averageRating?: number | null
  totalReviewsCount: number
  completedShiftsCount: number
  noShowCount: number
  // Kỹ năng, Portfolio, AI, Lịch sử, Review
  skills: Array<CandidateSkillItemDto | string>
  portfolioMedia: CandidatePortfolioItemDto[]
  aiScreeningStatus: string | number
  aiMatchPercentage?: number | null
  aiScreeningRecommendation?: CandidateScreeningRecommendation | null
  criteriaEvaluations: CandidateCriterionEvaluationDto[]
  aiManualReviewReason?: string | null
  hasAiConsent?: boolean
  statusHistory: RecruiterApplicationStatusHistoryDto[]
  review?: CandidateApplicationReviewDto | null
  isReviewEligible?: boolean
  reviewDeadlineUtc?: string | null
  canSubmitReview?: boolean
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
  evidenceImageUrls?: string[]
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

export function normalizeJobType(type: unknown): JobType {
  if (
    type === 2 ||
    type === "2" ||
    String(type).toUpperCase() === "RECURRINGPARTTIME" ||
    String(type).toUpperCase() === "RECURRING_PARTTIME"
  ) {
    return JobType.RecurringParttime
  }
  if (
    type === 3 ||
    type === "3" ||
    String(type).toUpperCase() === "PROJECTDEADLINE" ||
    String(type).toUpperCase() === "PROJECT_DEADLINE"
  ) {
    return JobType.ProjectDeadline
  }
  return JobType.SpecificShift
}

export function getJobTypeBadge(type: unknown): [string, string] {
  const norm = normalizeJobType(type)
  switch (norm) {
    case JobType.RecurringParttime:
      return ["Part-time định kỳ", "bg-purple-100 text-purple-800 border border-purple-200"]
    case JobType.ProjectDeadline:
      return ["Dự án / Freelance", "bg-indigo-100 text-indigo-800 border border-indigo-200"]
    case JobType.SpecificShift:
    default:
      return ["Theo ca cụ thể", "bg-sky text-brand border border-sky"]
  }
}

export function formatDaysOfWeekVi(raw: string | number[] | undefined | null): string {
  if (!raw) return ""
  let days: number[] = []
  if (Array.isArray(raw)) {
    days = raw
  } else if (typeof raw === "string") {
    try {
      const parsed = JSON.parse(raw)
      if (Array.isArray(parsed)) days = parsed.map(Number)
      else days = raw.split(",").map((s) => Number(s.trim())).filter((n) => !isNaN(n))
    } catch {
      days = raw.split(",").map((s) => Number(s.trim())).filter((n) => !isNaN(n))
    }
  }
  const dayNames: Record<number, string> = {
    1: "T2",
    2: "T3",
    3: "T4",
    4: "T5",
    5: "T6",
    6: "T7",
    7: "CN",
    0: "CN",
  }
  const sorted = [...new Set(days)].sort((a, b) => {
    const na = a === 0 ? 7 : a
    const nb = b === 0 ? 7 : b
    return na - nb
  })
  return sorted.map((d) => dayNames[d] || `T${d}`).join(", ")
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
    return ["Chờ Quản lý duyệt", "bg-butter text-[#8a6a00]"]
  }
  if (status === 2 || status === "2" || upper === "APPROVED") {
    return ["Quản lý đã duyệt", "bg-mint text-[#12793a]"]
  }
  if (status === 3 || status === "3" || upper === "REJECTED") {
    return ["Quản lý từ chối", "bg-pink text-[#b4235a]"]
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

export function getApplicationStatusBadge(status: unknown, jobType?: unknown): [string, string] {
  const norm = normalizeApplicationStatus(status)
  const normJobType = jobType !== undefined && jobType !== null ? normalizeJobType(jobType) : undefined
  const isProjOrRecur =
    normJobType === JobType.ProjectDeadline ||
    normJobType === JobType.RecurringParttime

  switch (norm) {
    case "Pending":
      return ["Chờ duyệt", "bg-sky text-brand"]
    case "Offered":
      return ["Đã gửi lời mời", "bg-butter text-[#8a6a00]"]
    case "Confirmed":
      return [isProjOrRecur ? "Đã nhận việc" : "Đã chốt ca", "bg-mint text-[#12793a]"]
    case "Completed":
      return ["Hoàn thành", "bg-lilac text-[#5b34c9]"]
    case "Rejected":
      return ["Đã từ chối", "bg-pink text-[#b4235a]"]
    case "NoShow":
      return [
        normJobType === JobType.ProjectDeadline ? "Không bàn giao" : "Vắng mặt",
        "bg-pink text-[#b4235a]",
      ]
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
  async getPublicProfile(id: string, page: number, signal?: AbortSignal): Promise<PublicRecruiterProfileDto> {
    const { data } = await apiClient.get<PublicRecruiterProfileDto>(`/recruiters/${encodeURIComponent(id)}/public-profile`, {
      params: { page },
      signal,
    })
    return data
  },

  // --- Recruiter Dashboard ---
  async getDashboard(range?: "today" | "7d" | "30d"): Promise<RecruiterDashboardDto> {
    const { data } = await apiClient.get<RecruiterDashboardDto>("/dashboards/recruiter", {
      params: range ? { range } : undefined,
    })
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

  // --- Job Postings Management ---
  async getMyJobs(params?: GetRecruiterJobsQueryParams, signal?: AbortSignal): Promise<PaginatedResult<RecruiterJobSummaryDto>> {
    const { data } = await apiClient.get<PaginatedResult<RecruiterJobSummaryDto>>("/jobs/my-jobs", {
      params,
      signal,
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

  async uploadJobCover(id: number, file: File): Promise<{
    coverImageUrl: string
    aiModerationStatus?: string
    managerModerationStatus?: string
    isHidden?: boolean
    moderationSummary?: string | null
  }> {
    const formData = new FormData()
    formData.append("file", file)
    const { data } = await apiClient.put<{
      coverImageUrl: string
      aiModerationStatus?: string
      managerModerationStatus?: string
      isHidden?: boolean
      moderationSummary?: string | null
    }>(`/jobs/${id}/cover-image`, formData, {
      headers: { "Content-Type": "multipart/form-data" },
      timeout: 65000,
    })
    return data
  },

  async removeJobCover(id: number): Promise<void> {
    await apiClient.delete(`/jobs/${id}/cover-image`, { timeout: 65000 })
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

  async deleteDraftJob(id: number): Promise<{ jobId: number; message: string }> {
    const { data } = await apiClient.delete<{ jobId: number; message: string }>(`/jobs/${id}`)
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
  async getJobCandidates(jobId: number, params?: GetJobCandidatesQueryParams, signal?: AbortSignal): Promise<PaginatedResult<JobCandidateItemDto>> {
    const searchParams = new URLSearchParams()
    if (params) {
      if (params.jobTimeSlotId !== undefined && params.jobTimeSlotId > 0) {
        searchParams.append("jobTimeSlotId", String(params.jobTimeSlotId))
      }
      if (params.jobRecurringShiftId !== undefined && params.jobRecurringShiftId > 0) {
        searchParams.append("jobRecurringShiftId", String(params.jobRecurringShiftId))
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
      if (params.sortBy) {
        searchParams.append("sortBy", params.sortBy)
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
    const { data } = await apiClient.get<PaginatedResult<JobCandidateItemDto>>(url, { signal })
    return data
  },

  async getCandidateApplicationDetail(jobId: number, applicationId: number): Promise<RecruiterCandidateDetailDto> {
    const { data } = await apiClient.get<RecruiterCandidateDetailDto>(`/jobs/${jobId}/applications/${applicationId}`)
    return { ...data, workExperiences: Array.isArray(data.workExperiences) ? data.workExperiences.map(normalizeProfileWorkExperience) : [] }
  },

  async reEvaluateCandidateAi(jobId: number, applicationId: number): Promise<RecruiterCandidateDetailDto> {
    const { data } = await apiClient.post<RecruiterCandidateDetailDto>(`/jobs/${jobId}/applications/${applicationId}/re-evaluate-ai`)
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

  async getCandidateReviews(
    jobId: number,
    applicationId: number,
    params?: { pageNumber?: number; pageSize?: number },
  ): Promise<CandidateHistoricalReviewsResponseDto> {
    const { data } = await apiClient.get<CandidateHistoricalReviewsResponseDto>(
      `/jobs/${jobId}/applications/${applicationId}/candidate-reviews`,
      { params },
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
      evidenceImageUrls: dto.evidenceImageUrls ?? [],
    })
    return data
  },

  async getMyVerification(): Promise<RecruiterVerificationSummaryDto> {
    const { data } = await apiClient.get<RecruiterVerificationSummaryDto>("/recruiters/me/verification")
    return data
  },

  async submitVerification(payload: SubmitRecruiterVerificationPayload): Promise<RecruiterVerificationRequestDto> {
    const formData = new FormData()
    formData.append("EmployerType", payload.employerType)
    formData.append("AgreePrivacyPolicy", String(payload.agreePrivacyPolicy))
    formData.append("ContactPersonName", payload.contactPersonName)
    formData.append("ContactPersonRole", payload.contactPersonRole)
    formData.append("ContactPhone", payload.contactPhone)
    formData.append("ContactEmail", payload.contactEmail)
    formData.append("WorkplaceAddress", payload.workplaceAddress)

    const appendOpt = (key: string, val?: string) => {
      if (val !== undefined && val !== null && val.trim() !== "") {
        formData.append(key, val.trim())
      }
    }

    appendOpt("RelationToJob", payload.relationToJob)
    appendOpt("RecruitmentPurpose", payload.recruitmentPurpose)
    appendOpt("SocialProfileUrl", payload.socialProfileUrl)
    appendOpt("BackupContactPhone", payload.backupContactPhone)
    appendOpt("DeclaredCitizenId", payload.declaredCitizenId)

    appendOpt("StoreName", payload.storeName)
    appendOpt("OwnerOrManagerName", payload.ownerOrManagerName)
    appendOpt("HouseholdTaxCode", payload.householdTaxCode)
    appendOpt("StorefrontPublicUrl", payload.storefrontPublicUrl)

    appendOpt("LegalCompanyName", payload.legalCompanyName)
    appendOpt("BrandName", payload.brandName)
    appendOpt("EnterpriseTaxCode", payload.enterpriseTaxCode)
    appendOpt("RegisteredHeadquartersAddress", payload.registeredHeadquartersAddress)
    appendOpt("BranchAddress", payload.branchAddress)
    appendOpt("LegalRepresentativeName", payload.legalRepresentativeName)
    appendOpt("CompanyWebsiteUrl", payload.companyWebsiteUrl)

    for (const item of payload.documents ?? []) {
      formData.append("Documents", item.file)
      formData.append("DocumentTypes", item.documentType)
    }

    const { data } = await apiClient.post<RecruiterVerificationRequestDto>(
      "/recruiters/me/verification",
      formData,
      { headers: { "Content-Type": "multipart/form-data" } },
    )
    return data
  },

  async getMyVerificationDocumentAccess(documentId: number, download = false): Promise<{ url: string; expiresAtUtc: string }> {
    const { data } = await apiClient.get<{ url: string; expiresAtUtc: string }>(
      `/recruiters/me/verification/documents/${documentId}/access`,
      { params: { download } },
    )
    return data
  },
}

export const recruiterVerificationModerationApi = {
  async listRequests(params?: {
    status?: string
    employerType?: string
    search?: string
    page?: number
    pageSize?: number
  }): Promise<RecruiterVerificationQueueResponseDto> {
    const { data } = await apiClient.get<RecruiterVerificationQueueResponseDto>(
      "/moderation/recruiter-verifications",
      { params },
    )
    return data
  },

  async reviewRequest(
    requestId: number,
    payload: ReviewRecruiterVerificationPayload,
  ): Promise<RecruiterVerificationRequestDto> {
    const { data } = await apiClient.post<RecruiterVerificationRequestDto>(
      `/moderation/recruiter-verifications/${requestId}/review`,
      payload,
    )
    return data
  },

  async getDocumentAccess(documentId: number, download = false): Promise<{ url: string; expiresAtUtc: string }> {
    const { data } = await apiClient.get<{ url: string; expiresAtUtc: string }>(
      `/moderation/recruiter-verifications/documents/${documentId}/access`,
      { params: { download } },
    )
    return data
  },
}
