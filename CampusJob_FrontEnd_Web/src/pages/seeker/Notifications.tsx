import { useEffect, useState } from "react"
import { Card, Empty, SeekerShell } from "../../components/seeker"
import { Button } from "../../components/ui"
import { actions, useStore } from "../../store"

export default function Notifications() {
  const { user, notifs } = useStore()
  const [onlyUnread, setOnlyUnread] = useState(false)
  const list = onlyUnread ? notifs.filter((n) => !n.read) : notifs
  const unread = notifs.filter((n) => !n.read).length

  useEffect(() => {
    actions.fetchNotifications(user?.id)
  }, [user?.id])

  return (
    <SeekerShell
      active="notifications"
      title="Thông báo"
      intro={unread ? `Bạn có ${unread} thông báo chưa đọc.` : "Bạn đã đọc hết thông báo."}
      action={<Button variant="ghost" className="!px-5 !py-2" disabled={!unread} onClick={actions.readAll}>Đánh dấu đã đọc tất cả</Button>}
    >
      <div className="mb-5 flex gap-2">
        {([[false, "Tất cả"], [true, "Chưa đọc"]] as const).map(([v, l]) => (
          <button key={l} onClick={() => setOnlyUnread(v)} aria-pressed={onlyUnread === v} className={`rounded-full px-5 py-2 text-sm font-semibold ${onlyUnread === v ? "bg-navy text-white" : "bg-white text-ink-soft hover:text-brand"}`}>{l}</button>
        ))}
      </div>
      {list.length ? (
        <ul className="space-y-3">
          {list.map((n) => (
            <li key={n.id}>
              <Card className={`!p-5 ${n.read ? "" : "!border-brand/30"}`}>
                <div className="flex items-start gap-4">
                  <span className={`mt-1.5 size-2.5 shrink-0 rounded-full ${n.read ? "bg-rule" : "bg-brand"}`} aria-label={n.read ? "Đã đọc" : "Chưa đọc"} />
                  <div className="min-w-0 flex-1">
                    <p className="font-semibold">{n.title}</p>
                    <p className="mt-1 text-sm text-ink-soft">{n.body}</p>
                    <div className="mt-3 flex items-center gap-4 text-xs">
                      <span className="text-ink-soft">{n.at}</span>
                      {n.href && <a href={n.href} onClick={() => actions.read(n.id)} className="font-semibold text-brand hover:underline">Xem →</a>}
                      {!n.read && <button onClick={() => actions.read(n.id)} className="font-semibold text-ink-soft hover:text-brand">Đánh dấu đã đọc</button>}
                    </div>
                  </div>
                </div>
              </Card>
            </li>
          ))}
        </ul>
      ) : (
        <Empty title="Không có thông báo" text="Khi có cập nhật về hệ thống hoặc việc làm mới, bạn sẽ thấy ở đây." href="#/jobs" cta="Khám phá việc làm →" />
      )}
    </SeekerShell>
  )
}
