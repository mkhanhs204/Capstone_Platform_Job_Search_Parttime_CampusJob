import type { BackupSummary } from "../api/admin"
import { backupDate } from "../pages/admin/backupPresentation"
import { dateTime, number, statusNames } from "./adminData"

function parseUtc(value?: string | null): Date | null {
  if (!value) return null
  const d = new Date(/(?:Z|[+-][0-9]{2}:[0-9]{2})$/i.test(value) ? value : value + "Z")
  return Number.isNaN(d.getTime()) ? null : d
}

function formatFriendlyMoment(value?: string | null): string {
  const d = parseUtc(value)
  if (!d) return "Chưa có"
  const now = new Date()
  const diffMs = now.getTime() - d.getTime()
  const diffHours = Math.floor(diffMs / 3600000)
  const timeStr = backupDate(value, "time")
  const dateStr = backupDate(value, "date")
  const todayStr = backupDate(now.toISOString(), "date")

  if (dateStr === todayStr) {
    if (diffHours >= 0 && diffHours < 1) {
      const mins = Math.max(1, Math.floor(diffMs / 60000))
      return `Hôm nay, ${timeStr} (${mins}p trước)`
    }
    return `Hôm nay, ${timeStr}`
  }
  return `${dateStr} ${timeStr}`
}

export default function AdminBackupSummary({ data }: { data: BackupSummary | null }) {
  const latest = data?.latestBackup
  const restore = data?.latestRestore

  const latestDate = parseUtc(latest?.createdAtUtc)
  const hoursSinceBackup = latestDate ? (Date.now() - latestDate.getTime()) / 3600000 : Infinity
  const latestStatus = latest?.status.toUpperCase() ?? ""

  const latestIconTone =
    latestStatus === "FAILED"
      ? "bg-[#FEE2E2] text-[#DC2626]"
      : latestStatus === "COMPLETED" && hoursSinceBackup <= 24
        ? "bg-[#DCFCE7] text-[#16A34A]"
        : "bg-[#FEF3C7] text-[#B45309]"

  const latestBadgeTone =
    latestStatus === "FAILED"
      ? "bg-[#FEE2E2] text-[#B91C1C]"
      : latestStatus === "COMPLETED"
        ? "bg-[#DCFCE7] text-[#166534]"
        : "bg-[#FEF3C7] text-[#92400E]"

  const restoreTimeRef = restore?.startedAtUtc ?? restore?.requestedAtUtc
  const restoreStatus = restore?.status.toUpperCase() ?? ""

  const cards = [
    {
      title: "Bản sao lưu gần nhất",
      value: data ? (latest ? formatFriendlyMoment(latest.createdAtUtc) : "Chưa có") : "—",
      badge: latest ? (statusNames[latestStatus] ?? latest.status) : undefined,
      badgeTone: latestBadgeTone,
      hint: latest
        ? `${backupDate(latest.createdAtUtc)} lúc ${backupDate(latest.createdAtUtc, "time")} (GMT+7) · Toàn vẹn SHA-256`
        : data
          ? "Chưa có bản sao lưu trong hệ thống"
          : "Đang tải thống kê…",
      icon: "clock",
      iconTone: latestIconTone,
    },
    {
      title: "Chính sách lưu giữ & Kho lưu trữ",
      value: data ? `${number(data.completedBackups)} / 30 bản` : "—",
      badge: data && data.pendingBackups > 0 ? `${data.pendingBackups} đang chạy` : "Tự động dọn dẹp",
      badgeTone: data && data.pendingBackups > 0 ? "bg-[#DBEAFE] text-[#1D4ED8]" : "bg-[#EFF6FF] text-[#1D4ED8]",
      hint: data
        ? `Tổng ${number(data.totalBackups)} bản đã tạo · Chu kỳ lưu giữ 30 bản gần nhất (30 ngày)`
        : "Đang tải thống kê…",
      icon: "database",
      iconTone: "bg-[#EFF6FF] text-[#2563EB]",
    },
    {
      title: "Lần khôi phục gần nhất",
      value: data ? (restore ? formatFriendlyMoment(restoreTimeRef) : "Chưa có") : "—",
      badge: restore ? (statusNames[restoreStatus] ?? restore.status) : undefined,
      badgeTone:
        restoreStatus === "COMPLETED"
          ? "bg-[#DCFCE7] text-[#166534]"
          : restoreStatus === "FAILED"
            ? "bg-[#FEE2E2] text-[#B91C1C]"
            : "bg-[#DBEAFE] text-[#1D4ED8]",
      hint: restore
        ? `${restore.startedAtUtc ? "Bắt đầu" : "Yêu cầu"} ${backupDate(restoreTimeRef)} lúc ${backupDate(restoreTimeRef, "time")} (GMT+7)`
        : data
          ? "Chưa phát sinh thao tác khôi phục nào"
          : "Đang tải thống kê…",
      icon: "restore",
      iconTone: "bg-[#EFF6FF] text-[#2563EB]",
    },
  ]

  return (
    <div
      className="mb-6 grid gap-4 md:grid-cols-3"
      aria-label="Thống kê sao lưu và khôi phục"
      title={data ? `Cập nhật: ${dateTime(data.generatedAtUtc)}` : undefined}
    >
      {cards.map((card) => (
        <section
          key={card.title}
          className="flex min-w-0 flex-col rounded-xl border border-[#E2E8F0] bg-white p-5"
        >
          <div className="flex items-center justify-between gap-3">
            <h2 className="text-xs font-semibold uppercase tracking-wide text-[#64748B]">{card.title}</h2>
            <span className={`grid size-9 shrink-0 place-items-center rounded-lg ${card.iconTone}`}>
              <BackupIcon name={card.icon} />
            </span>
          </div>
          <div className="mt-3 flex flex-wrap items-baseline gap-2">
            <p className="break-words font-display text-2xl font-bold tracking-tight text-[#111827]">
              {card.value}
            </p>
            {card.badge && (
              <span className={`rounded-md px-2 py-0.5 text-[11px] font-semibold ${card.badgeTone}`}>
                {card.badge}
              </span>
            )}
          </div>
          <p className="mt-2 text-xs leading-5 text-[#64748B]">{card.hint}</p>
        </section>
      ))}
    </div>
  )
}

function BackupIcon({ name }: { name: string }) {
  return (
    <svg
      viewBox="0 0 24 24"
      className="size-4"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.8"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      {name === "clock" ? (
        <>
          <circle cx="12" cy="12" r="9" />
          <path d="M12 7v5l3 2" />
        </>
      ) : name === "database" ? (
        <>
          <ellipse cx="12" cy="5" rx="8" ry="3" />
          <path d="M4 5v14c0 4 16 4 16 0V5M4 12c0 4 16 4 16 0" />
        </>
      ) : (
        <>
          <path d="M3 4v6h6M3 10a9 9 0 1 1 1 8" />
          <path d="M12 7v5l3 2" />
        </>
      )}
    </svg>
  )
}
