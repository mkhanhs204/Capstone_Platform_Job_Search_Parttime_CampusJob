import * as signalR from "@microsoft/signalr"
import { actions } from "../store"
import { API_BASE_URL } from "../api/client"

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
let sessionVersion = 0
let pollingTimer: number | null = null
let removeFocusListeners: (() => void) | null = null
// Bounded, in-memory, per-session replay protection. Reconnect keeps this history.
const seenEvents = new Set<string>()
const MAX_SEEN_EVENTS = 1000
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
  const version = sessionVersion
  const isCurrentSession = () => version === sessionVersion && currentUserId === userId && actions.isCurrentUser(userId)
    && !!localStorage.getItem("cjs_access_token")
  let reconnect = () => {}

  // 1. Establish SignalR WebSocket connection
  try {
    const hubUrl = `${API_BASE_URL}/hubs/notifications`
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
    const isCurrentConnection = () => connection === nextConnection && isCurrentSession()

    for (const eventName of ["NotificationRead", "NotificationsUpdated"]) {
      nextConnection.on(eventName, () => { if (isCurrentConnection()) void actions.fetchNotifications() })
    }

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

      const key = notifEvent.id != null ? `notification:${notifEvent.id}` : notifEvent.eventId?.trim()
      // A legacy event without identity can trigger reconciliation but cannot produce a replay-safe toast.
      if (!key) { void actions.fetchNotifications(); return }
      if (seenEvents.has(key)) return
      seenEvents.add(key)
      if (seenEvents.size > MAX_SEEN_EVENTS) seenEvents.delete(seenEvents.values().next().value!)

      // Apply only a persisted server identity, then reconcile with authoritative unread counts.
      actions.addRealtimeNotification?.({ id: notifEvent.id, title, body: message, notificationType: notifEvent.notificationType, payload, timestamp }, userId)
      void actions.fetchNotifications()

      // 2. Notify subscribers (toasts, UI banners)
      notifyListeners(notifEvent)
    })

    // The server joins the authenticated user's group on every connection.
    nextConnection.onreconnected(() => {
      if (!isCurrentConnection()) return
      void actions.fetchNotifications()
    })

    // Automatic reconnect does not retry the initial start or an exhausted reconnect sequence.
    // The fallback timer can restart a disconnected connection without creating another instance.
    let starting = false
    reconnect = () => {
      if (!isCurrentConnection() || starting || nextConnection.state !== signalR.HubConnectionState.Disconnected) return
      starting = true
      nextConnection.start()
        .then(() => {
          if (!isCurrentConnection()) { void nextConnection.stop().catch(() => {}); return }
          void actions.fetchNotifications()
        })
        .catch(() => {
          if (!isCurrentConnection()) return
          console.warn("[RealtimeNotifications] SignalR unavailable; polling remains active.")
        })
        .finally(() => { starting = false })
    }
    reconnect()
  } catch {
    console.warn("[RealtimeNotifications] Could not initialize SignalR; polling remains active.")
  }

  // 2. Fallback polling layer (every 15s) + visibility / focus listener
  setupFallbackSync(isCurrentSession, reconnect)
}

function setupFallbackSync(isCurrentSession: () => boolean, reconnect: () => void) {
  if (pollingTimer) return

  // Periodically poll unread count & notifications every 15 seconds
  pollingTimer = window.setInterval(() => {
    if (isCurrentSession()) {
      reconnect()
      void actions.fetchNotifications()
    }
  }, 4000)

  // When user returns to tab / focuses window, refresh immediately
  const handleVisibilityOrFocus = () => {
    if (document.visibilityState === "visible") {
      if (isCurrentSession()) {
        reconnect()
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
  sessionVersion++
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
  seenEvents.clear()
  removeFocusListeners?.()
  removeFocusListeners = null
  window.dispatchEvent(new Event("cjs-notification-session-reset"))
}
