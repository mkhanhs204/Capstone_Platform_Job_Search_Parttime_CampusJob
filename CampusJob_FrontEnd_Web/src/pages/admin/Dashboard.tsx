import { useState } from "react"

import { AdminShell } from "../../components/admin"

import { Card } from "../../components/seeker"

import { Button } from "../../components/ui"

import { adminApi } from "../../api/admin"

import {
  DataState,
  EmptyData,
  Metric,
  StatusBadge,
  dateRange,
  dateTime,
  number,
  roleNames,
  useAdminQuery,
} from "../../components/adminData"

export default function ADashboard() {
  const [days, setDays] = useState(7)

  const range = dateRange(days)

  const query = useAdminQuery(
    (signal) => adminApi.dashboard(range, signal),
    [days, range.fromDate, range.toDate],
  )

  const data = query.data

  const max = Math.max(
    1,
    ...(data?.accountGrowth.map((row) => row.newUsers) ?? []),
  )

  const activePercent = data?.totalUsers
    ? (data.activeUsers * 100) / data.totalUsers
    : 0

  return (
    <AdminShell
      active="dash"
      title="Tổng quan quản trị"
      intro="Theo dõi tài khoản và hoạt động hệ thống."
      action={
        <div className="flex flex-wrap gap-2">
          {[
            [1, "Hôm nay"],
            [7, "7 ngày qua"],
            [30, "30 ngày qua"],
          ].map(([value, label]) => (
            <Button
              key={value}
              variant={days === value ? "primary" : "ghost"}
              onClick={() => setDays(Number(value))}
            >
              {label}
            </Button>
          ))}
          <Button
            variant="ghost"
            onClick={query.reload}
            disabled={query.loading}
          >
            Làm mới
          </Button>
        </div>
      }
    >
      <DataState
        loading={query.loading}
        error={query.error}
        retry={query.reload}
      />
      {data && (
        <>
          <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <Metric
              label="Tổng người dùng"
              value={number(data.totalUsers)}
              hint="Tổng tài khoản trong hệ thống"
            />
            <Metric
              label="Tài khoản hoạt động"
              value={number(data.activeUsers)}
              hint={
                activePercent.toFixed(1) + "% tài khoản có trạng thái hoạt động"
              }
              tone="bg-mint"
            />
            <Metric
              label="Tài khoản mới"
              value={number(data.newUsers)}
              hint={data.period.fromDate + " đến " + data.period.toDate}
              tone="bg-lilac"
            />
            <Metric
              label="Sao lưu gần nhất"
              value={
                data.latestBackup ? (
                  <StatusBadge value={data.latestBackup.status} />
                ) : (
                  "Chưa có"
                )
              }
              hint={dateTime(data.latestBackup?.createdAtUtc)}
              tone="bg-butter"
            />
          </div>
          <div className="mt-6 grid gap-6 xl:grid-cols-[1.5fr_1fr]">
            <Card title="Tăng trưởng tài khoản mới">
              {data.accountGrowth.length ? (
                <div className="mt-4 flex h-64 items-end gap-2 overflow-x-auto border-b border-rule pb-2">
                  {data.accountGrowth.map((row) => (
                    <div
                      key={row.date}
                      className="flex h-full min-w-8 flex-1 flex-col justify-end text-center"
                    >
                      <span className="text-xs font-semibold text-navy">
                        {number(row.newUsers)}
                      </span>
                      <div
                        className="mx-auto mt-1 w-full max-w-10 rounded-t-lg bg-brand"
                        style={{ height: (row.newUsers / max) * 180 + "px" }}
                        title={row.date + ": " + row.newUsers + " tài khoản"}
                      />
                      <span className="mt-2 text-[10px] text-ink-soft">
                        {row.date.slice(5)}
                      </span>
                    </div>
                  ))}
                </div>
              ) : (
                <EmptyData />
              )}
            </Card>
            <Card title="Phân bổ vai trò">
              <div className="mt-4 space-y-5">
                {data.roleDistribution.map((role) => {
                  const percent = data.totalUsers
                    ? (role.totalUsers * 100) / data.totalUsers
                    : 0

                  return (
                    <div key={role.role}>
                      <div className="flex justify-between gap-3 text-sm">
                        <span>{roleNames[role.role] ?? role.role}</span>
                        <b>
                          {number(role.totalUsers)} · {percent.toFixed(1)}%
                        </b>
                      </div>
                      <div className="mt-2 h-2 rounded-full bg-mist">
                        <div
                          className="h-full rounded-full bg-brand"
                          style={{ width: percent + "%" }}
                        />
                      </div>
                      <p className="mt-1 text-xs text-ink-soft">
                        {number(role.newUsers)} tài khoản mới trong kỳ
                      </p>
                    </div>
                  )
                })}
              </div>
            </Card>
          </div>
          <div className="mt-6 grid gap-6 xl:grid-cols-2">
            <Card title="Hoạt động gần đây">
              {data.recentActivities.length ? (
                <ul className="divide-y divide-rule">
                  {data.recentActivities.map((activity) => (
                    <li
                      key={activity.id}
                      className="flex flex-wrap items-center justify-between gap-2 py-4"
                    >
                      <div>
                        <p className="text-sm font-semibold">
                          {activity.eventType}
                        </p>
                        <p className="mt-1 text-xs text-ink-soft">
                          {activity.actorUserId ?? "Hệ thống"}
                        </p>
                      </div>
                      <time className="text-xs text-ink-soft">
                        {dateTime(activity.createdAtUtc)}
                      </time>
                    </li>
                  ))}
                </ul>
              ) : (
                <EmptyData>Chưa ghi nhận hoạt động.</EmptyData>
              )}
              <a
                href="/admin/logs"
                className="mt-4 inline-block text-sm font-semibold text-brand"
              >
                Xem nhật ký →
              </a>
            </Card>
            <Card title="Sao lưu dữ liệu">
              {data.latestBackup ? (
                <div className="space-y-3">
                  <p className="break-words font-semibold">
                    {data.latestBackup.backupName}
                  </p>
                  <StatusBadge value={data.latestBackup.status} />
                  <p className="text-sm text-ink-soft">
                    {dateTime(data.latestBackup.createdAtUtc)}
                  </p>
                </div>
              ) : (
                <EmptyData>Chưa có bản sao lưu.</EmptyData>
              )}
              <a
                href="/admin/backups"
                className="mt-4 inline-block text-sm font-semibold text-brand"
              >
                Quản lý sao lưu & khôi phục →
              </a>
            </Card>
          </div>
          <p className="mt-5 text-xs text-ink-soft">
            Dữ liệu cập nhật lúc {dateTime(data.generatedAtUtc)}.
          </p>
        </>
      )}
    </AdminShell>
  )
}
