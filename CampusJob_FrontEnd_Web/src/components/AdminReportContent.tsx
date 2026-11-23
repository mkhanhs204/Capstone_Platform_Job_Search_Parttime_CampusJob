import { useMemo, useState, type ReactNode } from "react"
import type { AccountStatus, AdminReportData } from "../api/admin"
import { reportDate, reportGrowthBuckets, reportPercent, type GrowthUnit } from "../utils/reportMetrics"
import { number, roleNames, statusNames } from "./adminData"
import { Card } from "./seeker"

const roleBarColor: Record<string, string> = {
  JOBSEEKER: "#1d4ed8",
  RECRUITER: "#8b5cf6",
  MANAGER: "#f59e0b",
  ADMIN: "#ec4899",
}

const roleBadgeTone: Record<string, string> = {
  JOBSEEKER: "bg-sky text-brand",
  RECRUITER: "bg-lilac text-[#5b34c9]",
  MANAGER: "bg-butter text-[#8a6a00]",
  ADMIN: "bg-pink text-[#b4235a]",
}

export default function AdminReportContent({ data }: { data: AdminReportData }) {
  const [unit, setUnit] = useState<GrowthUnit>("month")
  const count = (status: AccountStatus) => data.statusDistribution.find(row => row.status === status)?.count ?? 0
  const locked = count("BLOCKED") + count("SUSPENDED")

  // Đảm bảo tổng số lượng các vai trò luôn khớp 100% với data.totalUsers (bù tài khoản System Admin nếu API ẩn khỏi roleDistribution)
  const sortedRoles = useMemo(() => {
    const rawMap = new Map<string, number>()
    for (const r of ["JOBSEEKER", "RECRUITER", "MANAGER", "ADMIN"]) {
      rawMap.set(r, data.roleDistribution.find(row => row.role === r)?.totalUsers ?? 0)
    }
    const sumKnown = Array.from(rawMap.values()).reduce((a, b) => a + b, 0)
    if (sumKnown < data.totalUsers) {
      rawMap.set("ADMIN", (rawMap.get("ADMIN") ?? 0) + (data.totalUsers - sumKnown))
    }
    return ["JOBSEEKER", "RECRUITER", "MANAGER", "ADMIN"]
      .map(role => ({ role, total: rawMap.get(role) ?? 0 }))
      .sort((a, b) => b.total - a.total)
  }, [data.roleDistribution, data.totalUsers])

  const privileged = sortedRoles
    .filter(r => ["ADMIN", "MANAGER"].includes(r.role))
    .reduce((sum, r) => sum + r.total, 0)
  const regular = Math.max(0, data.totalUsers - privileged)

  const growthDiff = data.previousNewUsers > 0
    ? ((data.newUsers - data.previousNewUsers) * 100 / data.previousNewUsers)
    : data.newUsers > 0
      ? 100
      : 0

  const growthBadge = data.previousNewUsers > 0
    ? `${growthDiff >= 0 ? "▲ +" : "▼ "}${growthDiff.toLocaleString("vi-VN", { maximumFractionDigits: 1 })}% so với kỳ trước`
    : data.newUsers > 0
      ? `▲ +${number(data.newUsers)} mới so với kỳ trước (0)`
      : "Không đổi so với kỳ trước"

  const growthBadgeTone = growthDiff > 0
    ? "bg-mint text-[#12793a]"
    : growthDiff < 0
      ? "bg-pink text-[#b4235a]"
      : "bg-white/80 text-ink-soft"

  // Thứ tự từ tổng quát đến chi tiết: Tổng tài khoản -> Tài khoản hoạt động -> Tài khoản đã khóa -> Người dùng mới (trong kỳ)
  const metrics = [
    {
      title: "Tổng tài khoản",
      value: data.totalUsers,
      badge: "Toàn hệ thống",
      badgeTone: "bg-white/80 text-navy",
      hint: `Bao gồm ${number(regular)} người dùng & ${number(privileged)} quản trị`,
      cardBg: "border-blue-400/80 bg-sky",
      iconTone: "bg-white/75 text-brand",
      icon: "users",
    },
    {
      title: "Tài khoản hoạt động",
      value: data.activeUsers,
      badge: reportPercent(data.activeUsers, data.totalUsers),
      badgeTone: "bg-white/80 text-[#12793a]",
      hint: `Chiếm ${reportPercent(data.activeUsers, data.totalUsers)} tổng tài khoản · Đã xác minh`,
      cardBg: "border-emerald-500/70 bg-mint/60",
      iconTone: "bg-white/75 text-[#12793a]",
      icon: "active",
    },
    {
      title: "Tài khoản đã khóa",
      value: locked,
      badge: reportPercent(locked, data.totalUsers),
      badgeTone: locked > 0 ? "bg-white/80 text-[#b4235a]" : "bg-white text-ink-soft",
      hint: locked > 0 ? `${number(count("SUSPENDED"))} tạm khóa · ${number(count("BLOCKED"))} đã chặn` : "Không có tài khoản bị khóa hoặc chặn",
      cardBg: locked > 0 ? "border-rose-400/80 bg-pink/55" : "border-slate-400/80 bg-snow",
      iconTone: locked > 0 ? "bg-white/75 text-[#b4235a]" : "bg-white text-ink-soft",
      icon: "locked",
    },
    {
      title: "Người dùng mới (trong kỳ)",
      value: data.newUsers,
      badge: growthBadge,
      badgeTone: growthBadgeTone,
      hint: `Kỳ báo cáo: ${reportDate(data.period.fromDate)} – ${reportDate(data.period.toDate)}`,
      cardBg: "border-violet-400/80 bg-lilac",
      iconTone: "bg-white/75 text-[#5b34c9]",
      icon: "new",
    },
  ]

  const statusCards: { status: AccountStatus; code: string; border: string; badge: string }[] = [
    { status: "ACTIVE", code: "ACTIVE", border: "border-l-[#12793a]", badge: "bg-mint text-[#12793a]" },
    { status: "PENDING_VERIFICATION", code: "PENDING", border: "border-l-[#f59e0b]", badge: "bg-butter text-[#8a6a00]" },
    { status: "SUSPENDED", code: "SUSPENDED", border: "border-l-[#ea580c]", badge: "bg-[#FFEDD5] text-[#C2410C]" },
    { status: "BLOCKED", code: "BLOCKED", border: "border-l-[#e11d48]", badge: "bg-pink text-[#b4235a]" },
    { status: "DEACTIVATED", code: "DEACTIVATED", border: "border-l-[#64748b]", badge: "bg-slate-100 text-ink-soft" },
  ]

  return <>
    {/* 4 thẻ KPI pastel Bento đồng bộ với trang Tổng quan & Manager */}
    <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4" aria-label="Thống kê báo cáo quản trị">
      {metrics.map(metric => (
        <section
          key={metric.title}
          className={`flex min-h-40 min-w-0 flex-col justify-between rounded-[28px] border-2 ${metric.cardBg} p-5 transition-all hover:shadow-[0_18px_40px_-28px_rgba(29,78,216,.45)]`}
        >
          <div>
            <div className="flex items-center justify-between gap-2">
              <h2 className="text-sm font-semibold text-navy">{metric.title}</h2>
              <span className={`grid size-9 shrink-0 place-items-center rounded-2xl ${metric.iconTone}`}>
                <ReportIcon name={metric.icon} />
              </span>
            </div>
            <div className="mt-3 flex flex-wrap items-baseline gap-2">
              <p className="font-display text-4xl font-extrabold leading-none text-navy">{number(metric.value)}</p>
              <span className={`rounded-full px-3 py-1 text-xs font-bold ${metric.badgeTone}`}>
                {metric.badge}
              </span>
            </div>
          </div>
          <p className="mt-3 text-xs leading-5 text-ink-soft">{metric.hint}</p>
        </section>
      ))}
    </div>

    <div className="mt-6 grid gap-6 xl:grid-cols-[minmax(0,1.4fr)_minmax(0,1fr)]">
      {/* Biểu đồ Tăng trưởng người dùng */}
      <Card className="min-w-0">
        <div className="mb-4 flex flex-wrap items-start justify-between gap-3">
          <div>
            <h2 className="font-display text-lg font-bold text-navy">Tăng trưởng người dùng</h2>
            <p className="mt-1 text-sm text-ink-soft">
              Sinh viên và Nhà tuyển dụng đăng ký mới · {unit === "month" ? "6 tháng" : "6 tuần"} tính đến {reportDate(data.growthToDate)}
            </p>
          </div>
          <div role="group" aria-label="Đơn vị biểu đồ tăng trưởng" className="flex items-center gap-1 rounded-full border border-slate-200/85 bg-slate-50/80 p-1 shadow-2xs">
            {(["month", "week"] as const).map(value => (
              <button
                key={value}
                type="button"
                aria-pressed={unit === value}
                onClick={() => setUnit(value)}
                className={
                  "rounded-full px-3.5 py-1.5 text-xs font-semibold transition cursor-pointer " +
                  (unit === value ? "bg-brand text-white shadow-xs" : "text-ink-soft hover:text-navy")
                }
              >
                {value === "month" ? "Tháng" : "Tuần"}
              </button>
            ))}
          </div>
        </div>
        <GrowthChart data={data} unit={unit} />
        <div className="mt-4 flex flex-wrap items-center justify-between gap-4 rounded-2xl bg-snow px-4 py-3 text-xs text-ink-soft">
          <div className="flex flex-wrap gap-5 font-semibold">
            <span className="flex items-center gap-2 text-navy">
              <i className="h-1.5 w-3 rounded-full bg-[#1d4ed8]" />
              Sinh viên
            </span>
            <span className="flex items-center gap-2 text-navy">
              <i className="h-1.5 w-3 rounded-full bg-[#8b5cf6]" />
              Nhà tuyển dụng
            </span>
          </div>
          <span>Dữ liệu tổng hợp theo chuỗi thời gian thực tế</span>
        </div>
      </Card>

      {/* Phân bố vai trò: sắp xếp giảm dần, màu riêng từng vai trò, tổng khớp 100% */}
      <Card className="min-w-0">
        <div className="mb-4 flex items-start justify-between gap-3">
          <div>
            <h2 className="font-display text-lg font-bold text-navy">Phân bố vai trò</h2>
            <p className="mt-1 text-sm text-ink-soft">
              Cấu trúc <b className="font-bold text-navy">{number(data.totalUsers)}</b> tài khoản hiện tại (sắp xếp giảm dần)
            </p>
          </div>
          <a href="/admin/users" className="shrink-0 text-xs font-semibold text-brand hover:underline">
            Chi tiết →
          </a>
        </div>
        <div className="mt-5 space-y-4">
          {sortedRoles.map(({ role, total }) => {
            const pct = data.totalUsers ? (total * 100) / data.totalUsers : 0
            return (
              <div key={role}>
                <div className="mb-1.5 flex items-center justify-between gap-3 text-sm">
                  <span className="inline-flex items-center gap-2 font-medium text-navy">
                    <span className={`rounded-full px-3 py-1 text-xs font-bold ${roleBadgeTone[role]}`}>
                      {roleNames[role] ?? role}
                    </span>
                  </span>
                  <span className="shrink-0 font-mono text-xs tabular-nums text-ink-soft">
                    <b className="font-bold text-navy">{reportPercent(total, data.totalUsers)}</b>
                    <span className="ml-2 inline-block min-w-14 text-right">· {number(total)} TK</span>
                  </span>
                </div>
                <div className="h-2.5 overflow-hidden rounded-full bg-slate-100">
                  <div
                    className="h-full rounded-full transition-all"
                    style={{
                      width: `${Math.min(100, Math.max(0, pct))}%`,
                      backgroundColor: roleBarColor[role] ?? "#1d4ed8",
                    }}
                  />
                </div>
              </div>
            )
          })}
        </div>
        <div className="mt-5 grid gap-3 rounded-2xl bg-snow p-4 text-xs text-ink-soft sm:grid-cols-2">
          <p>
            Tài khoản vận hành (Quản lý + Admin):{" "}
            <b className="font-mono font-bold text-navy">{number(privileged)}</b>
          </p>
          <p>
            Tỷ lệ Người dùng / Quản trị:{" "}
            <b className="font-mono font-bold text-navy">
              {number(regular)} : {number(privileged)}
            </b>
          </p>
        </div>
      </Card>

      {/* Trạng thái tài khoản */}
      <Card className="min-w-0">
        <div className="mb-4 flex items-start justify-between gap-3">
          <div>
            <h2 className="font-display text-lg font-bold text-navy">Trạng thái tài khoản</h2>
            <p className="mt-1 text-sm text-ink-soft">Phân loại theo trạng thái hiện tại trong cơ sở dữ liệu</p>
          </div>
          <a href="/admin/users" className="shrink-0 text-xs font-semibold text-brand hover:underline">
            Xem danh sách →
          </a>
        </div>
        <div className="mt-5 grid gap-3 sm:grid-cols-3">
          {statusCards.map(row => (
            <div
              key={row.status}
              className={`min-w-0 rounded-2xl border-2 border-slate-400/75 border-l-4 ${row.border} bg-snow/70 p-3.5 transition hover:bg-white`}
            >
              <div className="flex flex-wrap items-start justify-between gap-2">
                <span className="text-xs font-semibold text-ink-soft">{statusNames[row.status]}</span>
                <span title={row.status} className={`rounded-full px-2 py-0.5 font-mono text-[10px] font-bold ${row.badge}`}>
                  {row.code}
                </span>
              </div>
              <p className="mt-2 font-display text-2xl font-extrabold text-navy">{number(count(row.status))}</p>
              <p className="mt-1 text-xs text-ink-soft">Chiếm {reportPercent(count(row.status), data.totalUsers)}</p>
            </div>
          ))}
        </div>
      </Card>

      {/* Tóm tắt hoạt động hệ thống */}
      <Card className="min-w-0">
        <div className="mb-4 flex items-start justify-between gap-3">
          <div>
            <h2 className="font-display text-lg font-bold text-navy">Tóm tắt hoạt động hệ thống</h2>
            <p className="mt-1 text-sm text-ink-soft">
              Nhật ký và lịch sử quản trị · {reportDate(data.period.fromDate)} – {reportDate(data.period.toDate)}
            </p>
          </div>
          <a href="/admin/logs" className="shrink-0 text-xs font-semibold text-brand hover:underline">
            Xem nhật ký →
          </a>
        </div>
        <div className="mt-5 space-y-3">
          <ActivityRow icon="login" label="Đăng nhập thành công" value={data.successfulLogins} tone="bg-sky text-brand" />
          <ActivityRow icon="history" label="Thay đổi trạng thái tài khoản" value={data.accountStatusChanges} tone="bg-lilac text-[#5b34c9]" />
          <ActivityRow
            icon="error"
            label="Sự cố hệ thống (SYSTEM_ERROR)"
            value={data.systemErrors}
            tone={data.systemErrors > 0 ? "bg-pink text-[#b4235a]" : "bg-slate-200/70 text-ink-soft"}
          />
        </div>
      </Card>
    </div>
  </>
}

