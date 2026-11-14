import type { ReactNode } from "react"
import type { DashboardData } from "../api/admin"
import { Card } from "./seeker"
import { EmptyData, dateTime, number } from "./adminData"
import AdminRoleDistribution from "./AdminRoleDistribution"

function chartDay(date: string, short = true) {
  if (!short) return date.slice(5).split("-").reverse().join("/")
  const weekday = new Date(date + "T12:00:00Z").getUTCDay()
  return ["CN", "T2", "T3", "T4", "T5", "T6", "T7"][weekday] ?? date
}
function ChartHeader({ title, subtitle, children }: { title: string; subtitle: string; children?: ReactNode }) {
  return <div className="mb-4 flex flex-wrap items-start justify-between gap-3"><div className="min-w-0 flex-1"><h2 className="font-display text-lg font-bold text-navy">{title}</h2><p className="mt-1 text-sm text-ink-soft">{subtitle}</p></div>{children}</div>
}
function Legend({ children, color }: { children: ReactNode; color: string }) {
  return <span className="inline-flex items-center gap-1.5 text-xs font-semibold text-ink-soft"><i className="h-1.5 w-3 shrink-0 rounded-full" style={{ backgroundColor: color }} aria-hidden="true" />{children}</span>
}
function ArrowLink({ href, children }: { href: string; children: ReactNode }) {
  return <a href={href} className="inline-flex shrink-0 items-center gap-1 text-xs font-semibold text-brand hover:underline">{children}<svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M4 12h16m-6-6 6 6-6 6" /></svg></a>
}

function ActiveUserTrend({ data, days }: { data: DashboardData; days: number }) {
  const rows = data.activeUserTrend ?? []
  const maximum = Math.max(3, Math.ceil(Math.max(0, ...rows.map(row => row.activeUsers)) / 3) * 3)
  const left = 44, right = 588, top = 16, bottom = 208
  const points = rows.map((row, index) => ({
    ...row,
    x: rows.length === 1 ? (left + right) / 2 : left + index * (right - left) / (rows.length - 1),
    y: bottom - row.activeUsers * (bottom - top) / maximum,
  }))
  const line = points.map(point => `${point.x},${point.y}`).join(" ")
  const areaPoints = points.length > 1 ? `${points[0].x},${bottom} ${line} ${points[points.length - 1].x},${bottom}` : ""
  const peak = rows.reduce<(typeof rows)[number] | undefined>((best, row) => !best || row.activeUsers > best.activeUsers ? row : best, undefined)
  const average = rows.length ? rows.reduce((sum, row) => sum + row.activeUsers, 0) / rows.length : 0
  const labelStep = Math.max(1, Math.ceil(rows.length / 7))
  return <Card className="flex min-h-[420px] min-w-0 flex-col">
    <ChartHeader title="Xu hướng người dùng hoạt động" subtitle={`Người dùng có hoạt động được ghi nhận ${days === 1 ? "trong hôm nay" : `trong ${days} ngày qua`}`}><Legend color="#1d4ed8">Người dùng hoạt động</Legend></ChartHeader>
    <div className="flex flex-1 items-center">
      {rows.length ? <svg viewBox="0 0 600 240" className="h-64 w-full" role="img" aria-label="Số người dùng có hoạt động được ghi nhận theo ngày">
        <defs>
          <linearGradient id="adminTrendFill" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stopColor="#1d4ed8" stopOpacity=".22" />
            <stop offset="100%" stopColor="#1d4ed8" stopOpacity="0" />
          </linearGradient>
        </defs>
        {[0, 1, 2, 3].map(tick => {
          const y = bottom - tick * (bottom - top) / 3
          return <g key={tick}><line x1={left} x2={right} y1={y} y2={y} stroke="#d9e3f7" strokeDasharray="4 6" /><text x={left - 10} y={y + 4} textAnchor="end" fill="#64748B" fontSize="11" fontWeight="500">{number(maximum * tick / 3)}</text></g>
        })}
        {points.length > 1 && <><polygon points={areaPoints} fill="url(#adminTrendFill)" /><polyline points={line} fill="none" stroke="#1d4ed8" strokeWidth="3" strokeLinecap="round" strokeLinejoin="round" /></>}
        {points.map((point, index) => {
          const isLast = index === points.length - 1
          return <g key={point.date}><circle cx={point.x} cy={point.y} r={isLast ? "6" : "4"} fill={isLast ? "#ffd426" : "#ffffff"} stroke={isLast ? "#0a1a4a" : "#1d4ed8"} strokeWidth="2.5"><title>{chartDay(point.date, false)}: {number(point.activeUsers)} người dùng</title></circle>{(index % labelStep === 0 || isLast) && <text x={point.x} y={230} textAnchor="middle" fill="#64748B" fontSize="11" fontWeight="500">{chartDay(point.date, days <= 7)}</text>}</g>
        })}
      </svg> : <div className="grid min-h-60 w-full place-items-center text-center text-xs text-ink-soft">Chưa có dữ liệu hoạt động theo ngày.</div>}
    </div>
    <div className="mt-4 flex flex-wrap items-center justify-between gap-2 rounded-2xl bg-snow px-4 py-3 text-xs leading-relaxed text-ink-soft">
      {peak ? <><span>{peak.activeUsers > 0 ? <>Cao nhất vào {chartDay(peak.date, false)} với <b className="text-navy">{number(peak.activeUsers)}</b> người dùng hoạt động.</> : "Chưa ghi nhận hoạt động người dùng trong kỳ."}</span><span>Bình quân: <strong className="font-bold text-navy">{average.toLocaleString("vi-VN", { maximumFractionDigits: 1 })}</strong> người dùng/ngày</span></> : <span>Hoạt động theo ngày được tổng hợp từ nhật ký hệ thống.</span>}
    </div>
  </Card>
}

