import { useEffect, useRef, useState } from "react"
import { AdminShell, showAdminToast } from "../../components/admin"
import AdminReportContent from "../../components/AdminReportContent"
import { Button } from "../../components/ui"
import { adminApi } from "../../api/admin"
import { validateDateRange } from "../../utils/formValidation"
import { reportDate } from "../../utils/reportMetrics"
import { DataState, DateFilters, dateRange, dateTime, downloadCsv, roleNames, statusNames, useAdminQuery, vietnamDate } from "../../components/adminData"

export default function Reports() {
  const [range, setRange] = useState(() => dateRange(30))
  const [activePreset, setActivePreset] = useState<number | null>(30)
  const [draftRange, setDraftRange] = useState(range)
  const pickerRef = useRef<HTMLDetailsElement>(null)

  const datesValid = Object.keys(validateDateRange(range, vietnamDate())).length === 0
  const draftValid = Object.keys(validateDateRange(draftRange, vietnamDate())).length === 0

  const query = useAdminQuery(async signal => {
    if (!datesValid) throw new Error("Vui lòng chọn khoảng ngày hợp lệ để xem báo cáo.")
    const [overview, logs] = await Promise.all([adminApi.adminReport(range, signal), adminApi.logReport(range, signal)])
    return { overview, logs }
  }, [range.fromDate, range.toDate])

  const data = datesValid ? query.data : null

  useEffect(() => {
    const outside = (event: MouseEvent) => {
      if (event.target instanceof Node) {
        if (pickerRef.current && !pickerRef.current.contains(event.target)) {
          pickerRef.current.open = false
        }
      }
    }
    document.addEventListener("mousedown", outside)
    return () => document.removeEventListener("mousedown", outside)
  }, [])

  const applyPreset = (days: number) => {
    const next = dateRange(days)
    setActivePreset(days)
    setRange(next)
    setDraftRange(next)
    if (pickerRef.current) pickerRef.current.open = false
  }

  const buildReportRows = () => {
    if (!data) return []
    const { overview, logs } = data
    return [
      ["Chỉ số", "Giá trị"],
      ["Từ ngày", overview.period.fromDate],
      ["Đến ngày", overview.period.toDate],
      ["Múi giờ", overview.timeZone],
      ["Tổng tài khoản hiện tại", overview.totalUsers],
      ["Tài khoản hoạt động", overview.activeUsers],
      ["Tài khoản mới trong kỳ", overview.newUsers],
      ["Tài khoản mới kỳ trước", overview.previousNewUsers],
      ...overview.roleDistribution.map(role => [roleNames[role.role] ?? role.role, role.totalUsers]),
      ...overview.statusDistribution.map(row => [statusNames[row.status] ?? row.status, row.count]),
      ["Đăng nhập thành công", overview.successfulLogins],
      ["Thay đổi trạng thái tài khoản", overview.accountStatusChanges],
      ["SYSTEM_ERROR", overview.systemErrors],
      ["Tổng sự kiện", logs.totalEvents],
      ["Đăng nhập thất bại", logs.failedLogins],
      ["Sự kiện lỗi theo mức độ", logs.errorEvents],
      ["Sự kiện bảo mật", logs.securityEvents],
      ["Thay đổi dữ liệu", logs.dataChanges],
      ...logs.topEventTypes.map(event => [event.name, event.count]),
      [],
      ["Ngày", "Số sự kiện"],
      ...logs.dailyTrend.map(day => [day.date, day.count]),
      [],
      ["Tăng trưởng người dùng", overview.growthFromDate + " – " + overview.growthToDate],
      ["Ngày", "Tổng tài khoản mới", "Sinh viên", "Nhà tuyển dụng"],
      ...overview.growth.map(day => [day.date, day.newUsers, day.newJobSeekers, day.newRecruiters]),
    ]
  }

  const exportCsv = () => {
    if (!data) return
    const { overview } = data
    downloadCsv(`bao-cao-quan-tri-${overview.period.fromDate}-${overview.period.toDate}.csv`, buildReportRows())
    showAdminToast("Đã tải xuống tệp báo cáo CSV thành công.")
  }

  return (
    <AdminShell
      active="reports"
      title="Báo cáo quản trị"
      intro="Phân tích tăng trưởng, trạng thái tài khoản và hoạt động hệ thống theo kỳ báo cáo."
      action={
        <div className="flex flex-wrap items-center gap-2.5">
          {/* Preset nhanh kỳ báo cáo */}
          <div className="flex items-center rounded-lg border border-[#E2E8F0] bg-white p-1 text-xs">
            {[
              [7, "7 ngày"],
              [30, "30 ngày"],
              [90, "Quý này"],
              [365, "Năm nay"],
            ].map(([days, label]) => (
              <button
                key={days}
                type="button"
                onClick={() => applyPreset(Number(days))}
                className={`rounded-md px-3 py-1.5 font-medium transition cursor-pointer ${
                  activePreset === days
                    ? "bg-[#EFF6FF] font-semibold text-[#2563EB]"
                    : "text-[#64748B] hover:text-[#111827]"
                }`}
              >
                {label}
              </button>
            ))}
          </div>

          {/* Chọn ngày tùy chỉnh */}
          <details ref={pickerRef} className="relative">
            <summary className="flex h-10 items-center gap-2 rounded-lg border border-[#E2E8F0] bg-white px-3.5 text-xs font-semibold text-[#111827] shadow-2xs hover:border-[#CBD5E1] transition cursor-pointer list-none [&::-webkit-details-marker]:hidden">
              <svg viewBox="0 0 20 20" className="size-4 text-[#64748B]" fill="none" stroke="currentColor" strokeWidth="1.7">
                <rect x="3" y="4" width="14" height="13" rx="2" />
                <path d="M7 2v4M13 2v4M3 8h14" />
              </svg>
              <span>{reportDate(range.fromDate)} – {reportDate(range.toDate)}</span>
              <svg viewBox="0 0 20 20" className="size-3.5 text-[#64748B]" fill="none" stroke="currentColor" strokeWidth="1.8">
                <path d="m6 8 4 4 4-4" />
              </svg>
            </summary>

            <form
              onSubmit={(e) => {
                e.preventDefault()
                if (!draftValid) return
                setActivePreset(null)
                setRange(draftRange)
                if (pickerRef.current) pickerRef.current.open = false
              }}
              className="absolute right-0 top-full z-40 mt-1.5 w-72 rounded-xl border border-[#E2E8F0] bg-white p-4 shadow-lg"
            >
              <p className="font-semibold text-xs text-[#111827] mb-3">Tùy chọn khoảng ngày</p>
              <div className="space-y-3">
                <label className="block text-xs font-medium text-[#64748B]">
                  Từ ngày:
                  <input
                    type="date"
                    value={draftRange.fromDate}
                    max={draftRange.toDate || vietnamDate()}
                    onChange={(e) => setDraftRange((cur) => ({ ...cur, fromDate: e.target.value }))}
                    className="mt-1 w-full rounded-lg border border-[#E2E8F0] px-2.5 py-1.5 text-xs text-[#111827] focus:border-[#2563EB] focus:outline-none"
                  />
                </label>
                <label className="block text-xs font-medium text-[#64748B]">
                  Đến ngày:
                  <input
                    type="date"
                    value={draftRange.toDate}
                    min={draftRange.fromDate}
                    max={vietnamDate()}
                    onChange={(e) => setDraftRange((cur) => ({ ...cur, toDate: e.target.value }))}
                    className="mt-1 w-full rounded-lg border border-[#E2E8F0] px-2.5 py-1.5 text-xs text-[#111827] focus:border-[#2563EB] focus:outline-none"
                  />
                </label>
              </div>

              {!draftValid && (
                <p className="mt-2 text-[11px] text-[#DC2626]">
                  {Object.values(validateDateRange(draftRange, vietnamDate()))[0]}
                </p>
              )}

              <div className="mt-4 flex items-center justify-end gap-2 border-t border-[#F1F5F9] pt-3">
                <button
                  type="button"
                  onClick={() => {
                    setDraftRange(range)
                    if (pickerRef.current) pickerRef.current.open = false
                  }}
                  className="rounded-lg px-3 py-1.5 text-xs text-[#64748B] hover:bg-[#F8FAFC] cursor-pointer"
                >
                  Hủy
                </button>
                <Button
                  size="sm"
                  type="submit"
                  disabled={!draftValid}
                  className="!px-3 !py-1.5 !text-xs cursor-pointer"
                >
                  Áp dụng
                </Button>
              </div>
            </form>
          </details>

          {/* Nút Xuất báo cáo CSV */}
          <button
            type="button"
            disabled={!data || query.loading}
            onClick={exportCsv}
            title="Xuất bảng dữ liệu CSV"
            className="inline-flex h-10 items-center justify-center gap-2 rounded-lg bg-[#2563EB] px-4 text-sm font-semibold text-white transition hover:bg-[#1D4ED8] disabled:cursor-not-allowed disabled:opacity-50 cursor-pointer shadow-xs"
          >
            <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" aria-hidden="true">
              <path d="M12 3v12m-4-4 4 4 4-4M4 16v5h16v-5" />
            </svg>
            <span>Xuất CSV</span>
          </button>
        </div>
      }
    >
      <DataState loading={query.loading} error={query.error} retry={query.reload} />
      {data && (
        <>
          <AdminReportContent data={data.overview} />
          <p className="mt-5 text-xs text-[#64748B]">
            Kỳ báo cáo: <b className="font-semibold text-[#111827]">{reportDate(data.overview.period.fromDate)} – {reportDate(data.overview.period.toDate)}</b> · {data.overview.timeZone}. Cập nhật lúc {dateTime(data.overview.generatedAtUtc)}.
          </p>
        </>
      )}
    </AdminShell>
  )
}
