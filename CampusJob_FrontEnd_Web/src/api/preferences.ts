import { apiClient } from "./client"

export interface CategoryOptionDto {
  categoryId: number
  name: string
  description?: string | null
}

export interface PreferredCategoryItemDto {
  categoryId: number
  categoryName: string
}

export interface JobSeekerPreferencesDto {
  jobSeekerId: string
  expectedSalaryMin: number | null
  maxDistanceKm: number
  weightDistance: number
  weightSalary: number
  weightCategory: number
  weightSchedule?: number
  highMatchAlertEnabled?: boolean
  highMatchAlertThreshold?: number
  preferredCategories: PreferredCategoryItemDto[]
  availableCategories: CategoryOptionDto[]
}

export interface UpdateJobSeekerPreferencesCommand {
  expectedSalaryMin?: number | null
  maxDistanceKm: number
  weightDistance: number
  weightSalary: number
  weightCategory: number
  weightSchedule?: number
  highMatchAlertEnabled?: boolean
  highMatchAlertThreshold?: number
  preferredCategoryIds: number[]
}

export const preferencesApi = {
  /**
   * Lấy cấu hình tiêu chí tìm việc hiện tại của sinh viên
   */
  async getMyPreferences(): Promise<JobSeekerPreferencesDto> {
    const res = await apiClient.get<JobSeekerPreferencesDto>("/job-seekers/me/preferences")
    return res.data
  },

  /**
   * Cập nhật cấu hình tiêu chí tìm việc và trọng số matching
   */
  async updateMyPreferences(
    command: UpdateJobSeekerPreferencesCommand
  ): Promise<JobSeekerPreferencesDto> {
    const res = await apiClient.put<JobSeekerPreferencesDto>("/job-seekers/me/preferences", command)
    return res.data
  },

  /**
   * Lấy danh sách việc làm phù hợp nhất (Matching Jobs) cho sinh viên theo Preferences và Lịch rảnh
   */
  async getMatchingJobs(limit: number = 10) {
    const res = await apiClient.get("/job-seekers/me/matching-jobs", {
      params: { limit },
    })
    return res.data
  },
}
