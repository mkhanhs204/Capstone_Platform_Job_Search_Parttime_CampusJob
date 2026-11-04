import { apiClient } from "./client"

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

export const notificationsApi = {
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

  async getMyNotifications(userId?: string): Promise<{ items: UserNotificationItem[]; unreadCount: number }> {
    const res = await apiClient.get<{ items: UserNotificationItem[]; unreadCount: number }>("/notifications", {
      params: userId ? { userId } : undefined,
    })
    return res.data
  },

  async markAsRead(id: number, userId?: string): Promise<{ id: number; isRead: boolean }> {
    const res = await apiClient.post<{ id: number; isRead: boolean }>(`/notifications/${id}/mark-read`, null, {
      params: userId ? { userId } : undefined,
    })
    return res.data
  },

  async markAllAsRead(userId?: string): Promise<{ success: boolean; affectedCount: number }> {
    const res = await apiClient.post<{ success: boolean; affectedCount: number }>("/notifications/mark-all-read", null, {
      params: userId ? { userId } : undefined,
    })
    return res.data
  },
}
