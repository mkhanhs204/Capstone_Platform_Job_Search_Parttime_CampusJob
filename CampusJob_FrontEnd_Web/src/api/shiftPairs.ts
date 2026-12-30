import { apiClient } from "./client"

/** Ghép hai đơn ứng tuyển thành cặp ca. Không lời gọi nào ở đây đổi trạng thái đơn. */
export interface CreateShiftPairRequest {
  primaryApplicationId: number
  secondaryApplicationId: number
  restMinutes: number
  /** Giờ phải xuất phát theo giờ Việt Nam, không có múi giờ. */
  primaryLeaveAtLocal?: string | null
  secondaryLeaveAtLocal?: string | null
}

export type PairSituation =
  | "FIRST_ENDED"
  | "SECOND_ENDED"
  | "FIRST_CONFIRMED"
  | "SECOND_CONFIRMED"
  | "BOTH_OFFERED"
  | "SECOND_OFFER_FIRST_PENDING"
  | "FIRST_OFFER_SECOND_PENDING"
  | "BOTH_PENDING"

export interface OfferPairItemDto {
  pairId: number
  situation: PairSituation
  otherApplicationId: number
  otherJobTitle: string
  otherCompanyName: string
  otherStatus: string
  otherDeadlineUtc?: string | null
  leaveAtUtc?: string | null
  reminderEnabled: boolean
  restMinutes: number
  travelMin?: number | null
  travelFits?: boolean | null
  /** Đơn đang mở là ca 1 của cặp này. Một đơn có thể là ca 1 của cặp này và ca 2 của cặp khác. */
  isPrimary: boolean
}

export interface OfferPairContextDto {
  applicationId: number
  role: "PRIMARY" | "SECONDARY" | "NONE"
  effectiveDeadlineUtc?: string | null
  pairs: OfferPairItemDto[]
}

export const shiftPairsApi = {
  async create(body: CreateShiftPairRequest): Promise<void> {
    await apiClient.post("/job-seekers/me/shift-pairs", body)
  },

  async getPairContext(applicationId: number, signal?: AbortSignal): Promise<OfferPairContextDto> {
    const { data } = await apiClient.get<OfferPairContextDto>(`/offers/${applicationId}/pair-context`, { signal })
    return { ...data, pairs: Array.isArray(data?.pairs) ? data.pairs : [] }
  },

  async setReminder(applicationId: number, enabled: boolean): Promise<void> {
    await apiClient.put(`/offers/${applicationId}/reminder`, { enabled })
  },
}
