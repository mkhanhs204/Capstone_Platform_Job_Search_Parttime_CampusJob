import * as signalR from "@microsoft/signalr"
import { actions } from "../store"

export interface RealtimeNotificationEvent {
  id?: string | number
  eventId?: string
  notificationType?: string
  title: string
  message: string
  payload?: any
  timestamp: string
}

type NotificationListener = (event: RealtimeNotificationEvent) => void

let connection: signalR.HubConnection | null = null
let currentUserId: string | null = null
let pollingTimer: number | null = null
let removeFocusListeners: (() => void) | null = null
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
  if (!token || !userId) { stopRealtimeNotifications(); return }
  if (connection && currentUserId === userId) return
  stopRealtimeNotifications()
  currentUserId = userId

  // 1. Establish SignalR WebSocket connection
  try {
    const hubUrl = "/hubs/notifications"
    const nextConnection = new signalR.HubConnectionBuilder()
      .withUrl(hubUrl, {
        accessTokenFactory: () => isCurrentConnection() ? localStorage.getItem("cjs_access_token") || "" : "",
        skipNegotiation: false,
        transport: signalR.HttpTransportType.WebSockets | signalR.HttpTransportType.LongPolling,
      })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .configureLogging(signalR.LogLevel.Warning)
      .build()
    connection = nextConnection
    const isCurrentConnection = () => connection === nextConnection && currentUserId === userId
      && actions.isCurrentUser(userId)
      && !!localStorage.getItem("cjs_access_token")

    // Handle "ReceiveNotification"
    nextConnection.on("ReceiveNotification", (data: any) => {
      if (!isCurrentConnection()) return
      const title = data?.title || data?.Title || "Thông báo mới"
      const message = data?.message || data?.Message || data?.content || data?.Content || ""
      const timestamp = data?.timestamp || data?.Timestamp || new Date().toISOString()
      const payload = data?.payload || data?.Payload

      const notifEvent: RealtimeNotificationEvent = {
        id: data?.id ?? data?.Id,
        eventId: data?.eventId ?? data?.EventId,
        notificationType: data?.notificationType ?? data?.NotificationType,
        title,
        message,
        payload,
        timestamp,
      }

      // 1. Instantly refresh notifications list so bell badge updates
      void actions.fetchNotifications()

      // 2. Notify subscribers (toasts, UI banners)
      notifyListeners(notifEvent)
    })

    // The server joins the authenticated user's group on every connection.
    nextConnection.onreconnected(() => {
      if (!isCurrentConnection()) return
      void actions.fetchNotifications()
    })

    // Start connection
    nextConnection
      .start()
      .then(() => {
        if (!isCurrentConnection()) { void nextConnection.stop().catch(() => {}); return }
        void actions.fetchNotifications()
      })
      .catch((err: unknown) => {
        if (!isCurrentConnection()) return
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
  }, 15000)

  // When user returns to tab / focuses window, refresh immediately
  const handleVisibilityOrFocus = () => {
    if (document.visibilityState === "visible") {
      const token = localStorage.getItem("cjs_access_token")
      if (token) {
        void actions.fetchNotifications()
      }
    }
  }

  document.addEventListener("visibilitychange", handleVisibilityOrFocus)
  window.addEventListener("focus", handleVisibilityOrFocus)
  removeFocusListeners = () => {
    document.removeEventListener("visibilitychange", handleVisibilityOrFocus)
    window.removeEventListener("focus", handleVisibilityOrFocus)
  }
}

export function stopRealtimeNotifications() {
  if (connection) {
    try {
      void connection.stop().catch(() => {})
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
  removeFocusListeners?.()
  removeFocusListeners = null
}
