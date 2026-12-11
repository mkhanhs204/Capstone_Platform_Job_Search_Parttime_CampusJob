import type { ApplicationWork } from "./applicationWork"
import { apiClient } from "./client"

export interface SavedJobDto extends ApplicationWork {
  jobId: number
  title: string
  companyName: string
  companyAvatarUrl?: string
  categoryName?: string | null
  address: string
  salaryPerHour?: number
  urgent: boolean
  jobStatus: string
  isExpired: boolean
  isHidden?: boolean
  isAvailable?: boolean
  isCompanyVerified?: boolean
  verifiedEmployerType?: string | null
  verificationBadgeLabel?: string | null
  savedAtUtc: string
}

export interface PaginatedResult<T> {
  items: T[]
  totalCount: number
  page: number
  pageSize: number
  totalPages: number
  hasNextPage: boolean
  hasPreviousPage: boolean
}

export const savedJobsApi = {
  /**
   * Lấy danh sách việc làm đã lưu của sinh viên hiện tại (phân trang)
   */
  async getMySavedJobs(page: number = 1, pageSize: number = 20): Promise<PaginatedResult<SavedJobDto>> {
    const res = await apiClient.get<PaginatedResult<SavedJobDto>>("/job-seekers/me/saved-jobs", {
      params: { page, pageSize },
    })
    return res.data
  },

  /**
   * Lưu một công việc vào danh sách yêu thích
   */
  async saveJob(jobId: number): Promise<{ message: string }> {
    const res = await apiClient.post<{ message: string }>(`/job-seekers/me/saved-jobs/${jobId}`)
    return res.data
  },

  /**
   * Xóa công việc khỏi danh sách đã lưu
   */
  async removeSavedJob(jobId: number): Promise<{ message: string }> {
    const res = await apiClient.delete<{ message: string }>(`/job-seekers/me/saved-jobs/${jobId}`)
    return res.data
  },
}
