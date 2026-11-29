import { apiClient } from "./client"

export type Role = "seeker" | "recruiter" | "admin" | "manager"

export interface UserAuthDto {
  id: string

  username: string

  email: string

  fullName?: string

  role: "JOBSEEKER" | "RECRUITER" | "MANAGER" | "ADMIN" | string

  accountStatus: "PENDING_VERIFICATION" | "ACTIVE" | "SUSPENDED" | "BLOCKED" | "DEACTIVATED" | string

  avatarUrl?: string

  phoneNumber?: string
}

export interface AuthTokensResultDto {
  accessToken: string

  refreshToken?: string

  expiresInSeconds: number

  user: UserAuthDto
}

export interface RegisterRequest {
  fullName: string

  username: string

  email: string

  phoneNumber?: string

  accountType?: "JOBSEEKER" | "RECRUITER"

  companyName?: string

  password: string

  confirmPassword: string

  agreeTerms: boolean
}

export interface RegisterResultDto {
  userId: string

  email: string

  accountStatus: string

  message: string
}

export interface LoginRequest {
  email?: string
  username?: string
  usernameOrEmail?: string
  password: string

  clientType?: "WEB" | "MOBILE"
}

export interface GoogleChallenge {
  clientId: string

  nonce: string

  expiresAtUtc: string
}

export type GoogleSignInResult = {
  status: "AUTHENTICATED"
  session: AuthTokensResultDto
} | {
  status: "REGISTER_REQUIRED" | "LINK_REQUIRED"
  ticket: string
  email: string
  fullName?: string
  expiresAtUtc: string
} | { status: "VERIFY_EMAIL" ; email: string }

export interface CompleteGoogleSignInRequest {
  ticket: string

  fullName?: string

  username?: string

  phoneNumber?: string

  accountType?: RegisterRequest["accountType"]

  companyName?: string

  agreeTerms?: boolean

  password?: string

  clientType?: "WEB" | "MOBILE"
}

export interface VerifyEmailOtpRequest {
  email: string

  otpCode: string
}

export interface ResendOtpRequest {
  email: string
}

export interface ForgotPasswordRequest {
  email: string
}

export interface ResetPasswordRequest {
  email: string

  otpCode: string

  newPassword: string

  confirmNewPassword: string
}

export interface ChangePasswordRequest {
  currentPassword: string
  newPassword: string
  confirmNewPassword: string
  staySignedIn?: boolean
}

export interface ChangePasswordResponse {
  message: string
  stayedSignedIn: boolean
  accessToken?: string
  refreshToken?: string
  expiresInSeconds?: number
}

export interface UserProfileDto {
  id: string

  username: string

  email: string

  fullName?: string

  phoneNumber?: string

  dateOfBirth?: string

  gender?: string

  role: string

  accountStatus: string

  avatarUrl?: string

  isEmailConfirmed: boolean

  isIdentityVerified?: boolean
}

/**
 * Maps backend string role (JOBSEEKER, RECRUITER, MANAGER, ADMIN)
 * to frontend Role union ('seeker' | 'recruiter' | 'manager' | 'admin').
 */

export function mapBackendRoleToFrontend(backendRole?: string): Role {
  const norm = (backendRole || "").toUpperCase().trim()

  if (norm === "RECRUITER") return "recruiter"

  if (norm === "MANAGER") return "manager"

  if (norm === "ADMIN") return "admin"

  return "seeker"
}

