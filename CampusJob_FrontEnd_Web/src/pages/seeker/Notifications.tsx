import { useState, useEffect } from "react"
import { Card, Empty, SeekerShell } from "../../components/seeker"
import { RecruiterShell } from "../../components/recruiter"
import { ManagerShell } from "../../components/manager"
import { AdminShell } from "../../components/admin"
import { Button } from "../../components/ui"
import { navigate } from "../../routing"
import { actions, useStore } from "../../store"

function getNotifVisual(title: string, body?: string) {
  const lower = (title || "").toLowerCase()
  const lowerBody = (body || "").toLowerCase()
  if (lower.includes("đánh giá") || lowerBody.includes("về đánh giá")) {
    return { icon: "★", tint: "bg-amber-100 text-amber-700" }
  }
  if (lower.includes("việc làm phù hợp") || lower.includes("việc làm mới phù hợp") || lower.includes("match")) {
    return { icon: "🔥", tint: "bg-orange-100 text-orange-700" }
  }
  if (lower.includes("lời mời") || lower.includes("offer") || lower.includes("chấp nhận") || lower.includes("duyệt")) {
    return { icon: "🎉", tint: "bg-mint text-[#12793a]" }
  }
  if (lower.includes("ca làm") || lower.includes("lịch") || lower.includes("chốt ca")) {
    return { icon: "📅", tint: "bg-sky text-brand" }
  }
  if (lower.includes("ứng tuyển") || lower.includes("hồ sơ") || lower.includes("cv")) {
    return { icon: "💼", tint: "bg-lilac text-[#5b34c9]" }
  }
  return { icon: "🔔", tint: "bg-butter text-[#8a6a00]" }
}

export default function Notifications() {
  const { user, notifs, unreadNotifs, unreadNotificationCount } = useStore()
  const [onlyUnread, setOnlyUnread] = useState(false)
  const [loading, setLoading] = useState(false)

  useEffect(() => {
    let mounted = true
    setLoading(true)
    actions
      .fetchNotifications()
      .finally(() => {
        if (mounted) setLoading(false)
      })
    return () => {
      mounted = false
    }
  }, [user?.id])

  const list = onlyUnread ? unreadNotifs : notifs
  const unread = unreadNotificationCount

  const Shell =
    user?.role === "recruiter"
      ? RecruiterShell
      : user?.role === "manager"
      ? ManagerShell
      : user?.role === "admin"
      ? AdminShell
      : SeekerShell

  return (
    <Shell
      active="notifications"
      title="Thông báo"
      intro={unread ? `Bạn có ${unread} thông báo chưa đọc.` : "Bạn đã đọc hết thông báo."}
      action={
        <Button
          variant="ghost"
          className="!px-5 !py-2"
          disabled={!unread || loading}
          onClick={() => actions.readAll()}
        >
          Đánh dấu đã đọc tất cả
        </Button>
      }
    >
      <div className="mb-5 flex gap-2">
        {([[false, "Tất cả"], [true, "Chưa đọc"]] as const).map(([v, l]) => (
          <button
            key={l}
            onClick={() => setOnlyUnread(v)}
            aria-pressed={onlyUnread === v}
            className={`rounded-full px-5 py-2 text-sm font-semibold transition ${
              onlyUnread === v ? "bg-navy text-white shadow-sm" : "bg-white text-ink-soft hover:text-brand"
            }`}
          >
            {l}
          </button>
        ))}
      </div>

      {loading && notifs.length === 0 ? (
        <div className="py-12 text-center text-ink-soft">
          <div className="inline-block size-6 animate-spin rounded-full border-2 border-brand border-t-transparent" />
          <p className="mt-2 text-sm">Đang tải thông báo...</p>
        </div>
      ) : list.length ? (
        <ul className="space-y-3">
          {list.map((n) => {
            const visual = getNotifVisual(n.title, n.body)
            const lowerTitle = (n.title || "").toLowerCase()
            const lowerBody = (n.body || "").toLowerCase()
            const isSeekerReviewNotif =
              user?.role === "seeker" &&
              (lowerTitle.includes("đánh giá") || lowerBody.includes("về đánh giá"))
            return (
              <li
                key={n.id}
                onClick={() => {
                  if (!n.read) actions.read(n.id)
                  if (n.href) navigate(n.href)
                  else if (isSeekerReviewNotif) {
                    navigate("/me?tab=reviews")
                  }
                }}
                className={!n.read || n.href || isSeekerReviewNotif ? "cursor-pointer" : ""}
              >
                <Card
                  className={`!p-5 transition hover:shadow-sm ${
                    n.read ? "" : "!border-brand/40 bg-brand/5"
                  }`}
                >
                  <div className="flex items-start gap-3.5">
                    <div
                      className={`relative grid size-11 shrink-0 place-items-center rounded-2xl text-base ${visual.tint}`}
                    >
                      <span aria-hidden="true">{visual.icon}</span>
                      <span
                        className={`absolute -right-0.5 -top-0.5 size-2.5 rounded-full border-2 border-white ${
                          n.read ? "bg-rule" : "bg-brand animate-pulse"
                        }`}
                        aria-label={n.read ? "Đã đọc" : "Chưa đọc"}
                      />
                    </div>
                    <div className="min-w-0 flex-1">
                      <p className="font-display text-base font-bold text-navy">{n.title}</p>
                      <p className="mt-1 whitespace-pre-line text-sm leading-relaxed text-ink-soft">
                        {n.body}
                      </p>
                      <div className="mt-3 flex flex-wrap items-center gap-4 text-xs">
                        <span className="inline-flex items-center gap-1.5 font-medium tabular-nums text-ink-soft">
                          <svg viewBox="0 0 24 24" className="size-3.5 shrink-0 text-ink-soft/75" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                            <circle cx="12" cy="12" r="10" />
                            <polyline points="12 6 12 12 16 14" />
                          </svg>
                          {n.at}
                        </span>
                        {n.href ? (
                          <a
                            href={n.href}
                            onClick={(e) => {
                              e.stopPropagation()
                              if (!n.read) void actions.read(n.id)
                              if (!e.ctrlKey && !e.metaKey && !e.shiftKey && !e.altKey) {
                                e.preventDefault()
                                if (n.href) navigate(n.href)
                              }
                            }}
                            className="font-semibold text-brand hover:underline"
                          >
                            Xem →
                          </a>
                        ) : isSeekerReviewNotif ? (
                          <button
                            type="button"
                            onClick={(e) => {
                              e.stopPropagation()
                              if (!n.read) actions.read(n.id)
                              navigate("/me?tab=reviews")
                            }}
                            className="font-semibold text-brand hover:underline cursor-pointer"
                          >
                            Xem đánh giá →
                          </button>
                        ) : null}
                        {!n.read && (
                          <button
                            onClick={(e) => {
                              e.stopPropagation()
                              actions.read(n.id)
                            }}
                            className="font-semibold text-ink-soft transition hover:text-brand"
                          >
                            Đánh dấu đã đọc
                          </button>
                        )}
                      </div>
                    </div>
                  </div>
                </Card>
              </li>
            )
          })}
        </ul>
      ) : (
<Empty
          title="Không có thông báo"
          text="Khi có cập nhật về hệ thống hoặc việc làm mới, bạn sẽ thấy ở đây."
          href="/jobs"
          cta="Khám phá việc làm →"
        />
      )}
    </Shell>
  )
}
