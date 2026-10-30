import { apiClient } from "./client"

export interface CategoryDto {
  id: number
  name: string
  description?: string | null
  totalActiveJobs: number
}

export const categoriesApi = {
  /**
   * Lấy danh sách ngành nghề và số tin đang tuyển dụng (AllowAnonymous)
   */
  async getCategories(): Promise<CategoryDto[]> {
    const res = await apiClient.get<CategoryDto[]>("/categories")
    return res.data
  },
}
