import type { BackupSummary } from "../api/admin"
import { backupDate } from "../utils/backupPresentation"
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

  const latestCardBg =
    latestStatus === "FAILED"
      ? "border-rose-400/80 bg-pink/55"
      : latestStatus === "COMPLETED" && hoursSinceBackup <= 24
        ? "border-emerald-500/70 bg-mint/60"
        : "border-amber-500/75 bg-butter"

  const latestIconTone =
    latestStatus === "FAILED"
      ? "bg-white/75 text-[#b4235a]"
      : latestStatus === "COMPLETED" && hoursSinceBackup <= 24
        ? "bg-white/75 text-[#12793a]"
        : "bg-white/75 text-[#8a6a00]"

  const latestBadgeTone =
    latestStatus === "FAILED"
      ? "bg-white/80 text-[#b4235a]"
      : latestStatus === "COMPLETED"
        ? "bg-white/80 text-[#12793a]"
        : "bg-white/80 text-[#8a6a00]"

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
      cardBg: latestCardBg,
      iconTone: latestIconTone,
    },
    {
      title: "Chính sách lưu giữ & Kho lưu trữ",
      value: data ? `${number(data.completedBackups)} / 30 bản` : "—",
      badge: data && data.pendingBackups > 0 ? `${data.pendingBackups} đang chạy` : "Tự động dọn dẹp",
      badgeTone: "bg-white/80 text-brand",
      hint: data
        ? `Tổng ${number(data.totalBackups)} bản đã tạo · Chu kỳ lưu giữ 30 bản gần nhất (30 ngày)`
        : "Đang tải thống kê…",
      icon: "database",
      cardBg: "border-blue-400/80 bg-sky",
      iconTone: "bg-white/75 text-brand",
    },
    {
      title: "Lần khôi phục gần nhất",
      value: data ? (restore ? formatFriendlyMoment(restoreTimeRef) : "Chưa có") : "—",
      badge: restore ? (statusNames[restoreStatus] ?? restore.status) : undefined,
      badgeTone:
        restoreStatus === "COMPLETED"
          ? "bg-mint text-[#12793a]"
          : restoreStatus === "FAILED"
            ? "bg-pink text-[#b4235a]"
            : "bg-white/80 text-[#5b34c9]",
      hint: restore
        ? `${restore.startedAtUtc ? "Bắt đầu" : "Yêu cầu"} ${backupDate(restoreTimeRef)} lúc ${backupDate(restoreTimeRef, "time")} (GMT+7)`
        : data
          ? "Chưa phát sinh thao tác khôi phục nào"
          : "Đang tải thống kê…",
      icon: "restore",
      cardBg: "border-violet-400/80 bg-lilac",
      iconTone: "bg-white/75 text-[#5b34c9]",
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
          className={`flex min-h-40 min-w-0 flex-col justify-between rounded-[28px] border-2 ${card.cardBg} p-5 transition-all hover:shadow-[0_18px_40px_-28px_rgba(29,78,216,.45)]`}
        >
          <div>
            <div className="flex items-center justify-between gap-2">
              <h2 className="text-sm font-semibold text-navy">{card.title}</h2>
              <span className={`grid size-9 shrink-0 place-items-center rounded-2xl ${card.iconTone}`}>
                <BackupIcon name={card.icon} />
              </span>
            </div>
            <div className="mt-3 flex flex-wrap items-baseline gap-2">
              <p className="break-words font-display text-2xl sm:text-[26px] font-extrabold leading-snug text-navy">
                {card.value}
              </p>
              {card.badge && (
                <span className={`rounded-full px-3 py-1 text-xs font-bold ${card.badgeTone}`}>
                  {card.badge}
                </span>
              )}
            </div>
          </div>
          <p className="mt-3 text-xs leading-5 text-ink-soft">{card.hint}</p>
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