function GrowthChart({ data, unit }: { data: AdminReportData; unit: GrowthUnit }) {
  const buckets = reportGrowthBuckets(data.growth, data.growthToDate, unit, data.growthFromDate)
  const max = Math.max(1, ...buckets.flatMap(row => [row.seekers, row.recruiters]))
  const top = Math.ceil(max / 4) * 4
  const plotHeight = 170
  const groupWidth = 510 / Math.max(1, buckets.length)
  return (
    <svg
      viewBox="0 0 580 245"
      className="mt-4 w-full"
      role="img"
      aria-label={`Biểu đồ tăng trưởng theo ${unit === "month" ? "tháng" : "tuần"} của Sinh viên và Nhà tuyển dụng`}
    >
      {[0, 1, 2, 3, 4].map(tick => (
        <g key={tick}>
          <line x1="54" x2="564" y1={25 + tick * 42.5} y2={25 + tick * 42.5} stroke="#d9e3f7" strokeDasharray={tick === 4 ? undefined : "4 6"} />
          <text x="44" y={29 + tick * 42.5} textAnchor="end" fontSize="11" fontWeight="500" fill="#64748B">
            {number((top * (4 - tick)) / 4)}
          </text>
        </g>
      ))}
      {buckets.map((row, index) => {
        const x = 54 + index * groupWidth + groupWidth / 2 - 22
        const seekerHeight = (row.seekers * plotHeight) / top
        const recruiterHeight = (row.recruiters * plotHeight) / top
        const isEmpty = row.seekers === 0 && row.recruiters === 0
        return (
          <g key={row.fromDate}>
            <title>
              {reportDate(row.fromDate)} – {reportDate(row.toDate)}: {number(row.seekers)} Sinh viên, {number(row.recruiters)} Nhà tuyển dụng
            </title>
            {isEmpty ? (
              <rect x={x} y={192} width="43" height="3" rx="1.5" fill="#d9e3f7" />
            ) : (
              <>
                <rect x={x} y={195 - seekerHeight} width="18" height={Math.max(3, seekerHeight)} rx="4" fill="#1d4ed8" />
                {row.seekers > 0 && (
                  <text x={x + 9} y={189 - seekerHeight} textAnchor="middle" fontSize="10" fontWeight="700" fill="#1d4ed8">
                    {number(row.seekers)}
                  </text>
                )}
                <rect x={x + 25} y={195 - recruiterHeight} width="18" height={Math.max(3, recruiterHeight)} rx="4" fill="#8b5cf6" />
                {row.recruiters > 0 && (
                  <text x={x + 34} y={189 - recruiterHeight} textAnchor="middle" fontSize="10" fontWeight="700" fill="#5b34c9">
                    {number(row.recruiters)}
                  </text>
                )}
              </>
            )}
            <text x={x + 22} y="220" textAnchor="middle" fontSize="11" fontWeight="500" fill="#64748B">
              {row.label}
            </text>
          </g>
        )
      })}
    </svg>
  )
}

function ActivityRow({ icon, label, value, tone }: { icon: string; label: string; value: number; tone: string }) {
  return (
    <div className="flex flex-wrap items-center gap-3 rounded-2xl bg-snow px-4 py-3 text-sm">
      <span className={`grid size-10 shrink-0 place-items-center rounded-2xl ${tone}`}>
        <ReportIcon name={icon} />
      </span>
      <span className="min-w-0 flex-1 text-xs font-semibold text-navy">{label}</span>
      <span className="shrink-0 font-mono text-xs text-ink-soft">
        <b className="font-bold text-navy">{number(value)}</b> lượt
      </span>
    </div>
  )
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
  return <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{icons[name]}</svg>
}
