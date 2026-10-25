import { ManagerShell } from "../../components/manager"
import { Card } from "../../components/seeker"
import { useStore } from "../../store"

export default function History() {
  const { manager: m } = useStore()
  return (
    <ManagerShell active="history" title="Lịch sử xử lý" intro="Các quyết định kiểm duyệt, xử lý báo cáo và thao tác quản lý bạn đã thực hiện.">
      <Card className="!p-0 overflow-hidden">
        {m.history.length ? (
          <ul className="divide-y divide-rule">{m.history.map((h) => <li key={h.id} className="px-5 py-3 text-sm"><p className="font-semibold">{h.action}</p><p className="text-ink-soft">{h.detail}</p><p className="mt-1 text-xs text-ink-soft">{h.at}</p></li>)}</ul>
        ) : <p className="p-8 text-center text-ink-soft">Chưa có thao tác nào. Các quyết định của bạn sẽ hiển thị tại đây.</p>}
      </Card>
    </ManagerShell>
  )
}
