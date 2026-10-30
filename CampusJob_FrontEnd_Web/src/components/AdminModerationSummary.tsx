import { adminApi } from "../api/admin"
import { Card } from "./seeker"
import { DataState, number, useAdminQuery } from "./adminData"

export default function AdminModerationSummary({ revision }: { revision: number | string }) {
  const query = useAdminQuery(signal => adminApi.moderationSummary(signal), [revision])
  const data = query.data
  const ratio = data?.totalPolicies ? (data.activePolicies * 100 / data.totalPolicies).toLocaleString("vi-VN", { maximumFractionDigits: 1 }) : "0"
  const change = data && data.actionsPrevious7Days > 0
    ? ((data.actionsLast7Days - data.actionsPrevious7Days) * 100 / data.actionsPrevious7Days).toLocaleString("vi-VN", { maximumFractionDigits: 1 }) + "%"
    : undefined
  const cards = [
    { title: "Quy tắc đang bật", value: data?.activePolicies, extra: data ? `/ ${number(data.totalPolicies)} tổng` : "", hint: data ? `${ratio}% tỷ lệ kích hoạt` : "Đang tải thống kê…" },
    { title: "Lượt xử lý · 7 ngày", value: data?.actionsLast7Days, extra: change, hint: "Kiểm duyệt nội dung so với 7 ngày trước" },
    { title: "Nội dung bị gắn cờ", value: data?.flaggedContent, hint: "Tin tuyển dụng được AI gắn cờ" },
    { title: "Cần xử lý", value: data?.pendingContent, extra: data ? `${number(data.highConfidencePending)} có độ tin cậy ≥ 90%` : "", hint: "Tin tuyển dụng đang chờ duyệt" },
  ]
  return <>
    <div className="mb-6 grid gap-4 sm:grid-cols-2 xl:grid-cols-4" aria-label="Thống kê kiểm duyệt" aria-busy={query.loading}>
      {cards.map(card => <Card key={card.title}>
        <h2 className="text-sm font-semibold text-ink-soft">{card.title}</h2>
        <div className="mt-3 flex flex-wrap items-baseline gap-2">
          <p className="font-display text-3xl font-extrabold text-navy">{card.value === undefined ? "—" : number(card.value)}</p>
          {card.extra && <span className="rounded-full bg-sky px-2 py-1 text-xs font-medium text-brand">{card.extra}</span>}
        </div>
        <p className="mt-2 text-xs text-ink-soft">{card.hint}</p>
      </Card>)}
    </div>
    <DataState loading={false} error={query.error} retry={query.reload} />
  </>
}
