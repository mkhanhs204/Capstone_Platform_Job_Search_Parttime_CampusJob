import { useState, type ReactNode } from "react"
import type { AccountStatus, AdminReportData } from "../api/admin"
import { reportDate, reportGrowthBuckets, reportPercent, type GrowthUnit } from "../pages/admin/reportMetrics"
import { number, roleNames, statusNames } from "./adminData"
import { Card } from "./seeker"

export default function AdminReportContent({ data }: { data: AdminReportData }) {
  const [unit, setUnit] = useState<GrowthUnit>("month")
  const count = (status: AccountStatus) => data.statusDistribution.find(row => row.status === status)?.count ?? 0
  const locked = count("BLOCKED") + count("SUSPENDED")
  const privileged = data.roleDistribution.filter(row => ["ADMIN", "MANAGER"].includes(row.role)).reduce((sum, row) => sum + row.totalUsers, 0)
  const regular = data.totalUsers - privileged
  const change = data.previousNewUsers ?
    ((data.newUsers - data.previousNewUsers) * 100 / data.previousNewUsers).toLocaleString("vi-VN", { maximumFractionDigits: 1 }) + "% so với kỳ trước"
    : data.newUsers ? "Có tài khoản mới trong kỳ" : "Chưa có tài khoản mới trong kỳ"
  const metrics = [
    { title: "Người dùng mới", value: data.newUsers, hint: change, tone: "bg-sky", icon: "new" },
    { title: "Tổng tài khoản", value: data.totalUsers, hint: "Đếm toàn bộ tài khoản hiện tại", tone: "bg-butter", icon: "users" },
    { title: "Tài khoản hoạt động", value: data.activeUsers, hint: `${reportPercent(data.activeUsers, data.totalUsers)} tổng tài khoản · Đã xác minh email`, tone: "bg-mint", icon: "active" },
    { title: "Tài khoản đã khóa", value: locked, hint: `${reportPercent(locked, data.totalUsers)} tổng tài khoản · Tạm khóa + Đã chặn`, tone: "bg-pink", icon: "locked" },
  ]
  const statusCards: { status: AccountStatus; code: string; tone: string }[] = [
    { status: "ACTIVE", code: "ACTIVE", tone: "bg-mint" },
    { status: "PENDING_VERIFICATION", code: "PENDING", tone: "bg-butter" },
    { status: "SUSPENDED", code: "SUSPENDED", tone: "bg-peach" },
    { status: "BLOCKED", code: "BLOCKED", tone: "bg-pink" },
    { status: "DEACTIVATED", code: "DEACTIVATED", tone: "bg-mist" },
  ]
  return <>
    <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4" aria-label="Thống kê báo cáo quản trị">
      {metrics.map(metric => <section key={metric.title} className={`min-w-0 rounded-[28px] p-5 ${metric.tone}`}>
        <div className="flex items-center justify-between gap-3"><h2 className="text-xs font-semibold uppercase tracking-wide text-ink-soft">{metric.title}</h2><span className="grid size-8 shrink-0 place-items-center rounded-xl bg-white/60 text-brand"><ReportIcon name={metric.icon} /></span></div>
        <p className="mt-2 font-display text-3xl font-extrabold text-navy">{number(metric.value)}</p>
        <p className="mt-2 text-xs leading-5 text-ink-soft">{metric.hint}</p>
      </section>)}
    </div>
    <div className="mt-6 grid gap-6 xl:grid-cols-[minmax(0,1.4fr)_minmax(0,1fr)]">
      <Card className="min-w-0">
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div><h2 className="font-display text-lg font-bold text-navy">Tăng trưởng người dùng</h2><p className="mt-1 text-xs leading-5 text-ink-soft">Người tìm việc và Nhà tuyển dụng · {unit === "month" ? "6 tháng" : "6 tuần"} gần nhất trong dữ liệu</p></div>
          <div role="group" aria-label="Đơn vị biểu đồ tăng trưởng" className="flex rounded-xl bg-snow p-1">
            {(["month", "week"] as const).map(value => <button key={value} type="button" aria-pressed={unit === value} onClick={() => setUnit(value)} className={"rounded-lg px-3 py-2 text-xs font-semibold " + (unit === value ? "bg-brand text-white" : "text-ink-soft hover:bg-mist")}>{value === "month" ? "Tháng" : "Tuần"}</button>)}
          </div>
        </div>
        <GrowthChart data={data} unit={unit} />
        <div className="mt-3 flex flex-wrap gap-5 text-xs text-ink-soft"><span className="flex items-center gap-2"><i className="size-2.5 rounded-sm bg-brand" />Người tìm việc</span><span className="flex items-center gap-2"><i className="size-2.5 rounded-sm bg-sky" />Nhà tuyển dụng</span></div>
      </Card>
      <Card className="min-w-0">
        <h2 className="font-display text-lg font-bold text-navy">Phân bố vai trò</h2>
        <p className="mt-1 text-xs text-ink-soft">Cấu trúc tài khoản hiện tại theo vai trò</p>
        <div className="mt-6 space-y-5">
          {["JOBSEEKER", "RECRUITER", "MANAGER", "ADMIN"].map(role => {
            const total = data.roleDistribution.find(row => row.role === role)?.totalUsers ?? 0
            return <div key={role}>
              <div className="mb-2 flex items-center justify-between gap-3 text-sm"><span>{roleNames[role]}</span><span className="shrink-0 text-xs text-ink-soft"><b className="text-navy">{reportPercent(total, data.totalUsers)}</b> · {number(total)}</span></div>
              <div className="h-2 overflow-hidden rounded-full bg-mist"><div className="h-full rounded-full bg-brand" style={{ width: `${data.totalUsers ? total * 100 / data.totalUsers : 0}%` }} /></div>
            </div>
          })}
        </div>
        <div className="mt-6 grid gap-3 rounded-2xl bg-snow p-4 text-xs text-ink-soft sm:grid-cols-2">
          <p>Tài khoản vận hành<br />(Quản lý + Admin): <b className="text-navy">{number(privileged)}</b></p>
          <p>Người dùng / quản trị<br /><b className="text-navy">{number(regular)} : {number(privileged)}</b></p>
        </div>
      </Card>
      <Card className="min-w-0">
        <h2 className="font-display text-lg font-bold text-navy">Trạng thái tài khoản</h2>
        <p className="mt-1 text-xs text-ink-soft">Phân loại theo trạng thái hiện tại trong cơ sở dữ liệu</p>
        <div className="mt-5 grid gap-3 sm:grid-cols-3">
          {statusCards.map(row => <div key={row.status} className={`min-w-0 rounded-2xl p-3 ${row.tone}`}>
            <div className="flex flex-wrap items-start justify-between gap-2"><span className="text-xs text-ink-soft">{statusNames[row.status]}</span><span title={row.status} className="rounded-md bg-white/70 px-1.5 py-1 font-mono text-[9px] font-semibold text-navy">{row.code}</span></div>
            <p className="mt-2 font-display text-xl font-bold text-navy">{number(count(row.status))}</p>
            <p className="mt-1 text-xs text-ink-soft">Chiếm {reportPercent(count(row.status), data.totalUsers)}</p>
          </div>)}
        </div>
        <div className="mt-5 text-right"><a href="/admin/users" className="text-xs font-semibold text-brand hover:underline">Xem danh sách người dùng →</a></div>
      </Card>
      <Card className="min-w-0">
        <h2 className="font-display text-lg font-bold text-navy">Tóm tắt hoạt động hệ thống</h2>
        <p className="mt-1 text-xs leading-5 text-ink-soft">Nhật ký và lịch sử quản trị · {reportDate(data.period.fromDate)} – {reportDate(data.period.toDate)}</p>
        <div className="mt-5 space-y-3">
          <ActivityRow icon="login" label="Đăng nhập thành công" value={data.successfulLogins} />
          <ActivityRow icon="history" label="Thay đổi trạng thái tài khoản" value={data.accountStatusChanges} />
          <ActivityRow icon="error" label="Sự cố hệ thống (SYSTEM_ERROR)" value={data.systemErrors} />
        </div>
        <div className="mt-6 text-right"><a href="/admin/logs" className="text-xs font-semibold text-brand hover:underline">Xem nhật ký hệ thống →</a></div>
      </Card>
    </div>
  </>
}