export const authApi = {
  async googleChallenge(signal?: AbortSignal): Promise<GoogleChallenge> {
    return (
      await apiClient.post<GoogleChallenge>("/auth/google/challenge", {}, {
        signal,
      })
    ).data
  },

  async googleLogin(
    idToken: string,
    clientType: "WEB" | "MOBILE" = "WEB",
  ): Promise<GoogleSignInResult> {
    return (
      await apiClient.post<GoogleSignInResult>("/auth/google/login", {
        idToken,
        clientType,
      })
    ).data
  },

  async completeGoogleLogin(
    payload: CompleteGoogleSignInRequest,
  ): Promise<GoogleSignInResult> {
    return (
      await apiClient.post<GoogleSignInResult>("/auth/google/complete", payload)
    ).data
  },

  /**
   * Đăng nhập tài khoản bằng Email và Mật khẩu (UC-03)
   */

  async login(payload: LoginRequest): Promise<AuthTokensResultDto> {
    const identifier = payload.usernameOrEmail || payload.email || payload.username || ""
    const res = await apiClient.post<AuthTokensResultDto>("/Auth/login", {
      email: identifier,
      usernameOrEmail: identifier,
      username: identifier,
      password: payload.password,

      clientType: payload.clientType || "WEB",
    })

    return res.data
  },

  /**
   * Đăng ký tài khoản mới (UC-01)
   */

  async register(payload: RegisterRequest): Promise<RegisterResultDto> {
    const res = await apiClient.post<RegisterResultDto>(
      "/Auth/register",
      payload,
    )

    return res.data
  },

  /**
   * Xác thực mã OTP qua Email sau khi đăng ký (UC-02)
   */

  async verifyEmailOtp(payload: VerifyEmailOtpRequest): Promise<{
    message: string
  }> {
    const res = await apiClient.post<{ message: string }>(
      "/Auth/verify-email",
      payload,
    )

    return res.data
  },

  /**
   * Gửi lại mã OTP qua Email
   */

  async resendOtp(payload: ResendOtpRequest): Promise<{ message: string }> {
    const res = await apiClient.post<{ message: string }>(
      "/Auth/resend-otp",
      payload,
    )

    return res.data
  },

  /**
   * Yêu cầu đặt lại mật khẩu qua Email (UC-06)
   */

  async forgotPassword(payload: ForgotPasswordRequest): Promise<{
    message: string
  }> {
    const res = await apiClient.post<{ message: string }>(
      "/Auth/forgot-password",
      payload,
    )

    return res.data
  },

  /**
   * Xác nhận đặt lại mật khẩu mới với mã OTP (UC-07)
   */

  async resetPassword(payload: ResetPasswordRequest): Promise<{
    message: string
  }> {
    const res = await apiClient.post<{ message: string }>(
      "/Auth/reset-password",
      payload,
    )

    return res.data
  },

  /**
   * Đổi mật khẩu tài khoản khi đang đăng nhập
   */

  async changePassword(payload: ChangePasswordRequest): Promise<ChangePasswordResponse> {
    const res = await apiClient.post<ChangePasswordResponse>(
      "/Auth/change-password",
      payload,
    )

    return res.data
  },

  /**
   * Làm mới Access Token bằng Refresh Token (UC-05)
   */

  async refreshToken(refreshToken?: string): Promise<AuthTokensResultDto> {
    const res = await apiClient.post<AuthTokensResultDto>(
      "/Auth/refresh-token",
      {
        refreshToken,
      },
    )

    return res.data
  },

  /**
   * Đăng xuất khỏi hệ thống (UC-04)
   */

  async logout(accessToken?: string): Promise<{ message: string }> {
    try {
      const config = {
        ...(accessToken
          ? { headers: { Authorization: `Bearer ${accessToken}` } }
          : {}),
        _retry: true,
      } as any
      const res = await apiClient.post<{ message: string }>("/Auth/logout", undefined, config)

      return res.data
    } catch {
      return { message: "Logged out" }
    }
  },

  /**
   * Lấy thông tin hồ sơ người dùng hiện tại (UC-10)
   */

  async getMyProfile(signal?: AbortSignal): Promise<UserProfileDto> {
    const res = await apiClient.get<UserProfileDto>("/Account/profile", {
      signal,
    })
    if (res.data && res.data.gender !== undefined && res.data.gender !== null) {
      const g = res.data.gender as any
      if (g === 1 || g === "1" || g === "FEMALE" || g === "Female") res.data.gender = "Female" as any
      else if (g === 2 || g === "2" || g === "OTHER" || g === "Other") res.data.gender = "Other" as any
      else res.data.gender = "Male" as any
    }

    return res.data
  },

  /**
   * Cập nhật thông tin cơ bản (Họ tên, Số điện thoại, Ngày sinh, Giới tính) (UC-11)
   */

  async updateProfile(payload: {
    fullName?: string

    phoneNumber?: string

    dateOfBirth?: string

    gender?: any
  }): Promise<UserProfileDto> {
    const body: Record<string, any> = { ...payload }
    if (body.gender !== undefined && body.gender !== null) {
      const g = body.gender
      if (g === "Female" || g === "FEMALE" || g === 1 || g === "1") body.gender = 1
      else if (g === "Other" || g === "OTHER" || g === 2 || g === "2") body.gender = 2
      else body.gender = 0
    }
    const res = await apiClient.put<UserProfileDto>("/Account/profile", body)
    if (res.data && res.data.gender !== undefined && res.data.gender !== null) {
      const g = res.data.gender as any
      if (g === 1 || g === "1" || g === "FEMALE" || g === "Female") res.data.gender = "Female" as any
      else if (g === 2 || g === "2" || g === "OTHER" || g === "Other") res.data.gender = "Other" as any
      else res.data.gender = "Male" as any
    }

    return res.data
  },

  /**
   * Tải lên ảnh đại diện Avatar (UC-11)
   */

  async uploadAvatar(file: File): Promise<{
    avatarUrl: string
    message: string
  }> {
    const formData = new FormData()

    formData.append("file", file)

    const res = await apiClient.post<{ avatarUrl: string ; message: string }>(
      "/Account/avatar",
      formData,
      {
        headers: { "Content-Type": "multipart/form-data" },
      },
    )

    return res.data
  },
}
