import { apiClient } from "./client"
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
  minimumLevel?: string | null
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
  status: "Draft" | "Open" | "Closed" | "Expired" | string
  isHidden: boolean
  aiModerationStatus: string
  managerModerationStatus: string
  createdAtUtc: string
  expiredAtUtc?: string | null
  totalShifts: number
  totalVacancies: number
  totalApplications: number
}

export interface JobShiftDetailDto {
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
  minimumLevel?: string | null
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
  status: "Draft" | "Open" | "Closed" | "Expired" | string
  isHidden: boolean
  aiModerationStatus: string
  aiConfidenceScore?: number | null
  managerModerationStatus: string
  createdAtUtc: string
  expiredAtUtc?: string | null
  shifts: JobShiftDetailDto[]
  requiredSkills: JobRequiredSkillDetailDto[]
  candidateCriteria: JobCandidateCriterionDetailDto[]
}

export interface CreateJobPostingResultDto {
  jobId: number
  status: string
  aiModerationStatus: string
  managerModerationStatus: string
  quotaConsumed: boolean
}

export interface JobVisibilityResultDto {
  jobId: number
  isHidden: boolean
  updatedAtUtc: string
}

export interface GetRecruiterJobsQueryParams {
  keyword?: string
  status?: string
  isHidden?: boolean
  pageNumber?: number
  pageSize?: number
}

// --- Candidate Recruitment Workspace Types (Module 10 Part 1) ---

export interface GetJobCandidatesQueryParams {
  jobTimeSlotId?: number
  status?: string
  keyword?: string
  matchedCriterionIds?: number[]
  matchAllCriteria?: boolean
  aiScreeningStatus?: string
  pageNumber?: number
  pageSize?: number
}

export interface JobCandidateItemDto {
  applicationId: number
  jobId: number
  jobTimeSlotId: number
  jobSeekerId: string
  fullName: string
  email: string
  phoneNumber?: string | null
  avatarUrl?: string | null
  school?: string | null
  major?: string | null
  academicYear?: string | null
  averageRating?: number | null
  totalReviews: number
  completedCount: number
  noShowCount: number
  status: "Pending" | "Offered" | "Confirmed" | "Completed" | "Rejected" | "NoShow" | "Withdrawn" | "CancelledConflict" | "OfferExpired" | "Declined" | string
  appliedAtUtc: string
  aiScreeningStatus: "Pending" | "Processing" | "Completed" | "Failed" | "NotRequired" | string
  shiftWorkDate: string
  shiftStartTime: string
  shiftEndTime: string
  matchedCriteriaCount: number
  totalCriteriaCount: number
}

export interface CandidateCriterionEvaluationDto {
  criterionId: number
  criterionName: string
  isRequired: boolean
  status: "MATCH" | "NO_MATCH" | "UNKNOWN" | string
  reason?: string | null
}

export interface ApplicationStatusHistoryDto {
  id: number
  oldStatus?: string | null
  newStatus: string
  reasonCode?: string | null
  details?: string | null
  createdAtUtc: string
  actorUserId?: string | null
}

export interface RecruiterCandidateDetailDto {
  applicationId: number
  jobId: number
  jobTitle: string
  jobTimeSlotId: number
  shiftWorkDate: string
  shiftStartTime: string
  shiftEndTime: string
  jobSeekerId: string
  fullName: string
  email: string
  phoneNumber?: string | null
  avatarUrl?: string | null
  school?: string | null
  major?: string | null
  academicYear?: string | null
  bio?: string | null
  skills: string[]
  portfolioMedia: Array<{ id: number; mediaUrl: string; title?: string | null }>
  cvSnapshotUrl?: string | null
  coverLetter?: string | null
  status: string
  statusReason?: string | null
  appliedAtUtc: string
  offerExpiresAtUtc?: string | null
  completedAtUtc?: string | null
  aiScreeningStatus: string
  criteriaEvaluations: CandidateCriterionEvaluationDto[]
  statusHistory: ApplicationStatusHistoryDto[]
}

export interface CandidateDecisionResultDto {
  applicationId: number
  jobId: number
  jobTimeSlotId: number
  jobSeekerId: string
  previousStatus: string
  currentStatus: string
  statusReason?: string | null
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
  applicationId: number
  jobId: number
  reviewerUserId: string
  targetUserId: string
  reviewType: string
  rating: number
  comment?: string | null
  createdAtUtc: string
}

export const recruitersApi = {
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

  // --- Candidate Recruitment Workspace (Module 10 Part 1) ---
  async getJobCandidates(jobId: number, params?: GetJobCandidatesQueryParams): Promise<PaginatedResult<JobCandidateItemDto>> {
    const { data } = await apiClient.get<PaginatedResult<JobCandidateItemDto>>(`/jobs/${jobId}/candidates`, {
      params,
    })
    return data
  },

  async getCandidateApplicationDetail(jobId: number, applicationId: number): Promise<RecruiterCandidateDetailDto> {
    const { data } = await apiClient.get<RecruiterCandidateDetailDto>(`/jobs/${jobId}/applications/${applicationId}`)
    return data
  },

  async sendJobOffer(jobId: number, applicationId: number): Promise<CandidateDecisionResultDto> {
    const { data } = await apiClient.post<CandidateDecisionResultDto>(`/jobs/${jobId}/applications/${applicationId}/offer`)
    return data
  },

  async rejectCandidate(jobId: number, applicationId: number, reason: string): Promise<CandidateDecisionResultDto> {
    const { data } = await apiClient.post<CandidateDecisionResultDto>(`/jobs/${jobId}/applications/${applicationId}/reject`, {
      reason,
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
}
