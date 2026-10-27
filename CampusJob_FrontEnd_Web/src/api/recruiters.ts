import { apiClient } from "./client"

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

export const recruitersApi = {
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
}
