import { apiClient } from "./client"

export type UserAccountRole = "JOBSEEKER" | "RECRUITER" | "MANAGER"
export type UserAccountStatus = "PENDING_VERIFICATION" | "ACTIVE" | "SUSPENDED" | "BLOCKED" | "DEACTIVATED"
export type UserGender = "MALE" | "FEMALE" | "OTHER"

export interface UserAccountDto {
  id: string
  username: string
  fullName: string | null
  email: string
  role: UserAccountRole | string
  accountStatus: UserAccountStatus | string
  createdAtUtc: string
}

export interface UserAccountDetailDto {
  id: string
  username: string
  email: string
  fullName: string | null
  phoneNumber: string | null
  dateOfBirth: string | null
  gender: UserGender | string | null
  avatarUrl: string | null
  role: UserAccountRole | string
  accountStatus: UserAccountStatus | string
  emailVerifiedAtUtc: string | null
  createdAtUtc: string
  updatedAtUtc: string
}

export interface UserAccountsPageDto {
  items: UserAccountDto[]
  pageNumber: number
  pageSize: number
  totalCount: number
  totalPages: number
  hasPreviousPage: boolean
  hasNextPage: boolean
}

export interface GetUserAccountsParams {
  search?: string
  role?: string
  status?: string
  pageNumber?: number
  pageSize?: number
}

export interface CreateUserAccountPayload {
  username: string
  email: string
  fullName: string
  password: string
  role: UserAccountRole
  phoneNumber?: string | null
}

export interface UpdateUserAccountPayload {
  username: string
  email: string
  fullName: string
  phoneNumber?: string | null
  dateOfBirth?: string | null
  gender?: UserGender | "" | null
}

export interface UpdateUserAccountStatusPayload {
  status: UserAccountStatus
  reason: string
}

export function normalizeUserRole(raw?: string | null): UserAccountRole {
  const norm = (raw || "").trim().toUpperCase()
  if (norm === "RECRUITER") return "RECRUITER"
  if (norm === "MANAGER") return "MANAGER"
  return "JOBSEEKER"
}

export function normalizeUserStatus(raw?: string | null): UserAccountStatus {
  const norm = (raw || "").trim().toUpperCase()
  if (
    norm === "PENDING_VERIFICATION" ||
    norm === "ACTIVE" ||
    norm === "SUSPENDED" ||
    norm === "BLOCKED" ||
    norm === "DEACTIVATED"
  ) {
    return norm
  }
  return "ACTIVE"
}

export function formatUtcDateVi(iso?: string | null): string {
  if (!iso) return "—"
  const d = new Date(iso)
  if (Number.isNaN(d.getTime())) return iso
  return d.toLocaleDateString("vi-VN", {
    day: "2-digit",
    month: "2-digit",
    year: "numeric",
  })
}

export function formatUtcDateTimeVi(iso?: string | null): string {
  if (!iso) return "—"
  const d = new Date(iso)
  if (Number.isNaN(d.getTime())) return iso
  return `${d.toLocaleDateString("vi-VN", {
    day: "2-digit",
    month: "2-digit",
    year: "numeric",
  })} ${d.toLocaleTimeString("vi-VN", {
    hour: "2-digit",
    minute: "2-digit",
  })}`
}

function mapGenderToBackendEnum(gender?: string | null): number | null {
  const norm = (gender || "").trim().toUpperCase()
  if (norm === "MALE") return 0
  if (norm === "FEMALE") return 1
  if (norm === "OTHER") return 2
  return null
}

export const usersApi = {
  /**
   * Lấy danh sách tài khoản người dùng (phân trang, tìm kiếm, lọc theo vai trò & trạng thái)
   */
  async getUsers(params: GetUserAccountsParams = {}): Promise<UserAccountsPageDto> {
    const query: Record<string, string | number> = {
      pageNumber: params.pageNumber ?? 1,
      pageSize: params.pageSize ?? 20,
    }
    if (params.search?.trim()) query.search = params.search.trim()
    if (params.role?.trim()) query.role = params.role.trim().toUpperCase()
    if (params.status?.trim()) query.status = params.status.trim().toUpperCase()

    const { data } = await apiClient.get<UserAccountsPageDto>("/users", { params: query })
    return data
  },

  /**
   * Xem chi tiết một tài khoản người dùng
   */
  async getUserDetail(id: string): Promise<UserAccountDetailDto> {
    const { data } = await apiClient.get<UserAccountDetailDto>(`/users/${encodeURIComponent(id)}`)
    return data
  },

  /**
   * Tạo tài khoản người dùng mới (dành cho System Admin)
   */
  async createUser(
    payload: CreateUserAccountPayload,
  ): Promise<{ id: string; message: string; accountStatus?: string; verificationEmailSent?: boolean }> {
    const { data } = await apiClient.post<{
      id: string
      message: string
      accountStatus?: string
      verificationEmailSent?: boolean
    }>("/users", {
      username: payload.username.trim(),
      email: payload.email.trim(),
      fullName: payload.fullName.trim(),
      password: payload.password,
      role: payload.role,
      phoneNumber: payload.phoneNumber?.trim() || null,
    })
    return data
  },

  /**
   * Cập nhật thông tin tài khoản người dùng (dành cho System Admin)
   */
  async updateUser(id: string, payload: UpdateUserAccountPayload): Promise<void> {
    await apiClient.put(`/users/${encodeURIComponent(id)}`, {
      userId: id,
      username: payload.username.trim(),
      email: payload.email.trim(),
      fullName: payload.fullName.trim(),
      phoneNumber: payload.phoneNumber?.trim() || null,
      dateOfBirth: payload.dateOfBirth || null,
      gender: mapGenderToBackendEnum(payload.gender),
    })
  },

  /**
   * Thay đổi trạng thái tài khoản người dùng (ACTIVE, SUSPENDED, BLOCKED, DEACTIVATED)
   */
  async updateUserStatus(id: string, payload: UpdateUserAccountStatusPayload): Promise<void> {
    await apiClient.patch(`/users/${encodeURIComponent(id)}/status`, {
      userId: id,
      status: payload.status,
      reason: payload.reason.trim(),
    })
  },
}

