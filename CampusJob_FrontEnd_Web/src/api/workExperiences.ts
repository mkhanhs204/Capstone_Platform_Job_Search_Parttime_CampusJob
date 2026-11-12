import { apiClient } from "./client"

export const employmentTypes = [
  "FULL_TIME",
  "PART_TIME",
  "INTERNSHIP",
  "VOLUNTEER",
  "OTHER",
] as const
export type EmploymentType = typeof employmentTypes[number]
export const employmentLabels: Record<EmploymentType, string> = {
  FULL_TIME: "Toàn thời gian",
  PART_TIME: "Bán thời gian",
  INTERNSHIP: "Thực tập",
  VOLUNTEER: "Tình nguyện",
  OTHER: "Khác",
}
export interface WorkExperienceEvidenceDto {
  id: number
  originalFileName: string
  contentType: string
  uploadedAtUtc: string
}
export interface ProfileWorkExperienceDto {
  id: number
  role: string
  organization: string
  employmentType: EmploymentType
  startDate: string
  endDate: string | null
  isCurrent: boolean
  recurringShift: string | null
  description: string | null
  evidence: WorkExperienceEvidenceDto[]
}
export interface WorkExperienceDto extends ProfileWorkExperienceDto {
  version: string
  createdAtUtc: string
  updatedAtUtc: string
}
export type WorkExperienceInput = Omit<ProfileWorkExperienceDto, "id" | "evidence">
export interface EvidenceAccessDto {
  accessUrl: string
  expiresAtUtc: string
}
export function normalizeEmploymentType(raw: unknown): EmploymentType {
  const text = String(raw)
    .replace(/[_\s-]/g, "")
    .toUpperCase()
  const index = employmentTypes.findIndex(
    (type, i) => text === String(i) || text === type.replace(/_/g, ""),
  )
  if (index < 0)
    throw new Error("Loại công việc trả về không hợp lệ. Vui lòng tải lại.")
  return employmentTypes[index]
}
export function normalizeProfileWorkExperience(
  raw: any,
): ProfileWorkExperienceDto {
  return {
    id: Number(raw.id),
    role: raw.role ?? "",
    organization: raw.organization ?? "",
    employmentType: normalizeEmploymentType(raw.employmentType),
    startDate: raw.startDate ?? "",
    endDate: raw.endDate ?? null,
    isCurrent: Boolean(raw.isCurrent),
    recurringShift: raw.recurringShift ?? null,
    description: raw.description ?? null,
    evidence: Array.isArray(raw.evidence)
      ? raw.evidence.map((e: any) => ({
          id: Number(e.id),
          originalFileName: e.originalFileName ?? "Ảnh bằng chứng",
          contentType: e.contentType ?? "",
          uploadedAtUtc: e.uploadedAtUtc ?? "",
        }))
      : [],
  }
}
export function normalizeWorkExperience(raw: any): WorkExperienceDto {
  return {
    ...normalizeProfileWorkExperience(raw),
    version: raw.version ?? "",
    createdAtUtc: raw.createdAtUtc ?? "",
    updatedAtUtc: raw.updatedAtUtc ?? "",
  }
}
const base = "/job-seekers/me/profile/work-experiences"
const session = () => ({
  expectedAccessToken: localStorage.getItem("cjs_access_token"),
})
function input(payload: WorkExperienceInput) {
  return {
    role: payload.role.trim(),
    organization: payload.organization.trim(),
    employmentType: employmentTypes.indexOf(
      normalizeEmploymentType(payload.employmentType),
    ),
    startDate: payload.startDate,
    endDate: payload.isCurrent ? null : payload.endDate,
    isCurrent: payload.isCurrent,
    recurringShift: payload.recurringShift?.trim() || null,
    description: payload.description?.trim() || null,
  }
}
export const workExperiencesApi = {
  async list(): Promise<WorkExperienceDto[]> {
    const items: WorkExperienceDto[] = []
    const scope = session()
    for (let pageNumber = 1; ; pageNumber++) {
      const { data, config } = await apiClient.get<any>(base, {
        ...scope,
        params: { pageNumber, pageSize: 100 },
      })
      scope.expectedAccessToken =
        config.expectedAccessToken ?? scope.expectedAccessToken
      if (!Array.isArray(data.items))
        throw new Error(
          "Không đọc được danh sách kinh nghiệm. Vui lòng thử lại.",
        )
      items.push(...data.items.map(normalizeWorkExperience))
      if (!data.hasNextPage) return items
      if (data.items.length === 0)
        throw new Error("Không tải được trang kinh nghiệm tiếp theo.")
    }
  },
  async create(payload: WorkExperienceInput) {
    return normalizeWorkExperience(
      (await apiClient.post(base, input(payload), session())).data,
    )
  },
  async update(id: number, payload: WorkExperienceInput, version: string) {
    return normalizeWorkExperience(
      (
        await apiClient.put(
          `${base}/${id}`,
          { ...input(payload), version },
          session(),
        )
      ).data,
    )
  },
  async remove(id: number, version: string): Promise<void> {
    await apiClient.delete(`${base}/${id}`, {
      ...session(),
      params: { version },
    })
  },
  async upload(id: number, file: File, version: string) {
    const form = new FormData()
    form.append("file", file)
    form.append("version", version)
    return normalizeWorkExperience(
      (
        await apiClient.post(`${base}/${id}/evidence`, form, {
          ...session(),
          headers: { "Content-Type": "multipart/form-data" },
          timeout: 60000,
        })
      ).data,
    )
  },
  async removeEvidence(id: number, evidenceId: number, version: string) {
    return normalizeWorkExperience(
      (
        await apiClient.delete(`${base}/${id}/evidence/${evidenceId}`, {
          ...session(),
          params: { version },
        })
      ).data,
    )
  },
  async access(id: number, evidenceId: number): Promise<EvidenceAccessDto> {
    return (
      await apiClient.get(
        `${base}/${id}/evidence/${evidenceId}/access`,
        session(),
      )
    ).data
  },
  async candidateAccess(
    jobId: number,
    applicationId: number,
    id: number,
    evidenceId: number,
  ): Promise<EvidenceAccessDto> {
    return (
      await apiClient.get(
        `/jobs/${jobId}/applications/${applicationId}/work-experiences/${id}/evidence/${evidenceId}/access`,
        session(),
      )
    ).data
  },
}
