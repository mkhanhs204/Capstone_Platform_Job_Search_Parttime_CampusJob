import axios, { type AxiosError } from "axios"
import { localizeErrorCode, localizeErrorText } from "./errorMessages"

declare module "axios" {
  interface AxiosRequestConfig { expectedAccessToken?: string | null }
}

const rawBaseUrl = import.meta.env.VITE_API_BASE_URL || ""

export const API_BASE_URL = rawBaseUrl.endsWith("/")
  ? rawBaseUrl.slice(0, -1)
  : rawBaseUrl

export const apiClient = axios.create({
  baseURL: `${API_BASE_URL}/api`,

  headers: {
    "Content-Type": "application/json",
  },

  withCredentials: true, // Send and receive HttpOnly cookies (__Host-cjs_rt)

  timeout: 15000,
})

// Attach Access Token to every outgoing request

apiClient.interceptors.request.use(
  (config) => {
    const token = localStorage.getItem("cjs_access_token")
    if (config.expectedAccessToken !== undefined && config.expectedAccessToken !== token) {
      throw new axios.CanceledError("Phiên đăng nhập đã thay đổi. Vui lòng tải lại.")
    }

    if (!config.headers.Authorization) {
      if (token) {
        config.headers.Authorization = `Bearer ${token}`
      } else {
        delete config.headers.Authorization
      }
    }

    return config
  },

  (error) => Promise.reject(error),
)

let isRefreshing = false
let refreshingToken: string | null = null
let lastRefresh: { previous: string | null; current: string } | null = null

let failedQueue: Array<{
  resolve: (token: string) => void

  reject: (error: any) => void
}> = []

const processQueue = (error: any, token: string | null = null) => {
  failedQueue.forEach((prom) => {
    if (error) {
      prom.reject(error)
    } else {
      prom.resolve(token!)
    }
  })

  failedQueue = []
}

// Auto-refresh token on 401 Unauthorized

apiClient.interceptors.response.use(
  (response) => response,

  async (error: AxiosError) => {
    const originalRequest = error.config as any

    // If 401 and request was not already retried

    if (
      error.response?.status === 401 &&
      originalRequest &&
      !originalRequest._retry
    ) {
      // Don't loop refresh on auth routes like login or refresh-token itself

      const authPath = String(originalRequest.url || "").toLowerCase()

      if (
        authPath.includes("/auth/login") ||
        authPath.includes("/auth/logout") ||
        authPath.includes("/auth/refresh-token") ||
        authPath.includes("/auth/google/")
      ) {
        return Promise.reject(error)
      }

      originalRequest._retry = true
      const authorization = originalRequest.headers?.Authorization
      const expectedToken: string | null = originalRequest.expectedAccessToken !== undefined
        ? originalRequest.expectedAccessToken
        : typeof authorization === "string" && authorization.startsWith("Bearer ") ? authorization.slice(7) : null

      // Anonymous guest requests (no access token sent and none stored) must NOT trigger
      // /api/Auth/refresh-token or force-redirect the guest to /#/login.
      if (!expectedToken) {
        return Promise.reject(error)
      }

      if (localStorage.getItem("cjs_access_token") !== expectedToken) {
        // A second response may arrive after another request already refreshed this same session.
        if (lastRefresh?.previous === expectedToken && localStorage.getItem("cjs_access_token") === lastRefresh.current) {
          originalRequest.expectedAccessToken = lastRefresh.current
          originalRequest.headers.Authorization = `Bearer ${lastRefresh.current}`
          return apiClient(originalRequest)
        }
        return Promise.reject(new axios.CanceledError("Phiên đăng nhập đã thay đổi. Vui lòng tải lại."))
      }

      if (isRefreshing) {
        if (expectedToken !== refreshingToken) return Promise.reject(new axios.CanceledError("Phiên đăng nhập đã thay đổi."))
        return new Promise((resolve, reject) => {
          failedQueue.push({ resolve, reject })
        })

          .then((token) => {
            if (localStorage.getItem("cjs_access_token") !== token) throw new axios.CanceledError("Phiên đăng nhập đã thay đổi.")
            originalRequest.expectedAccessToken = token
            originalRequest.headers.Authorization = `Bearer ${token}`

            return apiClient(originalRequest)
          })

          .catch((err) => Promise.reject(err))
      }

      isRefreshing = true
      refreshingToken = expectedToken

      try {
        const { data } = await axios.post(
          `${API_BASE_URL}/api/Auth/refresh-token`,

          {},

          { withCredentials: true, timeout: 15000 },
        )

        const newAccessToken = data.accessToken || data.AccessToken

        if (newAccessToken) {
          if (localStorage.getItem("cjs_access_token") !== expectedToken) {
            throw new axios.CanceledError("Phiên đăng nhập đã thay đổi. Vui lòng tải lại.")
          }
          lastRefresh = { previous: expectedToken, current: newAccessToken }
          localStorage.setItem("cjs_access_token", newAccessToken)

          processQueue(null, newAccessToken)

          originalRequest.headers.Authorization = `Bearer ${newAccessToken}`
          originalRequest.expectedAccessToken = newAccessToken

          return apiClient(originalRequest)
        }

        throw new Error("Máy chủ không trả access token hợp lệ.")
      } catch (refreshErr) {
        processQueue(refreshErr, null)

        if (
          axios.isAxiosError(refreshErr) &&
          [401, 403].includes(refreshErr.response?.status ?? 0) &&
          localStorage.getItem("cjs_access_token") === expectedToken
        ) {
          localStorage.removeItem("cjs_access_token")

          localStorage.removeItem("cjs_user")

          window.dispatchEvent(new Event("cjs-session-expired"))
        }

        return Promise.reject(refreshErr)
      } finally {
        isRefreshing = false
        refreshingToken = null
      }
    }

    return Promise.reject(error)
  },
)

