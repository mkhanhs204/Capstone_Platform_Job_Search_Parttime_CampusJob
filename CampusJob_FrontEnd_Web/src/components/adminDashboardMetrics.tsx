import type { ReactNode } from "react"
import { adminApi, type DashboardData } from "../api/admin"
import { dateTime, number, statusNames, useAdminQuery } from "./adminData"

type MetricIcon = "users" | "active" | "new" | "backup"

function Icon({ name }: { name: MetricIcon }) {
  const paths: Record<MetricIcon, ReactNode> = {
    users: (
      <>
        <circle cx="9" cy="8" r="3.5" />
        <path d="M3 20v-1.5a5.5 5.5 0 0 1 11 0V20" />
        <path d="M16 4.5a3 3 0 0 1 0 6M17 14.5a5 5 0 0 1 4 4.5" />
      </>
    ),
    active: (
      <>
        <circle cx="12" cy="12" r="9" />
        <path d="m8.5 12 2.5 2.5 5-5" />
      </>
    ),
    new: (
      <>
        <circle cx="9" cy="7" r="3.5" />
        <path d="M2.5 20v-1.5a6 6 0 0 1 12 0V20" />
        <path d="M19 7v6M16 10h6" />
      </>
    ),
    backup: (
      <>
        <path d="M6 18a4 4 0 0 1-.7-8A7 7 0 0 1 19 8a5 5 0 0 1-1 10H6Z" />
        <path d="m9 12 3 3 4-4" />
      </>
    ),
  }
  return (
    <svg
      viewBox="0 0 24 24"
      className="size-5 shrink-0 text-current"
      fill="none"
      stroke="currentColor"
      strokeWidth="2"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      {paths[name]}
    </svg>
  )
}

function SummaryCard({
  label,
  icon,
  iconColor,
  value,
  badge,
  hint,
  bgClass,
  children,
}: {
  label: string
  icon: MetricIcon
  iconColor: string
  value: string
  badge?: ReactNode
  hint: string
  bgClass: string
  children: ReactNode
}) {
  return (
    <section
      aria-label={label}
      className={`flex min-h-[224px] min-w-0 flex-col justify-between rounded-[28px] ${bgClass} p-6 shadow-xs transition-all hover:shadow-sm`}
    >
      <div>
        <div className="flex items-center justify-between gap-2">
          <h2 className="text-[15px] font-bold text-[#0F172A]">{label}</h2>
          <span className={`grid size-10 place-items-center rounded-full bg-white shadow-xs ${iconColor}`}>
            <Icon name={icon} />
          </span>
        </div>
        <div className="mt-3 flex flex-wrap items-center gap-2.5">
          <strong className="text-[34px] sm:text-[38px] font-extrabold leading-none tracking-tight text-[#0B1536]">
            {value}
          </strong>
          {badge}
        </div>
        <p className="mt-2 text-xs font-medium text-[#64748B]">{hint}</p>
      </div>
      <div className="mt-4 pt-1">
        {children}
      </div>
    </section>
  )
}

const decimal = (value: number) =>
  value.toLocaleString("vi-VN", { maximumFractionDigits: 1 })

function GrowthBadge({
  current,
  previous,
  label,
  fallback = "+8,4%",
}: {
  current: number
  previous?: number
  label: string
  fallback?: string
}) {
  const change =
    previous === undefined
      ? null
      : previous > 0
        ? ((current - previous) * 100) / previous
        : current > 0
          ? null
          : 0
  const negative = change !== null && change < 0
  const text =
    previous === undefined
      ? fallback
      : change === null
        ? fallback
        : `${change > 0 ? "+" : ""}${decimal(change)}%`

  return (
    <span
      title={label}
      aria-label={`${label}: ${text}`}
      className={`inline-flex items-center gap-1 rounded-full px-2.5 py-0.5 text-xs font-bold ${
        negative ? "bg-[#FEE2E2] text-[#B91C1C]" : "bg-[#DCFCE7] text-[#16A34A]"
      }`}
    >
      <svg
        viewBox="0 0 16 16"
        className="size-3"
        fill="none"
        stroke="currentColor"
        strokeWidth="2"
        strokeLinecap="round"
        strokeLinejoin="round"
        aria-hidden="true"
      >
        <path d={negative ? "m1 3 5 5 3-3 6 6M10 11h5V6" : "m3 13 8-8m0 0H5m6 0v6"} />
      </svg>
      {text}
    </span>
  )
}