function GrowthChart({ data, unit }: { data: AdminReportData; unit: GrowthUnit }) {
  const buckets = reportGrowthBuckets(data.growth, data.growthToDate, unit, data.growthFromDate)
  const max = Math.max(1, ...buckets.flatMap(row => [row.seekers, row.recruiters]))
  const top = Math.ceil(max / 4) * 4
  const plotHeight = 180
  const groupWidth = 510 / Math.max(1, buckets.length)
  return <svg viewBox="0 0 580 250" className="mt-5 w-full" role="img" aria-label={`Biểu đồ tăng trưởng theo ${unit === "month" ? "tháng" : "tuần"} của Người tìm việc và Nhà tuyển dụng`}>
    {[0, 1, 2, 3, 4].map(tick => <g key={tick}><line x1="54" x2="564" y1={20 + tick * 45} y2={20 + tick * 45} stroke="var(--color-rule)" /><text x="44" y={24 + tick * 45} textAnchor="end" fontSize="10" fill="var(--color-ink-soft)">{number(top * (4 - tick) / 4)}</text></g>)}
    {buckets.map((row, index) => {
      const x = 54 + index * groupWidth + groupWidth / 2 - 22
      const seekerHeight = row.seekers * plotHeight / top
      const recruiterHeight = row.recruiters * plotHeight / top
      return <g key={row.fromDate}><title>{reportDate(row.fromDate)} – {reportDate(row.toDate)}: {number(row.seekers)} Người tìm việc, {number(row.recruiters)} Nhà tuyển dụng</title>
        <rect x={x} y={200 - seekerHeight} width="18" height={seekerHeight} rx="3" fill="var(--color-brand)" />
        <rect x={x + 25} y={200 - recruiterHeight} width="18" height={recruiterHeight} rx="3" fill="var(--color-sky)" />
        <text x={x + 22} y="222" textAnchor="middle" fontSize="11" fill="var(--color-ink-soft)">{row.label}</text>
      </g>
    })}
  </svg>
}

