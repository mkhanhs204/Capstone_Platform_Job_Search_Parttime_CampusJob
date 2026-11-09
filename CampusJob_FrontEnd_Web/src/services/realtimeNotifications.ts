import * as signalR from "@microsoft/signalr"
import { actions } from "../store"

export interface RealtimeNotificationEvent {
  id?: string | number
  title: string
  message: string
  payload?: any
  timestamp: string
}

type NotificationListener = (event: RealtimeNotificationEvent) => void

let connection: signalR.HubConnection | null = null
let currentUserId: string | null = null
let pollingTimer: number | null = null
const listeners: Set<NotificationListener> = new Set()

export function onRealtimeNotification(listener: NotificationListener): () => void {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

function notifyListeners(event: RealtimeNotificationEvent) {
  listeners.forEach((listener) => {
    try {
      listener(event)
    } catch (err) {
      console.error("[RealtimeNotifications] Listener error:", err)
    }
  })

  // Also dispatch a browser CustomEvent for global accessibility
  window.dispatchEvent(new CustomEvent("cjs-notification-received", { detail: event }))
}

export function initRealtimeNotifications(userId?: string) {
  const token = localStorage.getItem("cjs_access_token")
  if (!token) return

  if (userId) {
    currentUserId = userId
  }

  // If already connected with the same user, avoid re-init
  if (connection && connection.state === signalR.HubConnectionState.Connected) {
    if (currentUserId) {
      void connection.invoke("JoinUserGroup", currentUserId).catch(() => {})
    }
    return
  }

  // 1. Establish SignalR WebSocket connection
  try {
    const hubUrl = "/hubs/notifications"
    connection = new signalR.HubConnectionBuilder()
      .withUrl(hubUrl, {
        accessTokenFactory: () => localStorage.getItem("cjs_access_token") || "",
        skipNegotiation: false,
        transport: signalR.HttpTransportType.WebSockets | signalR.HttpTransportType.LongPolling,
      })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .configureLogging(signalR.LogLevel.Warning)
      .build()

    // Handle "ReceiveNotification"
    connection.on("ReceiveNotification", (data: any) => {
      const title = data?.title || data?.Title || "Thông báo mới"
      const message = data?.message || data?.Message || data?.content || data?.Content || ""
      const timestamp = data?.timestamp || data?.Timestamp || new Date().toISOString()
      const payload = data?.payload || data?.Payload

      const notifEvent: RealtimeNotificationEvent = {
        title,
        message,
        payload,
        timestamp,
      }

      // 1. Cập nhật ngay lập tức vào store để chuông nhảy số trong 0ms
      actions.addRealtimeNotification({
        id: data?.id || data?.Id || Date.now(),
        title,
        body: message,
        at: "Vừa xong",
        read: false,
        href: payload?.targetUrl || payload?.url || undefined,
      })

      // 2. Đồng bộ ngầm với database
      void actions.fetchNotifications()

      // If user is admin and this is a broadcast announcement, skip pop-up toast
      try {
        const storedUser = localStorage.getItem("cjs_user")
        if (storedUser) {
          const u = JSON.parse(storedUser)
          if (u?.role === "admin" && (payload?.targetRole || payload?.TargetRole)) {
            return
          }
        }
      } catch {
        // ignore
      }

      // 2. Notify subscribers (toasts, UI banners)
      notifyListeners(notifEvent)
    })

    // Lắng nghe sự kiện cập nhật thông báo
    connection.on("NotificationRead", () => {
      void actions.fetchNotifications()
    })
    connection.on("NotificationsUpdated", () => {
      void actions.fetchNotifications()
    })

    // On reconnect, re-join user group
    connection.onreconnected(async () => {
      if (currentUserId && connection) {
        try {
          await connection.invoke("JoinUserGroup", currentUserId)
        } catch {
          // ignore
        }
      }
      void actions.fetchNotifications()
    })

    // Start connection
    connection
      .start()
      .then(async () => {
        if (currentUserId && connection) {
          try {
            await connection.invoke("JoinUserGroup", currentUserId)
          } catch {
            // ignore
          }
        }
      })
      .catch((err) => {
        console.warn("[RealtimeNotifications] SignalR connect failed, fallback to polling:", err)
      })
  } catch (err) {
    console.warn("[RealtimeNotifications] Init error:", err)
  }

  // 2. Fallback polling layer (every 15s) + visibility / focus listener
  setupFallbackSync()
}

function setupFallbackSync() {
  if (pollingTimer) return

  // Periodically poll unread count & notifications every 15 seconds
  pollingTimer = window.setInterval(() => {
    const token = localStorage.getItem("cjs_access_token")
    if (token) {
      void actions.fetchNotifications()
    }
  }, 4000)

  // When user returns to tab / focuses window, refresh immediately
  const handleVisibilityOrFocus = () => {
    if (document.visibilityState === "visible") {
      const token = localStorage.getItem("cjs_access_token")
      if (token) {
        void actions.fetchNotifications()
      }
    }
  }

  window.addEventListener("visibilitychange", handleVisibilityOrFocus)
  window.addEventListener("focus", handleVisibilityOrFocus)
}

export function stopRealtimeNotifications() {
  if (connection) {
    try {
      void connection.stop()
    } catch {
      // ignore
    }
    connection = null
  }
  if (pollingTimer) {
    clearInterval(pollingTimer)
    pollingTimer = null
  }
  currentUserId = null
}
