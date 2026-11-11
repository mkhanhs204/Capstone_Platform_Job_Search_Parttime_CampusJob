import { apiClient } from "./client"

export interface ReviewDto {
  id: number
  applicationId: number
  jobId: number
  jobTitle: string
  recruiterId: string
  recruiterName?: string | null
  companyName?: string | null
  jobSeekerId: string
  jobSeekerName?: string | null
  rating: number
  comment?: string | null
  isHidden: boolean
  createdAtUtc: string
}

export interface ReviewsResponseDto {
  items: ReviewDto[]
  hasMore: boolean
  nextAfterId?: number | null
}

export interface ReviewQueryFilters {
  limit?: number
  afterId?: number
  rating?: number
  isHidden?: boolean
  recruiterId?: string
  jobSeekerId?: string
  jobId?: number
}

export const reviewsApi = {
  async getReviews(params?: ReviewQueryFilters): Promise<ReviewsResponseDto> {
    const { data } = await apiClient.get<ReviewsResponseDto>("/reviews", { params })
    return data
  },

  async setVisibility(id: number, isHidden: boolean, reason?: string): Promise<ReviewDto> {
    const { data } = await apiClient.patch<ReviewDto>(`/reviews/${id}/visibility`, {
      isHidden,
      reason,
    })
    return data
  },
}
