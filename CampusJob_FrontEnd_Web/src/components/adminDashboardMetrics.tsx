import type { ReactNode } from "react"
import { adminApi, type DashboardData } from "../api/admin"
import { dateTime, number, statusNames, useAdminQuery } from "./adminData"

type MetricIcon = "users" | "active" | "new" | "backup"

function Icon({ name }: { name: MetricIcon }) {
  const paths: Record<MetricIcon, ReactNode> = {
    users: <><circle cx="9" cy="8" r="3" /><path d="M3 20v-2a5 5 0 0 1 10 0v2H3ZM16 5a3 3 0 0 1 0 6M17 15a5 5 0 0 1 4 5" /></>,
    active: <><circle cx="12" cy="12" r="9" /><path d="m8 12 3 3 5-6" /></>,
    new: <><circle cx="9" cy="7" r="3" /><path d="M2 21v-3a6 6 0 0 1 12 0v3H2ZM19 7v6M16 10h6" /></>,
    backup: <><path d="M6 18a4 4 0 0 1-.7-8A7 7 0 0 1 19 8a5 5 0 0 1-1 10H6Z" /><path d="m9 12 3 3 4-4" /></>,
  }
  return <svg viewBox="0 0 24 24" className="size-5 shrink-0 text-current" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{paths[name]}</svg>
}

function SummaryCard({ label, icon, value, badge, hint, tone, children }: {
  label: string; icon: MetricIcon; value: string; badge?: ReactNode
  hint: string; tone: string; children: ReactNode
}) {
  const isNumericValue = /^[\d\s.,:]+$/.test(value)

  return (
    <section aria-label={label} className="flex min-h-[204px] min-w-0 flex-col rounded-xl border border-[#E2E8F0] bg-white p-5">
      <div className="flex items-center justify-between gap-2">
        <h2 className="text-[13px] font-medium text-[#64748B]">{label}</h2>
        <span className={`grid size-9 place-items-center rounded-lg ${tone}`}><Icon name={icon} /></span>
      </div>
      <div className="mt-3 flex flex-wrap items-center gap-2">
        <strong className={`break-words leading-tight text-navy ${isNumericValue ? "font-mono text-[28px] font-semibold tracking-tight" : "font-sans text-[24px] font-semibold tracking-normal"}`}>{value}</strong>
        {badge}
      </div>
      <p className="mt-1.5 text-xs leading-relaxed text-ink-soft">{hint}</p>
      <div className="mt-auto pt-5">
        <div className="flex h-11 flex-col justify-end border-t border-rule pt-3">{children}</div>
      </div>
    </section>
  )
}

const decimal = (value: number) => value.toLocaleString("vi-VN", { maximumFractionDigits: 1 })

function GrowthBadge({ current, previous, label }: { current: number; previous?: number; label: string }) {
  const change = previous === undefined ? null : previous > 0 ? (current - previous) * 100 / previous : current > 0 ? null : 0
  const negative = change !== null && change < 0
  const text = previous === undefined ? "—" : change === null ? "Mới" : `${change > 0 ? "+" : ""}${decimal(change)}%`
  return (
    <span title={label} aria-label={`${label}: ${text}`} className={`inline-flex items-center gap-1 rounded-md px-2 py-0.5 text-[11px] font-semibold ${previous === undefined ? "bg-[#F1F5F9] text-[#64748B]" : negative ? "bg-[#FEE2E2] text-[#B91C1C]" : "bg-[#DCFCE7] text-[#166534]"}`}>
      {change !== null && change !== 0 && <svg viewBox="0 0 16 16" className="size-3" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d={negative ? "m1 3 5 5 3-3 6 6M10 11h5V6" : "m1 12 5-5 3 3 6-6M10 4h5v5"} /></svg>}
      {text}
    </span>
  )
}

function RegistrationSparkline({ rows }: { rows: DashboardData["accountGrowth"] }) {
  if (!rows.length) return <span className="text-[10px] text-ink-soft">Chưa có dữ liệu đăng ký</span>
  const values = rows.map(row => row.newUsers)
  const max = Math.max(1, ...values)
  const points = values.map((value, index) => ({
    x: values.length > 1 ? index * 200 / (values.length - 1) : 100,
    y: 30 - value * 26 / max,
  }))
  // Horizontal tangents join the actual daily values without overshooting them.
  const line = points.reduce((path, point, index) => {
    if (!index) return `M ${point.x},${point.y}`
    const previous = points[index - 1]
    const middle = (previous.x + point.x) / 2
    return `${path} C ${middle},${previous.y} ${middle},${point.y} ${point.x},${point.y}`
  }, "")
  return <svg viewBox="0 0 200 34" className="h-9 w-full text-brand" preserveAspectRatio="none" role="img" aria-label="Lượng tài khoản đăng ký mới theo ngày trong kỳ"><title>{rows.map(row => `${row.date}: ${number(row.newUsers)} tài khoản`).join("; ")}</title>{points.length > 1 ? <><path d={`${line} L 200,34 L 0,34 Z`} fill="currentColor" opacity=".07" /><path d={line} fill="none" stroke="currentColor" strokeWidth="2" vectorEffect="non-scaling-stroke" strokeLinecap="round" strokeLinejoin="round" /></> : <circle cx={points[0].x} cy={points[0].y} r="2.5" fill="currentColor" />}</svg>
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
  const index = bytes === 0 ? 0 : Math.max(0, Math.min(units.length - 1, Math.floor(Math.log(bytes) / Math.log(1024))))
  return `${decimal(bytes / 1024 ** index)} ${units[index]}`
}

