import { apiClient } from "./client"
import { normalizeProfileWorkExperience, normalizeWorkExperience, type ProfileWorkExperienceDto, type WorkExperienceDto } from "./workExperiences"

export type ProficiencyLevel = "BEGINNER" | "INTERMEDIATE" | "ADVANCED"
export type PortfolioMediaType = "IMAGE" | "VIDEO" | "LINK"

export interface ProfileLocationDto {
  latitude: number
  longitude: number
}

export interface ProfileSkillDto {
  skillId: number
  name: string
  proficiencyLevel: ProficiencyLevel | null
}

export interface PortfolioMediaDto {
  id: number
  mediaType: PortfolioMediaType
  mediaUrl: string
  caption: string | null
  displayOrder: number
}

export interface CurrentCvDto {
  id: number
  originalFileName: string | null
  uploadedAtUtc: string
}

export interface ProfileWorkspaceDto {
  jobSeekerId: string
  displayName: string | null
  avatarUrl: string | null
  address: string | null
  location: ProfileLocationDto
  selfIntroduction: string | null
  skills: ProfileSkillDto[]
  portfolioMedia: PortfolioMediaDto[]
  currentCv: CurrentCvDto | null
  workExperiences: WorkExperienceDto[]
}

export interface PublicProfilePreviewDto {
  workExperiences: ProfileWorkExperienceDto[]
  displayName: string | null
  avatarUrl: string | null
  selfIntroduction: string | null
  skills: ProfileSkillDto[]
  portfolioMedia: PortfolioMediaDto[]
}

export interface SelfIntroductionDto {
  selfIntroduction: string | null
}

export interface SkillOptionDto {
  skillId: number
  name: string
  description: string | null
}

export interface CvAccessDto {
  accessUrl: string
  expiresAtUtc: string
}

export interface UpdateSelfIntroductionPayload {
  selfIntroduction: string | null
}

export interface UpdateProfileSkillItemInput {
  skillId: number
  proficiencyLevel?: ProficiencyLevel | null
}

export interface UpdateProfileSkillsPayload {
  skills: UpdateProfileSkillItemInput[]
}

export interface UploadPortfolioMediaPayload {
  file: File
  mediaType: Extract<PortfolioMediaType, "IMAGE" | "VIDEO">
  caption?: string | null
  idempotencyKey?: string
}

export interface AddPortfolioLinkPayload {
  url: string
  caption?: string | null
  idempotencyKey?: string
}

export interface ReorderPortfolioMediaPayload {
  orderedMediaIds: number[]
}

export function normalizeProficiencyLevel(raw?: string | number | null): ProficiencyLevel | null {
  if (raw === null || raw === undefined || raw === "") return null
  if (raw === 0) return "BEGINNER"
  if (raw === 1) return "INTERMEDIATE"
  if (raw === 2) return "ADVANCED"

  const norm = String(raw).trim().toUpperCase()
  if (norm === "BEGINNER" || norm === "0") return "BEGINNER"
  if (norm === "INTERMEDIATE" || norm === "1") return "INTERMEDIATE"
  if (norm === "ADVANCED" || norm === "2") return "ADVANCED"
  return null
}

export function mapProficiencyLevelToBackendEnum(level?: ProficiencyLevel | number | null): number | null {
  if (level === null || level === undefined) return null
  if (typeof level === "number") return level
  const norm = level.trim().toUpperCase()
  if (norm === "BEGINNER") return 0
  if (norm === "INTERMEDIATE") return 1
  if (norm === "ADVANCED") return 2
  return null
}

export function normalizePortfolioMediaType(raw?: string | number | null): PortfolioMediaType {
  if (raw === 1) return "VIDEO"
  if (raw === 2) return "LINK"
  const norm = String(raw || "").trim().toUpperCase()
  if (norm === "VIDEO" || norm === "1") return "VIDEO"
  if (norm === "LINK" || norm === "2") return "LINK"
  return "IMAGE"
}

export function mapPortfolioMediaTypeToBackendEnum(mediaType: PortfolioMediaType | number): number {
  if (typeof mediaType === "number") return mediaType
  const norm = mediaType.trim().toUpperCase()
  if (norm === "VIDEO") return 1
  if (norm === "LINK") return 2
  return 0
}

function normalizeSkillDto(raw: any): ProfileSkillDto {
  return {
    skillId: Number(raw.skillId),
    name: raw.name ?? "",
    proficiencyLevel: normalizeProficiencyLevel(raw.proficiencyLevel),
  }
}

function normalizePortfolioMediaDto(raw: any): PortfolioMediaDto {
  return {
    id: Number(raw.id),
    mediaType: normalizePortfolioMediaType(raw.mediaType),
    mediaUrl: raw.mediaUrl ?? "",
    caption: raw.caption ?? null,
    displayOrder: Number(raw.displayOrder ?? 0),
  }
}

