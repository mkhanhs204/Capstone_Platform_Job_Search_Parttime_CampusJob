import { apiClient } from "./client"
import type { PaginatedResult } from "./savedJobs"

export type NotificationType = "SYSTEM" | "MAINTENANCE" | "POLICY" | "EVENT"
export type NotificationTargetRole = "ALL" | "JOBSEEKER" | "RECRUITER" | "MANAGER"

export interface BroadcastNotificationItem {
  id: number
  title: string
  content: string
  notificationType: string
  createdAtUtc: string
  recipientCount: number
  readCount: number
}

export interface CreateBroadcastNotificationPayload {
  title: string
  content: string
  notificationType: string
  targetRole: string
}

export interface UserNotificationItem {
  id: number
  title: string
  content: string
  notificationType: string
  isRead: boolean
  createdAtUtc: string
}

export interface NotificationDto {
  id: number
  notificationType: string
  title: string
  content: string
  isRead: boolean
  createdAtUtc: string
  payload?: string | null
}

export interface UnreadNotificationCountDto {
  unreadCount: number
}

export interface GetNotificationsParams {
  isRead?: boolean
  pageNumber?: number
  pageSize?: number
}

export const notificationsApi = {
  // Admin broadcast endpoints
  async getBroadcastHistory(): Promise<BroadcastNotificationItem[]> {
    const res = await apiClient.get<BroadcastNotificationItem[]>("/admin/notifications")
    return res.data
  },

  async getRecipientCount(targetRole: string = "ALL"): Promise<{ targetRole: string; count: number }> {
    const res = await apiClient.get<{ targetRole: string; count: number }>("/admin/notifications/recipient-count", {
      params: { targetRole },
    })
    return res.data
  },

  async broadcast(payload: CreateBroadcastNotificationPayload): Promise<{
    success: boolean
    totalSent: number
    title: string
    notificationType: string
    targetRole: string
    createdAtUtc: string
  }> {
    const res = await apiClient.post("/admin/notifications/broadcast", payload)
    return res.data
  },

  /**
   * Lấy danh sách thông báo của người dùng hiện tại (hỗ trợ phân trang và lọc trạng thái đọc/chưa đọc) (UC-13)
   */
  async getNotifications(params?: GetNotificationsParams, signal?: AbortSignal): Promise<PaginatedResult<NotificationDto>> {
    const query: Record<string, string | number | boolean> = {
      pageNumber: params?.pageNumber ?? 1,
      pageSize: params?.pageSize ?? 20,
    }
    if (typeof params?.isRead === "boolean") {
      query.isRead = params.isRead
    }

    const { data } = await apiClient.get<PaginatedResult<NotificationDto>>("/Notifications", {
      params: query,
      signal,
    })
    return data
  },

  /**
   * Đếm số lượng thông báo chưa đọc của người dùng hiện tại
   */
  async getUnreadCount(signal?: AbortSignal): Promise<number> {
    const { data } = await apiClient.get<UnreadNotificationCountDto>("/Notifications/unread-count", { signal })
    return data.unreadCount
  },

  /**
   * Đánh dấu một thông báo cụ thể là đã đọc (UC-13)
   */
  async markAsRead(id: number, signal?: AbortSignal): Promise<void> {
    await apiClient.post(`/Notifications/${id}/mark-read`, undefined, { signal })
  },

  /**
   * Đánh dấu tất cả thông báo của người dùng hiện tại là đã đọc (UC-13)
   */
  async markAllAsRead(signal?: AbortSignal): Promise<number> {
    const { data } = await apiClient.post<{ success: boolean; updatedCount: number }>("/Notifications/mark-all-read", undefined, { signal })
    return data.updatedCount
  },
}
