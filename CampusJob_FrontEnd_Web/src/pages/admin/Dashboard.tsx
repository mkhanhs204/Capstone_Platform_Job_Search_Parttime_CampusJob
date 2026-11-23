import { useState } from "react"
import { AdminShell } from "../../components/admin"
import AdminDashboardMetrics from "../../components/adminDashboardMetrics"
import AdminDashboardContent from "../../components/AdminDashboardContent"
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

  const rangeSwitch = (
    <div
      role="radiogroup"
      aria-label="Khoảng thời gian"
      className="flex items-center gap-1 rounded-full border border-slate-200/85 bg-slate-50/80 p-1 text-sm font-semibold shadow-2xs"
    >
      {[
        [1, "Hôm nay"],
        [7, "7 ngày qua"],
        [30, "30 ngày qua"],
      ].map(([value, label]) => (
        <button
          key={value}
          type="button"
          role="radio"
          aria-checked={days === value}
          onClick={() => setDays(Number(value))}
          className={`whitespace-nowrap rounded-full px-4 py-2 transition-colors cursor-pointer ${
            days === value
              ? "bg-brand text-white shadow-xs"
              : "text-ink-soft hover:text-navy"
          }`}
        >
          {label}
        </button>
      ))}
    </div>
  )

  return (
    <AdminShell
      active="dash"
      title="Tổng quan quản trị"
      intro="Theo dõi sức khỏe nền tảng, tăng trưởng người dùng và các tác vụ cần xử lý hôm nay."
      action={rangeSwitch}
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
