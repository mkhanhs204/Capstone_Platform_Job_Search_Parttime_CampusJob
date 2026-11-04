import { apiClient } from "./client"

export interface ApplicationDto {
  id: number
  jobSeekerId: string
  jobId: number
  jobTimeSlotId: number
  jobTitle: string
  companyName: string
  workDate: string
  startTime: string
  endTime: string
  salaryPerHour: number
  status: "Pending" | "Offered" | "Confirmed" | "Completed" | "Rejected" | "NoShow" | "Withdrawn" | string
  createdAtUtc: string
  offerExpiresAtUtc?: string | null
}

export interface ApplicationDetailDto {
  id: number
  jobSeekerId: string
  jobTimeSlotId: number
  jobTitle: string
  workDate: string
  startTime: string
  endTime: string
  salaryPerHour: number
  status: string
  createdAtUtc: string
}

export interface ApplyForShiftPayload {
  jobSeekerId: string
  jobTimeSlotId: number
  coverNote?: string | null
}

export const applicationsApi = {
  async apply(payload: ApplyForShiftPayload): Promise<number> {
    const { data } = await apiClient.post<number>("/applications", payload)
    return data
  },

  async getMyApplications(jobSeekerId: string): Promise<ApplicationDto[]> {
    const { data } = await apiClient.get<ApplicationDto[]>("/applications/my-applications", {
      params: { jobSeekerId },
    })
    return data
  },

  async getDetail(id: number): Promise<ApplicationDetailDto> {
    const { data } = await apiClient.get<ApplicationDetailDto>(`/applications/${id}`)
    return data
  },

  async withdraw(id: number, jobSeekerId: string): Promise<void> {
    await apiClient.post(`/applications/${id}/withdraw`, null, {
      params: { jobSeekerId },
    })
  },

  async acceptOffer(applicationId: number): Promise<void> {
    await apiClient.post(`/offers/${applicationId}/accept`)
  },

  async rejectOffer(applicationId: number): Promise<void> {
    await apiClient.post(`/offers/${applicationId}/reject`)
  },
}
