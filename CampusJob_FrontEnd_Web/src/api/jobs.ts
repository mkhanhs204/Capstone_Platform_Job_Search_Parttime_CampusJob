import { apiClient } from "./client"
import type { PaginatedResult } from "./savedJobs"

export interface JobSummaryDto {
  id: number
  title: string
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
  createdAtUtc: string
}

export interface JobSearchQuery {
  keyword?: string
  categoryId?: number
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
    const res = await apiClient.get<PaginatedResult<JobSummaryDto>>("/jobs", {
      params: query,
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