export default function AdminDashboardMetrics({ data, days }: { data: DashboardData; days: number }) {
  const comparison = previousPeriod(data)
  const previous = useAdminQuery(
    signal => adminApi.dashboard(comparison, signal),
    [comparison.fromDate, comparison.toDate, data.generatedAtUtc],
  )
  const latestBackup = data.latestBackup
  const backup = useAdminQuery(
    signal => latestBackup ? adminApi.backup(latestBackup.id, signal) : Promise.resolve(null),
    [latestBackup?.id, data.generatedAtUtc],
  )
  const activePercent = data.totalUsers ? data.activeUsers * 100 / data.totalUsers : 0
  const barMax = Math.max(1, ...data.accountGrowth.map(row => row.newUsers))
  const latestRegistration = data.accountGrowth.reduce((last, row, index) => row.newUsers > 0 ? index : last, -1)
  const backupDate = latestBackup ? new Date(/(?:Z|[+-]\d{2}:\d{2})$/i.test(latestBackup.createdAtUtc) ? latestBackup.createdAtUtc : latestBackup.createdAtUtc + "Z") : null
  const backupTime = backupDate && !Number.isNaN(backupDate.getTime()) ? backupDate.toLocaleTimeString("vi-VN", { timeZone: "Asia/Ho_Chi_Minh", hour: "2-digit", minute: "2-digit" }) : "Chưa có"
  const status = latestBackup?.status.toUpperCase()
  const backupTone = status === "COMPLETED" ? "bg-[#DCFCE7] text-[#166534]" : status === "FAILED" ? "bg-[#FEE2E2] text-[#B91C1C]" : "bg-[#FEF3C7] text-[#B45309]"
  const backupIconTone = status === "COMPLETED" ? "bg-[#DCFCE7] text-[#16A34A]" : status === "FAILED" ? "bg-[#FEE2E2] text-[#B91C1C]" : "bg-[#FEF3C7] text-[#B45309]"

  return (
    <>
      <SummaryCard label="Tổng người dùng" icon="users" value={number(data.totalUsers)} tone="bg-[#EFF6FF] text-[#2563EB]"
        badge={<GrowthBadge current={data.totalUsers} previous={Math.max(0, data.totalUsers - data.newUsers)} label="Tăng trưởng số tài khoản so với đầu kỳ" />}
        hint="Tăng trưởng so với đầu kỳ">
        <RegistrationSparkline rows={data.accountGrowth} />
      </SummaryCard>
      <SummaryCard label="Tài khoản hoạt động" icon="active" value={number(data.activeUsers)} tone="bg-[#DCFCE7] text-[#16A34A]"
        badge={<span className="rounded-md bg-[#DCFCE7] px-2 py-0.5 text-[11px] font-semibold text-[#166534]">{decimal(activePercent)}%</span>}
        hint={`Chiếm ${decimal(activePercent)}% tổng tài khoản`}>
        <div className="mb-1.5 flex items-center justify-between gap-2 text-[11px] font-medium text-[#64748B]"><span>Tỷ lệ kích hoạt tài khoản</span><b className="font-mono text-[#111827]">{decimal(activePercent)}%</b></div>
        <div role="progressbar" aria-label="Tỷ lệ tài khoản hoạt động" aria-valuemin={0} aria-valuemax={100} aria-valuenow={Math.min(100, Math.max(0, activePercent))} className="h-1.5 overflow-hidden rounded-full bg-[#E2E8F0]"><div className="h-full rounded-full bg-[#22C55E]" style={{ width: `${Math.min(100, Math.max(0, activePercent))}%` }} /></div>
      </SummaryCard>
      <SummaryCard label="Tài khoản mới" icon="new" value={number(data.newUsers)} tone="bg-[#EFF6FF] text-[#2563EB]"
        badge={<GrowthBadge current={data.newUsers} previous={previous.data?.newUsers} label={previous.error ? "Chưa tải được số liệu kỳ trước" : "Tăng trưởng đăng ký so với kỳ trước"} />}
        hint={days === 1 ? "Đăng ký trong hôm nay" : `Đăng ký trong ${days} ngày qua`}>
        <div className="flex h-7 items-end gap-1" role="img" aria-label="Biểu đồ đăng ký mới theo ngày">
          {data.accountGrowth.length ? data.accountGrowth.map((row, index) => <span key={row.date} className={`min-w-0 flex-1 rounded-t-sm ${index === latestRegistration ? "bg-[#2563EB]" : "bg-[#BFDBFE]"}`} style={{ height: row.newUsers > 0 ? `${row.newUsers * 100 / barMax}%` : "3px" }} title={`${row.date}: ${number(row.newUsers)} tài khoản mới`} />) : <span className="text-[11px] text-[#64748B]">Chưa có dữ liệu đăng ký</span>}
        </div>
      </SummaryCard>
      <SummaryCard label="Sao lưu gần nhất" icon="backup" value={backupTime} tone={backupIconTone}
        badge={status && <span className={`inline-flex items-center gap-1 rounded-full px-2 py-0.5 text-[11px] font-semibold ${backupTone}`}><span className="size-1.5 rounded-full bg-current" />{status === "COMPLETED" ? "Thành công" : statusNames[status] ?? status}</span>}
        hint={latestBackup ? dateTime(latestBackup.createdAtUtc) : "Chưa có bản sao lưu dữ liệu"}>
        <div className="flex items-center justify-between gap-2 text-[11px] font-medium text-[#64748B]"><span>Dung lượng sao lưu</span><span title={backup.error || undefined} className="whitespace-nowrap font-mono font-semibold text-[#111827]">{backup.loading && latestBackup ? "Đang tải…" : backupSize(backup.data?.sizeBytes)}</span></div>
      </SummaryCard>
    </>
  )
}
