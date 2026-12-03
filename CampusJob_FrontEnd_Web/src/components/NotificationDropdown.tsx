import { useEffect, useRef, useState } from "react"
import { actions, useStore, type Notif } from "../store"
import { navigate } from "../routing"

function getNotifVisual(title: string) {
  const lower = (title || "").toLowerCase()
  if (lower.includes("việc làm phù hợp") || lower.includes("việc làm mới phù hợp") || lower.includes("match")) {
    return { icon: "🔥", tint: "bg-orange-100 text-orange-700 border-orange-200" }
  }
  if (lower.includes("lời mời") || lower.includes("offer") || lower.includes("chấp nhận") || lower.includes("duyệt")) {
    return { icon: "🎉", tint: "bg-emerald-100 text-emerald-700 border-emerald-200" }
  }
  if (lower.includes("ca làm") || lower.includes("lịch") || lower.includes("chốt ca")) {
    return { icon: "📅", tint: "bg-blue-100 text-blue-700 border-blue-200" }
  }
  if (lower.includes("ứng tuyển") || lower.includes("hồ sơ") || lower.includes("cv")) {
    return { icon: "💼", tint: "bg-purple-100 text-purple-700 border-purple-200" }
  }
  if (lower.includes("cảnh báo") || lower.includes("vi phạm") || lower.includes("khóa") || lower.includes("hủy")) {
    return { icon: "⚠️", tint: "bg-rose-100 text-rose-700 border-rose-200" }
  }
  return { icon: "🔔", tint: "bg-amber-100 text-amber-700 border-amber-200" }
}

export interface NotificationDropdownProps {
  notificationsUrl?: string
  className?: string
}