function normalizeCurrentCvDto(raw: any): CurrentCvDto | null {
  if (!raw) return null
  return {
    id: Number(raw.id),
    originalFileName: raw.originalFileName ?? null,
    uploadedAtUtc: raw.uploadedAtUtc ?? "",
  }
}

export const jobSeekersApi = {
  /**
   * 04.01 — Xem không gian hồ sơ nghề nghiệp tổng hợp của Job Seeker hiện tại (UC-29)
   */
  async getMyProfile(): Promise<ProfileWorkspaceDto> {
    const { data } = await apiClient.get<any>("/job-seekers/me/profile")
    return {
      jobSeekerId: data.jobSeekerId,
      displayName: data.displayName ?? null,
      avatarUrl: data.avatarUrl ?? null,
      address: data.address ?? null,
      location: {
        latitude: Number(data.location?.latitude ?? 0),
        longitude: Number(data.location?.longitude ?? 0),
      },
      selfIntroduction: data.selfIntroduction ?? null,
      skills: Array.isArray(data.skills) ? data.skills.map(normalizeSkillDto) : [],
      portfolioMedia: Array.isArray(data.portfolioMedia)
        ? data.portfolioMedia.map(normalizePortfolioMediaDto)
        : [],
      currentCv: normalizeCurrentCvDto(data.currentCv),
      workExperiences: Array.isArray(data.workExperiences) ? data.workExperiences.map(normalizeWorkExperience) : [],
    }
  },

  /**
   * 04.02 — Cập nhật phần giới thiệu bản thân (UC-30, tối đa 1000 ký tự)
   */
  async updateSelfIntroduction(payload: UpdateSelfIntroductionPayload): Promise<SelfIntroductionDto> {
    const { data } = await apiClient.put<SelfIntroductionDto>(
      "/job-seekers/me/profile/self-introduction",
      {
        selfIntroduction: payload.selfIntroduction,
      },
    )
    return {
      selfIntroduction: data.selfIntroduction ?? null,
    }
  },

  /**
   * 04.03 — Tải tệp Ảnh / Video lên Portfolio Media (UC-32)
   */
  async uploadPortfolioMediaFile(payload: UploadPortfolioMediaPayload): Promise<PortfolioMediaDto> {
    const formData = new FormData()
    formData.append("file", payload.file)
    formData.append("mediaType", String(mapPortfolioMediaTypeToBackendEnum(payload.mediaType)))
    if (payload.caption !== undefined && payload.caption !== null) {
      formData.append("caption", payload.caption)
    }

    const headers: Record<string, string> = {
      "Content-Type": "multipart/form-data",
    }
    if (payload.idempotencyKey) {
      headers["Idempotency-Key"] = payload.idempotencyKey
    }

    const { data } = await apiClient.post<any>(
      "/job-seekers/me/profile/portfolio-media/files",
      formData,
      {
        headers,
        timeout: 60000,
      },
    )
    return normalizePortfolioMediaDto(data)
  },

  /**
   * 04.03 — Thêm liên kết ngoài (GitHub, Behance, Drive...) vào Portfolio Media (UC-32)
   */
  async addPortfolioLink(payload: AddPortfolioLinkPayload): Promise<PortfolioMediaDto> {
    const { data } = await apiClient.post<any>(
      "/job-seekers/me/profile/portfolio-media/links",
      {
        url: payload.url,
        caption: payload.caption ?? null,
      },
      payload.idempotencyKey
        ? { headers: { "Idempotency-Key": payload.idempotencyKey } }
        : undefined,
    )
    return normalizePortfolioMediaDto(data)
  },

  /**
   * 04.03 — Thay đổi thứ tự hiển thị danh sách Portfolio Media (UC-32)
   */
  async reorderPortfolioMedia(payload: ReorderPortfolioMediaPayload): Promise<PortfolioMediaDto[]> {
    const { data } = await apiClient.put<any[]>("/job-seekers/me/profile/portfolio-media/order", {
      orderedMediaIds: payload.orderedMediaIds,
    })
    return Array.isArray(data) ? data.map(normalizePortfolioMediaDto) : []
  },

  /**
   * 04.03 — Xóa một mục khỏi Portfolio Media (UC-32)
   */
  async deletePortfolioMedia(mediaId: number): Promise<void> {
    await apiClient.delete(`/job-seekers/me/profile/portfolio-media/${mediaId}`)
  },

  /**
   * 04.04 — Lấy danh mục kỹ năng khả dụng trên hệ thống (UC-31)
   */
  async getSkillOptions(): Promise<SkillOptionDto[]> {
    const { data } = await apiClient.get<SkillOptionDto[]>("/job-seekers/me/profile/skills/options")
    return Array.isArray(data)
      ? data.map((item) => ({
          skillId: Number(item.skillId),
          name: item.name ?? "",
          description: item.description ?? null,
        }))
      : []
  },

  /**
   * 04.04 — Thay thế danh sách kỹ năng và mức độ thành thạo của Job Seeker (UC-31)
   */
  async updateMySkills(payload: UpdateProfileSkillsPayload): Promise<ProfileSkillDto[]> {
    const { data } = await apiClient.put<any[]>("/job-seekers/me/profile/skills", {
      skills: payload.skills.map((item) => ({
        skillId: item.skillId,
        proficiencyLevel: mapProficiencyLevelToBackendEnum(item.proficiencyLevel),
      })),
    })
    return Array.isArray(data) ? data.map(normalizeSkillDto) : []
  },

  /**
   * 04.06 — Xem trước hồ sơ nghề nghiệp của tài khoản hiện tại (UC-33)
   */
  async getMyPublicProfilePreview(): Promise<PublicProfilePreviewDto> {
    const { data } = await apiClient.get<any>("/job-seekers/me/profile/preview")
    return {
      workExperiences: Array.isArray(data.workExperiences) ? data.workExperiences.map(normalizeProfileWorkExperience) : [],
      displayName: data.displayName ?? null,
      avatarUrl: data.avatarUrl ?? null,
      selfIntroduction: data.selfIntroduction ?? null,
      skills: Array.isArray(data.skills) ? data.skills.map(normalizeSkillDto) : [],
      portfolioMedia: Array.isArray(data.portfolioMedia)
        ? data.portfolioMedia.map(normalizePortfolioMediaDto)
        : [],
    }
  },

  /**
   * 04.08 — Xem thông tin tệp CV hiện tại của Job Seeker (UC-35)
   */
  async getCurrentCv(): Promise<CurrentCvDto> {
    const { data } = await apiClient.get<any>("/job-seekers/me/profile/cv")
    return normalizeCurrentCvDto(data)!
  },

  /**
   * 04.08 — Lấy đường dẫn truy cập được ký số có thời hạn (Signed URL) để Xem hoặc Tải xuống CV (UC-36)
   */
  async getCurrentCvAccess(download: boolean = false): Promise<CvAccessDto> {
    const { data } = await apiClient.get<CvAccessDto>("/job-seekers/me/profile/cv/access", {
      params: { download },
    })
    return data
  },

  /**
   * 04.09 — Tải mới hoặc thay thế CV PDF hiện hành (UC-37, UC-39)
   */
  async uploadMyCv(file: File): Promise<CurrentCvDto> {
    const formData = new FormData()
    formData.append("file", file)

    const { data } = await apiClient.put<any>("/job-seekers/me/profile/cv", formData, {
      headers: {
        "Content-Type": "multipart/form-data",
      },
      timeout: 60000,
    })
    return normalizeCurrentCvDto(data)!
  },

  /**
   * 04.10 — Xóa CV hiện hành khỏi hồ sơ (UC-38)
   */
  async deleteMyCv(): Promise<void> {
    await apiClient.delete("/job-seekers/me/profile/cv")
  },

  /**
   * Cập nhật địa chỉ sinh sống và tọa độ của sinh viên (dùng cho thuật toán Matching)
   */
  async updateAddress(payload: {
    address: string
    latitude?: number
    longitude?: number
  }): Promise<{ address: string; latitude: number; longitude: number }> {
    const { data } = await apiClient.put<{ address: string; latitude: number; longitude: number }>(
      "/job-seekers/address",
      payload,
    )
    return data
  },

  /**
   * Xem danh sách đánh giá từ Nhà tuyển dụng & chỉ số uy tín của JobSeeker hiện tại
   */
  async getMyReviews(params?: {
    pageNumber?: number
    pageSize?: number
    statusFilter?: "ALL" | "VISIBLE" | "DISPUTED" | "HIDDEN"
  }): Promise<MyReviewsResponseDto> {
    const { data } = await apiClient.get<MyReviewsResponseDto>("/job-seekers/me/reviews", {
      params: {
        pageNumber: params?.pageNumber ?? 1,
        pageSize: params?.pageSize ?? 20,
        statusFilter: params?.statusFilter ?? "ALL",
      },
    })
    return data
  },
}

export interface MyReviewsSummaryDto {
  averageRating?: number | null
  totalReviewsCount: number
  isEligibleForAiScreening: boolean
  completedCountAllTime: number
  noShowCountLast12Months: number
  visibleCount: number
  disputedCount: number
  hiddenCount: number
}

export interface MyReviewItemDto {
  reviewId: number
  applicationId: number
  jobId: number
  jobTitle: string
  jobType: number | string
  isRemote: boolean
  companyName: string
  companyLogoUrl?: string | null
  isCompanyVerified: boolean
  rating: number
  comment?: string | null
  createdAtUtc: string
  isHidden: boolean
  disputeStatus: "NONE" | "PENDING" | "IN_REVIEW" | "REJECTED" | "RESOLVED"
  disputeReportId?: number | null
  disputeResolutionNote?: string | null
  canReport: boolean
}

export interface MyReviewsResponseDto {
  summary: MyReviewsSummaryDto
  pageNumber: number
  pageSize: number
  hasMore: boolean
  items: MyReviewItemDto[]
}
