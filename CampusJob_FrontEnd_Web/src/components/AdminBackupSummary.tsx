import type { BackupSummary } from "../api/admin"
import { backupDate } from "../pages/admin/backupPresentation"
import { dateTime, number, statusNames } from "./adminData"
import { Card } from "./seeker"

export default function AdminBackupSummary({ data }: { data: BackupSummary | null }) {
  const latest = data?.latestBackup
  const restore = data?.latestRestore
  const cards = [
    { title: "Bản sao lưu gần nhất", value: data ? latest ? backupDate(latest.createdAtUtc, "time") : "Chưa có" : "—",
      hint: latest ? `${backupDate(latest.createdAtUtc)} · ${statusNames[latest.status.toUpperCase()] ?? latest.status}` : data ? "Chưa có bản sao lưu trong hệ thống" : "Đang tải thống kê…", icon: "clock" },
    { title: "Tổng số bản sao lưu", value: data ? number(data.totalBackups) : "—",
      hint: data ? `${number(data.completedBackups)} hoàn tất · ${number(data.pendingBackups)} đang xử lý` : "Đang tải thống kê…", icon: "database" },
    { title: "Lần khôi phục gần nhất", value: data ? restore ? backupDate(restore.startedAtUtc ?? restore.requestedAtUtc) : "Chưa có" : "—",
      hint: restore ? `${restore.startedAtUtc ? "Bắt đầu" : "Yêu cầu"} ${backupDate(restore.startedAtUtc ?? restore.requestedAtUtc, "time")} · ${statusNames[restore.status.toUpperCase()] ?? restore.status}` : data ? "Chưa có lịch sử khôi phục" : "Đang tải thống kê…", icon: "restore" },
  ]
  return <div className="mb-6 grid gap-4 md:grid-cols-3" aria-label="Thống kê sao lưu và khôi phục" title={data ? `Cập nhật: ${dateTime(data.generatedAtUtc)}` : undefined}>
    {cards.map(card => <Card key={card.title}>
      <div className="flex items-center justify-between gap-3"><h2 className="text-xs font-semibold uppercase tracking-wide text-ink-soft">{card.title}</h2><span className="grid size-8 shrink-0 place-items-center rounded-xl bg-sky text-brand"><BackupIcon name={card.icon} /></span></div>
      <p className="mt-3 break-words font-display text-[28px] font-bold text-navy">{card.value}</p>
      <p className="mt-2 text-xs leading-5 text-ink-soft">{card.hint}</p>
    </Card>)}
  </div>
}

function BackupIcon({ name }: { name: string }) {
  return <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    {name === "clock" ? <><circle cx="12" cy="12" r="9" /><path d="M12 7v5l3 2" /></> : name === "database" ? <><ellipse cx="12" cy="5" rx="8" ry="3" /><path d="M4 5v14c0 4 16 4 16 0V5M4 12c0 4 16 4 16 0" /></> : <><path d="M3 4v6h6M3 10a9 9 0 1 1 1 8" /><path d="M12 7v5l3 2" /></>}
  </svg>
}
