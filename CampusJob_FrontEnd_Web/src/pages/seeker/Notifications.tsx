import { useState, useEffect } from "react"
import { Card, Empty, SeekerShell } from "../../components/seeker"
import { RecruiterShell } from "../../components/recruiter"
import { ManagerShell } from "../../components/manager"
import { AdminShell } from "../../components/admin"
import { Button } from "../../components/ui"
import { actions, useStore } from "../../store"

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
          {list.map((n) => (
            <li key={n.id} onClick={() => !n.read && actions.read(n.id)} className={n.read ? "" : "cursor-pointer"}>
              <Card className={`!p-5 transition hover:shadow-sm ${n.read ? "" : "!border-brand/40 bg-brand/5"}`}>
                <div className="flex items-start gap-4">
                  <span
                    className={`mt-1.5 size-2.5 shrink-0 rounded-full ${n.read ? "bg-rule" : "bg-brand animate-pulse"}`}
                    aria-label={n.read ? "Đã đọc" : "Chưa đọc"}
                  />
                  <div className="min-w-0 flex-1">
                    <p className="font-semibold text-ink">{n.title}</p>
                    <p className="mt-1 text-sm text-ink-soft whitespace-pre-line">{n.body}</p>
                    <div className="mt-3 flex items-center gap-4 text-xs">
                      <span className="text-ink-soft">{n.at}</span>
                      {n.href && (
                        <a
                          href={n.href}
                          onClick={(e) => { e.stopPropagation(); actions.read(n.id) }}
                          className="font-semibold text-brand hover:underline"
                        >
                          Xem →
                        </a>
                      )}
                      {!n.read && (
                        <button
                          onClick={(e) => { e.stopPropagation(); actions.read(n.id) }}
                          className="font-semibold text-ink-soft hover:text-brand transition"
                        >
                          Đánh dấu đã đọc
                        </button>
                      )}
                    </div>
                  </div>
                </div>
              </Card>
            </li>
          ))}
        </ul>
      ) : (
<Empty
          title="Không có thông báo"
          text="Khi có cập nhật về hệ thống hoặc việc làm mới, bạn sẽ thấy ở đây."
          href="#/jobs"
          cta="Khám phá việc làm →"
        />
      )}
    </Shell>
  )
}