function AccountGrowth({ data, days }: { data: DashboardData; days: number }) {
  const rows = data.accountGrowth
  const split = rows.length > 0 && rows.every(row => typeof row.newJobSeekers === "number" && typeof row.newRecruiters === "number")
  const maxValue = Math.max(0, ...rows.flatMap(row => split ? [row.newJobSeekers ?? 0, row.newRecruiters ?? 0] : [row.newUsers]))
  const maximum = Math.max(3, Math.ceil(maxValue / 3) * 3)
  const left = 38, right = 490, top = 16, bottom = 208
  const column = (right - left) / Math.max(1, rows.length)
  const barWidth = Math.min(14, column * .28)
  const labelStep = Math.max(1, Math.ceil(rows.length / 7))
  const previous = data.previousNewUsers
  const change = previous === undefined ? null : previous === 0 ? data.newUsers === 0 ? 0 : null : (data.newUsers - previous) * 100 / previous
  const comparison = previous === undefined ? null : change === null ? "Mới so với kỳ trước" : `${change > 0 ? "+" : ""}${change.toLocaleString("vi-VN", { maximumFractionDigits: 1 })}% so với kỳ trước`
  return <Card className="flex min-w-0 flex-col">
    <ChartHeader title="Tăng trưởng tài khoản mới" subtitle={split ? "So sánh lượng đăng ký mới của Người tìm việc và Nhà tuyển dụng" : "Số tài khoản đăng ký mới theo ngày"}>
      <div className="flex shrink-0 flex-wrap gap-3"><Legend color="#1d4ed8">{split ? "Người tìm việc" : "Đăng ký mới"}</Legend>{split && <Legend color="#8b5cf6">Nhà tuyển dụng</Legend>}</div>
    </ChartHeader>
    <div className="flex flex-1 items-center">
      {rows.length ? <svg viewBox="0 0 500 240" className="h-64 w-full" role="img" aria-label={split ? "Đăng ký mới của người tìm việc và nhà tuyển dụng theo ngày" : "Đăng ký tài khoản mới theo ngày"}>
        {[0, 1, 2, 3].map(tick => {
          const y = bottom - tick * (bottom - top) / 3
          return <g key={tick}><line x1={left} x2={right} y1={y} y2={y} stroke="#d9e3f7" strokeDasharray="4 6" /><text x={left - 8} y={y + 4} textAnchor="end" fill="#64748B" fontSize="11" fontWeight="500">{number(maximum * tick / 3)}</text></g>
        })}
        {rows.map((row, index) => {
          const center = left + (index + .5) * column
          const values = split ? [row.newJobSeekers ?? 0, row.newRecruiters ?? 0] : [row.newUsers]
          return <g key={row.date}>{values.map((value, series) => {
            const height = value * (bottom - top) / maximum
            const x = split ? center + (series === 0 ? -barWidth - 2 : 2) : center - barWidth / 2
            return <rect key={series} x={x} y={bottom - height} width={barWidth} height={height} rx="4" fill={series === 0 ? "#1d4ed8" : "#8b5cf6"}><title>{chartDay(row.date, false)} · {split ? series === 0 ? "Người tìm việc" : "Nhà tuyển dụng" : "Tài khoản mới"}: {number(value)}</title></rect>
          })}{(index % labelStep === 0 || index === rows.length - 1) && <text x={center} y={230} textAnchor="middle" fill="#64748B" fontSize="11" fontWeight="500">{chartDay(row.date, days <= 7)}</text>}</g>
        })}
      </svg> : <EmptyData>Chưa có tài khoản đăng ký trong kỳ.</EmptyData>}
    </div>
    <div className="mt-4 flex flex-wrap items-center justify-between gap-3 rounded-2xl bg-snow px-4 py-3 text-xs text-ink-soft"><span>Tổng đăng ký toàn hệ thống: <b className="font-bold text-navy">{number(data.newUsers)} tài khoản</b></span>{comparison && <span className={`font-semibold ${change !== null && change < 0 ? "text-danger" : "text-[#12793a]"}`}>{comparison}</span>}</div>
  </Card>
}