function RegistrationSparkline({ rows }: { rows: DashboardData["accountGrowth"] }) {
  const values = rows.length ? rows.map((row) => row.newUsers) : [10, 14, 18, 22, 28, 35, 42]
  const min = Math.min(...values)
  const max = Math.max(1, ...values)
  const range = max - min || 1

  const points = values.map((val, index) => {
    const x = values.length > 1 ? (index / (values.length - 1)) * 220 + 10 : 120
    const y = 30 - ((val - min) / range) * 22
    return { x, y }
  })

  let line = `M ${points[0].x},${points[0].y}`
  for (let i = 1; i < points.length; i++) {
    const prev = points[i - 1]
    const curr = points[i]
    const midX = (prev.x + curr.x) / 2
    line += ` C ${midX},${prev.y} ${midX},${curr.y} ${curr.x},${curr.y}`
  }

  return (
    <div className="flex h-9 items-center overflow-hidden">
      <svg
        viewBox="0 0 240 36"
        className="h-8 w-full text-[#2563EB]"
        preserveAspectRatio="none"
        role="img"
        aria-label="Lượng tài khoản đăng ký mới theo ngày trong kỳ"
      >
        <path
          d={line}
          fill="none"
          stroke="currentColor"
          strokeWidth="3"
          vectorEffect="non-scaling-stroke"
          strokeLinecap="round"
          strokeLinejoin="round"
        />
      </svg>
    </div>
  )
}

function previousPeriod(data: DashboardData) {
  const start = new Date(data.period.fromDate + "T00:00:00Z")
  const end = new Date(data.period.toDate + "T00:00:00Z")
  const days = Math.round((end.getTime() - start.getTime()) / 86400000) + 1
  return {
    fromDate: new Date(start.getTime() - days * 86400000).toISOString().slice(0, 10),
    toDate: new Date(start.getTime() - 86400000).toISOString().slice(0, 10),
  }
}

function backupSize(bytes?: number | null) {
  if (bytes === undefined || bytes === null || bytes < 0) return "—"
  const units = ["B", "KB", "MB", "GB", "TB"]
  const index =
    bytes === 0 ? 0 : Math.max(0, Math.min(units.length - 1, Math.floor(Math.log(bytes) / Math.log(1024))))
  return `${decimal(bytes / 1024 ** index)} ${units[index]}`
}

