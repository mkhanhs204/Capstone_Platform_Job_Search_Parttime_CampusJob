import { useEffect, useState } from "react"
import { formatUtcDateTimeVi } from "../api"
import { onRealtimeNotification, type RealtimeNotificationEvent } from "../services/realtimeNotifications"
import { navigate } from "../routing"
import { ractions, useStore } from "../store"

export function RealtimeNotificationToast() {
  const { user } = useStore()
  const [currentToast, setCurrentToast] = useState<(RealtimeNotificationEvent & { ownerId?: string }) | null>(null)
  const [visible, setVisible] = useState(false)

  useEffect(() => {
    const unsubscribe = onRealtimeNotification((event) => {
      setCurrentToast({ ...event, ownerId: user?.id })
      setVisible(true)
      if (user?.role === "recruiter" && event.payload?.quotaRefunded === true) {
        void ractions.fetchQuota?.()
      }
    })
    const reset = () => { setVisible(false); setCurrentToast(null) }
    window.addEventListener("cjs-notification-session-reset", reset)

    return () => {
      unsubscribe()
      window.removeEventListener("cjs-notification-session-reset", reset)
    }
  }, [user?.id, user?.role])

  useEffect(() => {
    if (!currentToast) return

    const timer = setTimeout(() => setVisible(false), 8000)

    return () => clearTimeout(timer)
  }, [currentToast])

  useEffect(() => {
    if (visible || !currentToast) return
    const timer = setTimeout(() => setCurrentToast(null), 300)
    return () => clearTimeout(timer)
  }, [visible, currentToast])

  if (!currentToast || currentToast.ownerId !== user?.id) return null

  const resolveToastTarget = (event: RealtimeNotificationEvent): string => {
    const p = event.payload
    if (p && typeof p === "object") {
      if (typeof p.targetUrl === "string" && p.targetUrl.trim()) return p.targetUrl.trim().replace(/^#\/jobs\/(\d+)$/, "#/job/$1")
      if (typeof p.url === "string" && p.url.trim()) return p.url.trim().replace(/^#\/jobs\/(\d+)$/, "#/job/$1")
      if (p.alertMode === "digest" && p.minScore != null) {
        const ids = Array.isArray(p.jobIds) ? p.jobIds.join(",") : ""
        return `#/jobs?tab=matching&minScore=${p.minScore}${ids ? `&alertJobs=${ids}` : ""}`
      }
      if (p.jobId != null) {
        if (user?.role === "recruiter" && event.notificationType === "JOB_MODERATION") {
          const decision = String(p.decision ?? p.status ?? "").toUpperCase()
          return decision === "CHANGES_REQUESTED"
            ? `#/r/edit/${p.jobId}`
            : `#/r/job/${p.jobId}`
        }
        return `#/job/${p.jobId}`
      }
    }
    return "#/notifications"
  }

  const handleOpenNotifications = () => {
    const target = resolveToastTarget(currentToast)
    setVisible(false)
    setCurrentToast(null)
    if (target.startsWith("#/")) {
      window.location.hash = target
    } else {
      navigate(target)
    }
  }

  const handleClose = () => {
    setVisible(false)
  }

  return (
    <aside
      aria-label="Thông báo mới nhận"
      className={`fixed top-20 right-4 sm:right-6 z-[9999] max-w-sm w-full transition-all duration-300 transform ${
        visible ? "opacity-100 translate-y-0 scale-100" : "opacity-0 -translate-y-4 scale-95 pointer-events-none"
      }`}
    >
      <div className="bg-white rounded-2xl shadow-2xl border border-blue-100 p-4 relative overflow-hidden backdrop-blur-md bg-white/95">
        {/* Accent bar */}
        <div className="absolute top-0 left-0 right-0 h-1 bg-gradient-to-r from-blue-500 via-indigo-500 to-sky-400" />

        <div className="flex items-start gap-3">
          <div className="relative shrink-0 mt-0.5">
            <div className="w-10 h-10 rounded-full bg-blue-50 flex items-center justify-center text-blue-600 border border-blue-200 shadow-sm">
              <svg
                viewBox="0 0 24 24"
                className="w-5 h-5 animate-bounce"
                fill="none"
                stroke="currentColor"
                strokeWidth="2"
                strokeLinecap="round"
                strokeLinejoin="round"
                aria-hidden="true"
              >
                <path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9" />
                <path d="M10.3 21a1.94 1.94 0 0 0 3.4 0" />
              </svg>
            </div>
            <span className="absolute top-0 right-0 w-3 h-3 bg-red-500 rounded-full ring-2 ring-white animate-pulse" />
          </div>

          <div className="flex-1 min-w-0 pr-6">
            <div className="flex items-center gap-2">
              <span className="text-[11px] font-bold uppercase tracking-wider text-blue-600 bg-blue-50 px-2 py-0.5 rounded-full">
                Thông báo mới
              </span>
              <span className="inline-flex items-center gap-1 text-xs font-medium tabular-nums text-neutral-500">
                <svg viewBox="0 0 24 24" className="w-3.5 h-3.5 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <circle cx="12" cy="12" r="10" />
                  <polyline points="12 6 12 12 16 14" />
                </svg>
                {formatUtcDateTimeVi(currentToast.timestamp)}
              </span>
            </div>

            <h4 className="mt-1 text-sm font-semibold text-neutral-900 line-clamp-1">
              {currentToast.title}
            </h4>
            <p className="mt-0.5 text-xs text-neutral-600 line-clamp-2 leading-relaxed">
              {currentToast.message}
            </p>

            <div className="mt-3 flex items-center gap-2">
              <button
                type="button"
                onClick={handleOpenNotifications}
                className="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-medium text-white bg-blue-600 hover:bg-blue-700 active:bg-blue-800 rounded-lg shadow-sm transition-colors cursor-pointer"
              >
                <span>
                  {currentToast.notificationType === "HIGH_MATCH_JOB_ALERT"
                    ? currentToast.payload?.alertMode === "digest"
                      ? "Xem danh sách việc"
                      : "Xem việc làm"
                    : "Xem thông báo"}
                </span>
                <svg
                  viewBox="0 0 24 24"
                  className="w-3.5 h-3.5"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  aria-hidden="true"
                >
                  <path d="M5 12h14" />
                  <path d="m12 5 7 7-7 7" />
                </svg>
              </button>
              <button
                type="button"
                onClick={handleClose}
                className="px-2.5 py-1.5 text-xs font-medium text-neutral-500 hover:text-neutral-700 hover:bg-neutral-100 rounded-lg transition-colors cursor-pointer"
              >
                Bỏ qua
              </button>
            </div>
          </div>

          <button
            type="button"
            onClick={handleClose}
            className="absolute top-3 right-3 text-neutral-400 hover:text-neutral-600 p-1 rounded-lg hover:bg-neutral-100 transition-colors"
            aria-label="Đóng"
          >
            <svg
              viewBox="0 0 24 24"
              className="w-4 h-4"
              fill="none"
              stroke="currentColor"
              strokeWidth="2"
              strokeLinecap="round"
              strokeLinejoin="round"
              aria-hidden="true"
            >
              <path d="M18 6 6 18" />
              <path d="m6 6 12 12" />
            </svg>
          </button>
        </div>
      </div>
    </aside>
  )
}