/**
 * Extracts a readable error message from API response or Network error.
 */
/**
 * Extracts validation error dictionary { fieldName: firstErrorMessage } from API response.
 */
export function getValidationErrors(error: unknown): Record<string, string> {
  const result: Record<string, string> = {}
  if (axios.isAxiosError(error)) {
    const data = error.response?.data
    const errMap = data?.errors || data?.Errors
    if (errMap && typeof errMap === "object") {
      for (const [key, val] of Object.entries(errMap)) {
        if (Array.isArray(val) && val.length > 0) {
          const raw = String(val[0])
          result[key.toLowerCase()] = localizeErrorText(raw) ?? raw
        } else if (typeof val === "string") {
          result[key.toLowerCase()] = localizeErrorText(val) ?? val
        }
      }
    }
  }
  return result
}

export function getErrorMessage(error: unknown): string {
  if (axios.isAxiosError(error)) {
    const data = error.response?.data

    const codedMessage = localizeErrorCode(data?.code ?? data?.Code)
    if (codedMessage) return codedMessage

    const message = [data, data?.detail, data?.Detail, data?.message, data?.Message]
      .map(localizeErrorText).find(Boolean)
    if (message) return message

    // Handle ASP.NET ModelState validation dictionary { Errors: { Field: ["error"] } }

    if (data?.errors || data?.Errors) {
      const errMap = data.errors || data.Errors

      const message = Object.values(errMap).flat().map(localizeErrorText).find(Boolean)
      if (message) return message
    }

    const title = localizeErrorText(data?.title) ?? localizeErrorText(data?.Title)
    if (title) return title

    if (error.response?.status === 401)
      return "Phiên đăng nhập hết hạn hoặc thông tin không chính xác."

    if (error.response?.status === 403)
      return "Bạn không có quyền thực hiện thao tác này."

    if (error.response?.status === 404) return "Không tìm thấy dữ liệu yêu cầu."

    if ((error.response?.status ?? 0) >= 500)
      return "Máy chủ tạm thời không xử lý được yêu cầu. Vui lòng thử lại."

    if (error.code === "ECONNABORTED")
      return "Yêu cầu quá hạn thời gian, vui lòng thử lại."

    if (!error.response)
      return "Không thể kết nối đến máy chủ. Vui lòng kiểm tra kết nối mạng."
  }

  return error instanceof Error
    ? localizeErrorText(error.message) ?? "Đã xảy ra lỗi không xác định."
    : "Đã xảy ra lỗi không xác định."
}