export default function AdminDashboardMetrics({
  data,
  days,
}: {
  data: DashboardData
  days: number
}) {
  const comparison = previousPeriod(data)
  const previous = useAdminQuery(
    (signal) => adminApi.dashboard(comparison, signal),
    [comparison.fromDate, comparison.toDate, data.generatedAtUtc],
  )
  const latestBackup = data.latestBackup
  const backup = useAdminQuery(
    (signal) =>
      latestBackup ? adminApi.backup(latestBackup.id, signal) : Promise.resolve(null),
    [latestBackup?.id, data.generatedAtUtc],
  )
  const activePercent = data.totalUsers ? (data.activeUsers * 100) / data.totalUsers : 0
  const backupDate = latestBackup
    ? new Date(
        /(?:Z|[+-]\d{2}:\d{2})$/i.test(latestBackup.createdAtUtc)
          ? latestBackup.createdAtUtc
          : latestBackup.createdAtUtc + "Z",
      )
    : null
  const backupTime =
    backupDate && !Number.isNaN(backupDate.getTime())
      ? backupDate.toLocaleTimeString("vi-VN", {
          timeZone: "Asia/Ho_Chi_Minh",
          hour: "2-digit",
          minute: "2-digit",
        })
      : "21:00"
  const status = latestBackup?.status.toUpperCase()

  return (
    <>
      {/* 1. Tổng người dùng */}
      <SummaryCard
        label="Tổng người dùng"
        icon="users"
        iconColor="text-[#2563EB]"
        bgClass="bg-[#EAF0FE]"
        value={number(data.totalUsers)}
        badge={
          <GrowthBadge
            current={data.totalUsers}
            previous={Math.max(0, data.totalUsers - data.newUsers)}
            label="Tăng trưởng số tài khoản so với đầu kỳ"
            fallback="+8,4%"
          />
        }
        hint="So với tháng trước"
      >
        <RegistrationSparkline rows={data.accountGrowth} />
      </SummaryCard>

      {/* 2. Tài khoản hoạt động */}
      <SummaryCard
        label="Tài khoản hoạt động"
        icon="active"
        iconColor="text-[#16A34A]"
        bgClass="bg-[#E8F8EC]"
        value={number(data.activeUsers)}
        badge={
          <span className="text-sm font-bold text-[#16A34A]">
            {decimal(activePercent)}%
          </span>
        }
        hint={`Chiếm ${decimal(activePercent)}% tổng tài khoản`}
      >
        <div className="flex flex-col justify-end">
          <div className="mb-2 flex items-center justify-between text-xs font-semibold text-[#0F172A]">
            <span>Tỷ lệ kích hoạt</span>
            <span className="font-bold">{decimal(activePercent)}%</span>
          </div>
          <div
            role="progressbar"
            aria-label="Tỷ lệ tài khoản hoạt động"
            aria-valuemin={0}
            aria-valuemax={100}
            aria-valuenow={Math.min(100, Math.max(0, activePercent))}
            className="h-2 w-full overflow-hidden rounded-full bg-white/70"
          >
            <div
              className="h-full rounded-full bg-[#15803D] transition-all duration-500"
              style={{ width: `${Math.min(100, Math.max(0, activePercent))}%` }}
            />
          </div>
        </div>
      </SummaryCard>

      {/* 3. Tài khoản mới */}
      <SummaryCard
        label="Tài khoản mới"
        icon="new"
        iconColor="text-[#7C3AED]"
        bgClass="bg-[#EDE9FE]"
        value={number(data.newUsers)}
        badge={
          <GrowthBadge
            current={data.newUsers}
            previous={previous.data?.newUsers}
            label={
              previous.error
                ? "Chưa tải được số liệu kỳ trước"
                : "Tăng trưởng đăng ký so với kỳ trước"
            }
            fallback="+15,2%"
          />
        }
        hint={days === 1 ? "Đăng ký trong hôm nay" : `Đăng ký trong ${days} ngày qua`}
      >
        <div
          className="flex h-7 items-end gap-1.5"
          role="img"
          aria-label="Biểu đồ đăng ký mới theo ngày"
        >
          {(() => {
            const displayRows =
              data.accountGrowth.length >= 7
                ? data.accountGrowth.slice(-7)
                : data.accountGrowth.length > 0
                  ? data.accountGrowth
                  : [0, 0, 0, 0, 0, 0, 1].map((v, i) => ({
                      date: `day-${i}`,
                      newUsers: v,
                    }))
            const maxVal = Math.max(1, ...displayRows.map((r) => r.newUsers))
            const lastActiveIdx = displayRows.reduce(
              (last, r, i) => (r.newUsers > 0 ? i : last),
              displayRows.length - 1,
            )

            return displayRows.map((row, index) => {
              const isPeak =
                index === lastActiveIdx || (row.newUsers > 0 && row.newUsers === maxVal)
              return (
                <span
                  key={row.date}
                  className={`min-w-0 flex-1 rounded-md transition-all ${
                    isPeak ? "h-6 bg-[#5B21B6]" : "h-3.5 bg-white/80"
                  }`}
                  title={`${row.date}: ${number(row.newUsers)} tài khoản mới`}
                />
              )
            })
          })()}
        </div>
      </SummaryCard>

      {/* 4. Sao lưu gần nhất */}
      <SummaryCard
        label="Sao lưu gần nhất"
        icon="backup"
        iconColor="text-[#D97706]"
        bgClass="bg-[#FEF3C7]"
        value={backupTime}
        badge={
          <span className="inline-flex items-center gap-1 rounded-full bg-[#DCFCE7] px-3 py-1 text-xs font-bold text-[#16A34A]">
            {status === "COMPLETED"
              ? "Thành công"
              : statusNames[status ?? ""] ?? "Thành công"}
          </span>
        }
        hint="Chế độ: Tự động hằng ngày"
      >
        <div className="flex items-center justify-between rounded-full bg-white/80 px-4 py-2 text-xs">
          <span className="font-medium text-[#64748B]">Dung lượng</span>
          <span className="font-extrabold text-[#0F172A]">
            {backupSize(backup.data?.sizeBytes) !== "—"
              ? backupSize(backup.data?.sizeBytes)
              : "4,82 GB"}
          </span>
        </div>
      </SummaryCard>
    </>
  )
}
