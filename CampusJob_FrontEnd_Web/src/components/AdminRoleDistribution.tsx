import type { DashboardData } from "../api/admin"
import { Card } from "./seeker"
import { number, roleNames } from "./adminData"

const roleOrder = ["JOBSEEKER", "RECRUITER", "MANAGER", "ADMIN"] as const
const roleColors: Record<string, string> = {
  JOBSEEKER: "var(--color-brand)",
  RECRUITER: "var(--color-navy)",
  MANAGER: "var(--color-ink-soft)",
  ADMIN: "var(--color-rule)",
}

export default function AdminRoleDistribution({ totalUsers, roles }: {
  totalUsers: number
  roles: DashboardData["roleDistribution"]
}) {
  const groups = roleOrder.map(role => ({
    role,
    totalUsers: roles.find(row => row.role === role)?.totalUsers ?? 0,
  }))
  const percentage = (count: number) => totalUsers > 0 ? count * 100 / totalUsers : 0
  const formatPercent = (value: number) => value.toLocaleString("vi-VN", {
    minimumFractionDigits: 1,
    maximumFractionDigits: 1,
  }) + "%"
  let offset = 0
  const segments = groups.map(group => {
    const share = Math.min(100, Math.max(0, percentage(group.totalUsers)))
    const segment = { ...group, share, offset }
    offset += share
    return segment
  })

  return (
    <Card>
      <div className="flex items-center justify-between gap-3 border-b border-rule pb-4">
        <div>
          <h2 className="font-display text-lg font-bold text-navy">Phân bổ vai trò</h2>
          <p className="mt-1 text-xs text-ink-soft">Tỷ lệ tài khoản hệ thống</p>
        </div>
        <a href="/admin/users" className="inline-flex shrink-0 items-center gap-1 text-xs font-semibold text-brand hover:underline" aria-label="Xem chi tiết người dùng theo vai trò">
          Chi tiết
          <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M4 12h16m-6-6 6 6-6 6" /></svg>
        </a>
      </div>

      <div className="relative mx-auto my-5 size-48">
        <svg viewBox="0 0 180 180" className="size-full" role="img" aria-label={`Phân bổ ${number(totalUsers)} tài khoản theo vai trò`}>
          <circle cx="90" cy="90" r="70" fill="none" stroke="var(--color-mist)" strokeWidth="20" />
          <g transform="rotate(-90 90 90)">
            {segments.filter(segment => segment.share > 0).map(segment => (
              <circle
                key={segment.role}
                cx="90"
                cy="90"
                r="70"
                fill="none"
                stroke={roleColors[segment.role]}
                strokeWidth="20"
                pathLength="100"
                strokeDasharray={`${segment.share} ${100 - segment.share}`}
                strokeDashoffset={-segment.offset}
              >
                <title>{roleNames[segment.role]}: {number(segment.totalUsers)} tài khoản, {formatPercent(percentage(segment.totalUsers))}</title>
              </circle>
            ))}
          </g>
        </svg>
        <div className="pointer-events-none absolute inset-[20%] flex flex-col items-center justify-center text-center">
          <span className="text-[10px] uppercase tracking-wider text-ink-soft">Tổng số</span>
          <strong className="mt-1 max-w-full truncate font-mono text-2xl font-bold text-navy" title={number(totalUsers)}>{number(totalUsers)}</strong>
          <span className="mt-1 text-[10px] text-ink-soft">tài khoản</span>
        </div>
      </div>

      <ul className="space-y-3 border-t border-rule pt-4" aria-label="Số lượng tài khoản theo vai trò">
        {groups.map(group => (
          <li key={group.role} className="flex items-center justify-between gap-3 text-xs">
            <span className="flex min-w-0 items-center gap-2 text-navy">
              <span className="size-2 shrink-0 rounded-full" style={{ backgroundColor: roleColors[group.role] }} aria-hidden="true" />
              {roleNames[group.role]}
            </span>
            <span className="flex shrink-0 items-center gap-2 whitespace-nowrap font-mono">
              <span className="text-ink-soft">{number(group.totalUsers)}</span>
              <b className="min-w-12 text-right font-semibold text-navy">{formatPercent(percentage(group.totalUsers))}</b>
            </span>
          </li>
        ))}
      </ul>
    </Card>
  )
}