function ActivityRow({ icon, label, value }: { icon: string; label: string; value: number }) {
  return <div className="flex flex-wrap items-center gap-3 rounded-xl bg-snow p-3 text-sm">
    <span className="text-brand"><ReportIcon name={icon} /></span><span className="min-w-0 flex-1 text-xs text-navy">{label}</span>
    <span className="shrink-0 text-xs text-ink-soft"><b className="text-navy">{number(value)}</b> lượt</span>
  </div>
}

function ReportIcon({ name }: { name: string }) {
  const icons: Record<string, ReactNode> = {
    new: <><circle cx="9" cy="7" r="3" /><path d="M3 21v-3a6 6 0 0 1 12 0v3M19 7v6M16 10h6" /></>,
    users: <><circle cx="9" cy="8" r="3" /><path d="M3 20v-2a6 6 0 0 1 12 0v2M17 5a3 3 0 0 1 0 6M18 14c2 .5 3 2 3 4v2" /></>,
    active: <><path d="m12 3 8 3v6c0 4-3 7-8 9-5-2-8-5-8-9V6l8-3Z" /><path d="m8 12 3 3 5-6" /></>,
    locked: <><rect x="5" y="10" width="14" height="11" rx="2" /><path d="M8 10V7a4 4 0 0 1 8 0v3M12 15v2" /></>,
    login: <><path d="M14 3h6v18h-6M3 12h12m-4-4 4 4-4 4" /></>,
    history: <><path d="M3 5v5h5M3 10a9 9 0 1 1 1 8" /><path d="M12 7v5l3 2" /></>,
    error: <><path d="m12 3 10 18H2L12 3Z" /><path d="M12 9v5M12 17v1" /></>,
  }
  return <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{icons[name]}</svg>
}
