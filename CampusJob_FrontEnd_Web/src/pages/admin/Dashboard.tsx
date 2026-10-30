import { useState } from "react"

import { AdminShell } from "../../components/admin"
import AdminDashboardMetrics from "../../components/adminDashboardMetrics"
import AdminDashboardContent from "../../components/AdminDashboardContent"
import { Button } from "../../components/ui"

import { adminApi } from "../../api/admin"

import {
  DataState,
  dateRange,
  dateTime,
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
              aria-pressed={days === value}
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
            <AdminDashboardMetrics data={data} days={days} />
          </div>
          <AdminDashboardContent data={data} days={days} />
          <p className="mt-5 text-xs text-ink-soft">
            Dữ liệu cập nhật lúc {dateTime(data.generatedAtUtc)}.
          </p>
        </>
      )}
    </AdminShell>
  )
}