const activityTitles: Record<string, string> = {
  ACCOUNT_CREATED: "Tài khoản người dùng được tạo", USER_CREATED: "Tài khoản người dùng được tạo", USER_REGISTERED: "Người dùng đăng ký tài khoản",
  ACCOUNT_UPDATED: "Tài khoản được cập nhật", USER_UPDATED: "Tài khoản được cập nhật", PROFILE_UPDATED: "Hồ sơ người dùng được cập nhật",
  POLICY_UPDATED: "Quy tắc kiểm duyệt được cập nhật", AI_POLICY_UPDATED: "Quy tắc kiểm duyệt được cập nhật", AI_MODERATION_POLICY_UPDATED: "Quy tắc kiểm duyệt được cập nhật",
  BACKUP_COMPLETED: "Sao lưu dữ liệu thành công", BACKUP_FAILED: "Sao lưu dữ liệu thất bại", LOGIN_SUCCESS: "Người dùng đăng nhập", LOGIN_FAILED: "Đăng nhập không thành công",
  LOGIN_REJECTED: "Đăng nhập bị từ chối", SYSTEM_ERROR: "Lỗi hệ thống",
}
function ActivityIcon({ event }: { event: string }) {
  let shape: ReactNode = <><path d="M4 6h16M4 12h16M4 18h16" /><circle cx="9" cy="6" r="2" /><circle cx="15" cy="12" r="2" /><circle cx="9" cy="18" r="2" /></>
  if (event.includes("BACKUP")) shape = <><ellipse cx="12" cy="5" rx="8" ry="3" /><path d="M4 5v14c0 4 16 4 16 0V5M4 12c0 4 16 4 16 0" /></>
  else if (event.includes("ACCOUNT") || event.includes("USER") || event.includes("REGISTER") || event.includes("LOGIN")) shape = <><circle cx="8" cy="7" r="3" /><path d="M2 21v-3a6 6 0 0 1 12 0v3H2ZM19 8v6m-3-3h6" /></>
  return <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{shape}</svg>
}
function utcTime(value: string) {
  return new Date(/(?:Z|[+-]\d{2}:\d{2})$/i.test(value) ? value : value + "Z").getTime()
}
function relativeTime(value: string, asOf: string) {
  const difference = utcTime(asOf) - utcTime(value)
  if (!Number.isFinite(difference) || difference < 0) return dateTime(value)
  const minutes = Math.floor(difference / 60000)
  if (minutes < 1) return "Vừa xong"
  if (minutes < 60) return `${minutes} phút trước`
  if (minutes < 1440) return `${Math.floor(minutes / 60)} giờ trước`
  if (minutes < 10080) return `${Math.floor(minutes / 1440)} ngày trước`
  return dateTime(value)
}
const activityTones = [
  "bg-sky text-brand",
  "bg-lilac text-[#5b34c9]",
  "bg-butter text-[#8a6a00]",
  "bg-mint text-[#12793a]",
] as const

function RecentActivities({ data }: { data: DashboardData }) {
  return <Card className="min-w-0">
    <ChartHeader title="Hoạt động gần đây" subtitle="Các sự kiện hệ thống đáng chú ý"><ArrowLink href="/admin/logs">Xem nhật ký</ArrowLink></ChartHeader>
    {data.recentActivities.length ? <ul className="divide-y divide-slate-100">{data.recentActivities.slice(0, 4).map((activity, index) => {
      const type = activity.eventType.toUpperCase().replace(/\./g, "_")
      const tone = activityTones[index % activityTones.length]
      return <li key={activity.id} className="flex items-center gap-3 py-4 first:pt-2 last:pb-1">
        <span className={`grid size-10 shrink-0 place-items-center rounded-2xl ${tone}`}><ActivityIcon event={type} /></span>
        <div className="min-w-0 flex-1"><p className="break-words text-sm font-semibold text-navy">{activityTitles[type] ?? activity.eventType}</p><p className="mt-1 break-words text-xs text-ink-soft">{activity.message || activity.actorDisplayName || activity.actorUserId || "Hệ thống"}</p></div>
        <time dateTime={activity.createdAtUtc} title={dateTime(activity.createdAtUtc)} className="max-w-24 shrink-0 text-right font-mono text-[11px] leading-relaxed text-ink-soft">{relativeTime(activity.createdAtUtc, data.generatedAtUtc)}</time>
      </li>
    })}</ul> : <EmptyData>Chưa ghi nhận hoạt động.</EmptyData>}
  </Card>
}

export default function AdminDashboardContent({ data, days }: { data: DashboardData; days: number }) {
  return <>
    <div className="mt-6 grid gap-6 xl:grid-cols-[minmax(0,1fr)_320px]"><ActiveUserTrend data={data} days={days} /><AdminRoleDistribution totalUsers={data.totalUsers} roles={data.roleDistribution} /></div>
    <div className="mt-6 grid gap-6 xl:grid-cols-2"><AccountGrowth data={data} days={days} /><RecentActivities data={data} /></div>
  </>
}
