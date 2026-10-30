import { apiClient } from "./client"
import type { PaginatedResult } from "./savedJobs"

export interface NotificationDto {
  id: number
  notificationType: string
  title: string
  content: string
  isRead: boolean
  createdAtUtc: string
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
  /**
   * Lấy danh sách thông báo của người dùng hiện tại (hỗ trợ phân trang và lọc trạng thái đọc/chưa đọc) (UC-13)
   */
  async getNotifications(params?: GetNotificationsParams): Promise<PaginatedResult<NotificationDto>> {
    const query: Record<string, string | number | boolean> = {
      pageNumber: params?.pageNumber ?? 1,
      pageSize: params?.pageSize ?? 20,
    }
    if (typeof params?.isRead === "boolean") {
      query.isRead = params.isRead
    }

    const { data } = await apiClient.get<PaginatedResult<NotificationDto>>("/Notifications", {
      params: query,
    })
    return data
  },

  /**
   * Đếm số lượng thông báo chưa đọc của người dùng hiện tại
   */
  async getUnreadCount(): Promise<number> {
    const { data } = await apiClient.get<UnreadNotificationCountDto>("/Notifications/unread-count")
    return data.unreadCount
  },

  /**
   * Đánh dấu một thông báo cụ thể là đã đọc (UC-13)
   */
  async markAsRead(id: number): Promise<void> {
    await apiClient.post(`/Notifications/${id}/mark-read`)
  },

  /**
   * Đánh dấu tất cả thông báo của người dùng hiện tại là đã đọc (UC-13)
   */
  async markAllAsRead(): Promise<number> {
    const { data } = await apiClient.post<{ success: boolean; updatedCount: number }>("/Notifications/mark-all-read")
    return data.updatedCount
  },
}
