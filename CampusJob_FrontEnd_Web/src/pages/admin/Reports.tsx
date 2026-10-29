import { useState } from "react"

import { AdminShell } from "../../components/admin"

import { Card } from "../../components/seeker"

import { Button } from "../../components/ui"

import { adminApi } from "../../api/admin"
import { validateDateRange } from "./formValidation"

import {
  DataState,
  DateFilters,
  EmptyData,
  Metric,
  dateRange,
  dateTime,
  downloadCsv,
  number,
  roleNames,
  useAdminQuery,
  vietnamDate,
} from "../../components/adminData"

export default function Reports() {
  const [range, setRange] = useState(() => dateRange(30))
  const datesValid = Object.keys(validateDateRange(range, vietnamDate())).length === 0

  const query = useAdminQuery(
    async (signal) => {
      if (!datesValid) throw new Error("Vui lòng chọn khoảng ngày hợp lệ để xem báo cáo.")
      const [report, dashboard] = await Promise.all([
        adminApi.logReport(range, signal),
        adminApi.dashboard(range, signal),
      ])

      return { report, dashboard }
    },
    [range.fromDate, range.toDate],
  )

  const data = datesValid ? query.data : null

  const exportReport = () => {
    if (!data) return

    const report = data.report

    downloadCsv(
      "bao-cao-quan-tri-" + report.fromDate + "-" + report.toDate + ".csv",
      [
        ["Chỉ số", "Giá trị"],
        ["Từ ngày", report.fromDate],
        ["Đến ngày", report.toDate],
        ["Múi giờ", report.timeZone],

        ["Tổng sự kiện", report.totalEvents],
        ["Đăng nhập thất bại", report.failedLogins],
        ["Sự kiện lỗi", report.errorEvents],

        ["Sự kiện bảo mật", report.securityEvents],
        ["Thay đổi dữ liệu", report.dataChanges],

        ["Tổng tài khoản", data.dashboard.totalUsers],
        ["Tài khoản hoạt động", data.dashboard.activeUsers],
        ["Tài khoản mới", data.dashboard.newUsers],

        ...data.dashboard.roleDistribution.map((role) => [
          roleNames[role.role] ?? role.role,
          role.totalUsers,
        ]),

        ...report.topEventTypes.map((event) => [event.name, event.count]),

        [],
        ["Ngày", "Số sự kiện"],
        ...report.dailyTrend.map((day) => [day.date, day.count]),
      ],
    )
  }

  const max = Math.max(
    1,
    ...(data?.report.dailyTrend.map((row) => row.count) ?? []),
  )

  return (
    <AdminShell
      active="reports"
      title="Báo cáo quản trị"
      intro="Tổng hợp tài khoản và các sự kiện vận hành trong kỳ."
      action={
        <Button disabled={!data || query.loading} onClick={exportReport}>
          Xuất báo cáo CSV
        </Button>
      }
    >
      <Card>
        <div className="flex flex-wrap items-center justify-between gap-3">
          <DateFilters {...range} onChange={setRange} />
          <Button
            variant="ghost"
            disabled={query.loading}
            onClick={query.reload}
          >
            Làm mới
          </Button>
        </div>
      </Card>
      <div className="mt-5">
        <DataState
          loading={query.loading}
          error={query.error}
          retry={query.reload}
        />
      </div>
      {data && (
        <>
          <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <Metric
              label="Sự kiện trong kỳ"
              value={number(data.report.totalEvents)}
            />
            <Metric
              label="Đăng nhập thất bại"
              value={number(data.report.failedLogins)}
              tone="bg-butter"
            />
            <Metric
              label="Sự kiện lỗi"
              value={number(data.report.errorEvents)}
              tone="bg-pink"
            />
            <Metric
              label="Tài khoản mới"
              value={number(data.dashboard.newUsers)}
              tone="bg-mint"
            />
          </div>
          <div className="mt-6 grid gap-6 xl:grid-cols-2">
            <Card title="Sự kiện theo ngày">
              {data.report.dailyTrend.length ? (
                <div className="mt-4 flex h-56 items-end gap-2 overflow-x-auto border-b border-rule pb-2">
                  {data.report.dailyTrend.map((row) => (
                    <div
                      key={row.date}
                      className="flex h-full min-w-8 flex-1 flex-col justify-end text-center"
                    >
                      <span className="text-[10px]">{number(row.count)}</span>
                      <div
                        className="mx-auto w-full max-w-8 rounded-t-md bg-brand"
                        style={{ height: (row.count / max) * 160 + "px" }}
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
              <ul className="space-y-4">
                {data.dashboard.roleDistribution.map((role) => (
                  <li
                    key={role.role}
                    className="flex justify-between gap-3 border-b border-rule pb-3 text-sm"
                  >
                    <span>{roleNames[role.role] ?? role.role}</span>
                    <b>{number(role.totalUsers)}</b>
                  </li>
                ))}
              </ul>
              <p className="mt-4 text-sm text-ink-soft">
                Tổng: {number(data.dashboard.totalUsers)} · Hoạt động:{" "}
                {number(data.dashboard.activeUsers)}
              </p>
            </Card>
            <Card title="Sự kiện thường gặp">
              {data.report.topEventTypes.length ? (
                <ul className="space-y-3">
                  {data.report.topEventTypes.map((event) => (
                    <li
                      key={event.name}
                      className="flex justify-between gap-3 border-b border-rule pb-2 text-sm"
                    >
                      <span className="break-words">{event.name}</span>
                      <b>{number(event.count)}</b>
                    </li>
                  ))}
                </ul>
              ) : (
                <EmptyData>Chưa có sự kiện trong kỳ.</EmptyData>
              )}
            </Card>
            <Card title="Mức độ và bảo mật">
              <ul className="space-y-3">
                {data.report.byLevel.map((level) => (
                  <li key={level.name} className="flex justify-between text-sm">
                    <span>{level.name}</span>
                    <b>{number(level.count)}</b>
                  </li>
                ))}
              </ul>
              <p className="mt-5 text-sm">
                Sự kiện bảo mật: <b>{number(data.report.securityEvents)}</b>
              </p>
              <p className="mt-2 text-sm">
                Thay đổi dữ liệu: <b>{number(data.report.dataChanges)}</b>
              </p>
            </Card>
          </div>
          <p className="mt-5 text-xs text-ink-soft">
            Kỳ báo cáo: {data.report.fromDate} – {data.report.toDate} ·{" "}
            {data.report.timeZone}. Cập nhật:{" "}
            {dateTime(data.report.generatedAtUtc)}.
          </p>
        </>
      )}
    </AdminShell>
  )
}
