import type { ApplicationWork } from "./applicationWork"
import { apiClient } from "./client"
import type { PaginatedResult } from "./savedJobs"

export interface JobSummaryDto extends ApplicationWork {
  id: number
  title: string
  coverImageUrl?: string | null
  companyName: string
  companyAvatarUrl?: string | null
  categoryId: number
  categoryName: string
  address: string
  latitude: number
  longitude: number
  salaryPerHour?: number | null
  urgent: boolean
  distanceKm?: number | null
  nextWorkDate?: string | null
  nextStartTime?: string | null
  nextEndTime?: string | null
  availableShiftsCount: number
  matchScore?: number | null
  isSaved: boolean
  isCompanyVerified?: boolean
  verifiedEmployerType?: string | null
  verificationBadgeLabel?: string | null
  createdAtUtc: string
}

export interface RecruiterSummaryDto {
  id: string
  companyName: string
  companyAddress?: string | null
  avatarUrl?: string | null
  isVerified?: boolean
  verifiedEmployerType?: string | null
  verificationBadgeLabel?: string | null
}

export interface JobShiftDetailDto {
  id: number
  workDate: string
  startTime: string
  endTime: string
  vacancies: number
  remainingVacancies: number
}

export interface JobCriterionDto {
  id: number
  criterionName: string
  criterionValue: string
  isRequired: boolean
}

export interface JobDetailDto {
  id: number
  title: string
  coverImageUrl?: string | null
  description: string
  requirements?: string | null
  urgent: boolean
  address: string
  latitude: number
  longitude: number
  salaryPerHour?: number | null
  salaryType?: string | number | null
  salaryDisplay?: string | null
  createdAtUtc: string
  expiredAtUtc?: string | null
  categoryId: number
  categoryName: string
  recruiter: RecruiterSummaryDto
  shifts: JobShiftDetailDto[]
  candidateCriteria: JobCriterionDto[]
  isSaved: boolean
  hasApplied: boolean
}

export interface ScoreExplanationDto {
  totalScore: number
  distanceScore: number
  salaryScore: number
  categoryScore: number
  scheduleScore: number
  highlights: string[]
  isDistanceApplicable?: boolean
  isScheduleApplicable?: boolean
  isSalaryApplicable?: boolean
  isCategoryApplicable?: boolean
  isSeekerLocationMissing?: boolean
  isSeekerScheduleMissing?: boolean
}

export interface MatchingJobDto {
  jobId: number
  title: string
  coverImageUrl?: string | null
  companyName: string
  category: string
  salaryPerHour: number
  distanceKm: number
  matchScore: number
  explanation?: ScoreExplanationDto | null
  urgent?: boolean
  address?: string | null
  companyAvatarUrl?: string | null
  availableShiftsCount?: number
  nextStartTime?: string | null
  nextEndTime?: string | null
  jobType?: number | string
  isRemote?: boolean
  deadline?: string | null
  salaryType?: string | number
  salary?: number | null
  salaryDisplay?: string | null
  isCompanyVerified?: boolean
  verifiedEmployerType?: string | null
  verificationBadgeLabel?: string | null
}

export interface JobSearchQuery {
  jobType?: number
  isRemote?: boolean
  keyword?: string
  provinceCode?: string
  districtCode?: string
  wardCode?: string
  legacyDistrictCode?: string
  legacyDistrictName?: string
  provinceName?: string
  districtName?: string
  categoryId?: number
  categoryIds?: number[]
  categories?: string
  minSalary?: number
  maxSalary?: number
  urgent?: boolean
  workDate?: string
  startTime?: string
  endTime?: string
  latitude?: number
  longitude?: number
  radiusKm?: number
  sortBy?: string
  sortOrder?: string
  page?: number
  pageSize?: number
}

export const jobsApi = {
  /**
   * Lấy danh sách việc làm nổi bật (AllowAnonymous)
   */
  async getFeaturedJobs(limit: number = 4): Promise<JobSummaryDto[]> {
    const res = await apiClient.get<JobSummaryDto[]>("/jobs/featured", {
      params: { limit },
    })
    return res.data
  },

  /**
   * Lấy danh sách việc làm có lọc và phân trang (AllowAnonymous)
   */
  async getJobs(query?: JobSearchQuery): Promise<PaginatedResult<JobSummaryDto>> {
    const params: any = { ...query }
    if (Array.isArray(query?.categoryIds) && query.categoryIds.length > 0 && !params.categories) {
      params.categories = query.categoryIds.join(",")
    }
    const res = await apiClient.get<PaginatedResult<JobSummaryDto>>("/jobs", {
      params,
    })
    return res.data
  },

  /**
   * Lấy chi tiết việc làm theo ID (AllowAnonymous)
   */
  async getJobDetail(id: number): Promise<JobDetailDto> {
    const res = await apiClient.get<JobDetailDto>(`/jobs/${id}`)
    return res.data
  },

  /**
   * Lấy danh sách việc làm phù hợp nhất cho sinh viên hiện tại theo Preferences và Lịch rảnh (Feature 07)
   */
  async getMatchingJobs(limit: number = 10): Promise<MatchingJobDto[]> {
    const res = await apiClient.get<MatchingJobDto[]>("/job-seekers/me/matching-jobs", {
      params: { limit },
    })
    return res.data
  },

  /**
   * Lấy tổng số việc làm đang mở tuyển dụng trong hệ thống
   */
  async getActiveJobsCount(): Promise<number> {
    try {
      const res = await apiClient.get<PaginatedResult<JobSummaryDto>>("/jobs", {
        params: { page: 1, pageSize: 1 },
      })
      return res.data.totalCount ?? 0
    } catch {
      return 0
    }
  },
}