export function NotificationDropdown({
  notificationsUrl,
  className = "",
}: NotificationDropdownProps) {
  const [open, setOpen] = useState(false)
  const [filter, setFilter] = useState<"all" | "unread">("all")
  const dropdownRef = useRef<HTMLDivElement>(null)

  const { user, notifs, unreadNotifs, unreadNotificationCount } = useStore()
  const unread = unreadNotificationCount
  const targetUrl = notificationsUrl || (user?.role === "admin" ? "/admin/notifications" : user?.role === "manager" ? "/manager/notifications" : "#/notifications")

  // Click outside to close
  useEffect(() => {
    function handleClickOutside(event: MouseEvent) {
      if (dropdownRef.current && !dropdownRef.current.contains(event.target as Node)) {
        setOpen(false)
      }
    }
    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === "Escape") {
        setOpen(false)
      }
    }
    if (open) {
      document.addEventListener("mousedown", handleClickOutside)
      document.addEventListener("keydown", handleKeyDown)
    }
    return () => {
      document.removeEventListener("mousedown", handleClickOutside)
      document.removeEventListener("keydown", handleKeyDown)
    }
  }, [open])

  // Fetch latest notifications when opened
  useEffect(() => {
    if (open) {
      void actions.fetchNotifications()
    }
  }, [open])

  const list = filter === "unread" ? unreadNotifs : notifs

  const handleItemClick = (n: Notif) => {
    if (!n.read) {
      void actions.read(n.id)
    }
    if (n.href) {
      setOpen(false)
      if (n.href.startsWith("#/") || n.href.startsWith("/#/")) {
        navigate(n.href)
      } else if (n.href.startsWith("#") || n.href.startsWith("/")) {
        window.location.href = n.href
      } else {
        window.location.hash = n.href
      }
    }
  }

  return (
    <div ref={dropdownRef} className={`relative ${className}`}>
      {/* Bell Trigger Button */}
      <button
        type="button"
        onClick={() => setOpen((prev) => !prev)}
        aria-expanded={open}
        aria-haspopup="true"
        aria-label={`Thông báo${unread > 0 ? ` (${unread} chưa đọc)` : ""}`}
        title="Thông báo"
        className={`relative grid size-10 place-items-center rounded-full border-2 transition cursor-pointer ${
          open
            ? "border-brand bg-brand/10 text-brand shadow-xs"
            : "border-rule text-ink-soft hover:border-brand hover:text-brand bg-white"
        }`}
      >
        <svg
          viewBox="0 0 24 24"
          className="size-5"
          fill="none"
          stroke="currentColor"
          strokeWidth="1.8"
          strokeLinecap="round"
          strokeLinejoin="round"
          aria-hidden="true"
        >
          <path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9" />
          <path d="M10.3 21a1.94 1.94 0 0 0 3.4 0" />
        </svg>
        {unread > 0 && (
          <span className="absolute -right-1 -top-1 flex h-4.5 min-w-4.5 items-center justify-center rounded-full bg-brand px-1 text-[10px] font-bold text-white ring-2 ring-white shadow-xs">
            {unread > 99 ? "99+" : unread}
          </span>
        )}
      </button>

      {/* Facebook-style Dropdown Popover */}
      {open && (
        <div
          role="dialog"
          aria-label="Hộp thông báo"
          className="absolute right-0 top-12 z-50 w-[380px] max-w-[calc(100vw-24px)] rounded-2xl border border-slate-200/90 bg-white shadow-2xl animate-in fade-in zoom-in-95 duration-150 overflow-hidden sm:w-[420px]"
        >
          {/* Header */}
          <div className="border-b border-slate-100 p-4 pb-3">
            <div className="flex items-center justify-between">
              <div className="flex items-center gap-2">
                <h3 className="font-display text-lg font-bold text-slate-900">Thông báo</h3>
                {unread > 0 && (
                  <span className="rounded-full bg-blue-100 px-2 py-0.5 text-xs font-semibold text-brand">
                    {unread} mới
                  </span>
                )}
              </div>
              {unread > 0 && (
                <button
                  type="button"
                  onClick={async () => {
                    await actions.readAll()
                  }}
                  className="text-xs font-semibold text-brand hover:text-blue-700 hover:underline transition cursor-pointer"
                >
                  Đánh dấu tất cả đã đọc
                </button>
              )}
            </div>

            {/* Filter Pills */}
            <div className="mt-3 flex gap-2">
              <button
                type="button"
                onClick={() => setFilter("all")}
                className={`rounded-full px-3.5 py-1 text-xs font-semibold transition cursor-pointer ${
                  filter === "all"
                    ? "bg-[#1877F2] text-white shadow-xs"
                    : "bg-slate-100 text-slate-600 hover:bg-slate-200"
                }`}
              >
                Tất cả
              </button>
              <button
                type="button"
                onClick={() => setFilter("unread")}
                className={`flex items-center gap-1.5 rounded-full px-3.5 py-1 text-xs font-semibold transition cursor-pointer ${
                  filter === "unread"
                    ? "bg-[#1877F2] text-white shadow-xs"
                    : "bg-slate-100 text-slate-600 hover:bg-slate-200"
                }`}
              >
                <span>Chưa đọc</span>
                {unread > 0 && (
                  <span className={`size-1.5 rounded-full ${filter === "unread" ? "bg-white" : "bg-brand"}`} />
                )}
              </button>
            </div>
          </div>

          {/* List */}
          <div className="max-h-[380px] overflow-y-auto divide-y divide-slate-100 overscroll-contain">
            {list.length === 0 ? (
              <div className="flex flex-col items-center justify-center py-10 px-4 text-center">
                <div className="grid size-12 place-items-center rounded-full bg-slate-100 text-xl text-slate-400">
                  🔔
                </div>
                <p className="mt-2.5 text-sm font-semibold text-slate-700">
                  {filter === "unread" ? "Không có thông báo chưa đọc" : "Chưa có thông báo nào"}
                </p>
                <p className="mt-1 text-xs text-slate-400 max-w-xs leading-relaxed">
                  {filter === "unread"
                    ? "Bạn đã cập nhật hết các thông báo mới nhất."
                    : "Khi có cập nhật về việc làm, ca làm hoặc hệ thống, thông báo sẽ xuất hiện ở đây."}
                </p>
              </div>
            ) : (
              list.slice(0, 15).map((n) => {
                const visual = getNotifVisual(n.title)
                return (
                  <div
                    key={n.id}
                    onClick={() => handleItemClick(n)}
                    className={`group flex items-start gap-3 p-3.5 transition cursor-pointer hover:bg-slate-50 ${
                      n.read ? "bg-white" : "bg-blue-50/50"
                    }`}
                  >
                    <div
                      className={`relative grid size-10 shrink-0 place-items-center rounded-full border text-base ${visual.tint}`}
                    >
                      <span>{visual.icon}</span>
                      {!n.read && (
                        <span className="absolute -bottom-0.5 -right-0.5 size-2.5 rounded-full border-2 border-white bg-brand" />
                      )}
                    </div>
                    <div className="min-w-0 flex-1">
                      <p
                        className={`text-sm leading-snug line-clamp-2 ${
                          n.read ? "text-slate-700 font-medium" : "text-slate-900 font-bold"
                        }`}
                      >
                        {n.title}
                      </p>
                      <p className="mt-0.5 text-xs text-slate-500 line-clamp-2 leading-relaxed">
                        {n.body}
                      </p>
                      <div className="mt-1.5 flex items-center justify-between text-[11px] text-slate-500">
                        <span className="inline-flex items-center gap-1 font-medium tabular-nums">
                          <svg viewBox="0 0 24 24" className="size-3.5 shrink-0 text-slate-400" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                            <circle cx="12" cy="12" r="10" />
                            <polyline points="12 6 12 12 16 14" />
                          </svg>
                          {n.at}
                        </span>
                        {!n.read && (
                          <span className="size-2 rounded-full bg-brand shrink-0" title="Chưa đọc" />
                        )}
                      </div>
                    </div>
                  </div>
                )
              })
            )}
          </div>

          {/* Footer: Xem tất cả thông báo */}
          <div className="border-t border-slate-100 bg-slate-50/80 p-2">
            <a
              href={targetUrl}
              onClick={() => setOpen(false)}
              className="flex w-full items-center justify-center gap-1.5 rounded-xl py-2.5 text-center text-sm font-semibold text-brand hover:bg-white hover:shadow-xs transition"
            >
              <span>Xem tất cả thông báo</span>
              <svg
                viewBox="0 0 24 24"
                className="size-4"
                fill="none"
                stroke="currentColor"
                strokeWidth="2.2"
                strokeLinecap="round"
                strokeLinejoin="round"
                aria-hidden="true"
              >
                <path d="M5 12h14M12 5l7 7-7 7" />
              </svg>
            </a>
          </div>
        </div>
      )}
    </div>
  )
}
