import { useEffect, useRef, useState } from "react"
import { AdminShell } from "../../components/admin"
import AdminReportContent from "../../components/AdminReportContent"
import { Button, linkBtn } from "../../components/ui"
import { adminApi } from "../../api/admin"
import { validateDateRange } from "./formValidation"
import { reportDate } from "./reportMetrics"
import { DataState, DateFilters, dateRange, dateTime, downloadCsv, roleNames, statusNames, useAdminQuery, vietnamDate } from "../../components/adminData"

export default function Reports() {
  const [range, setRange] = useState(() => dateRange(30))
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
      if (event.target instanceof Node && pickerRef.current && !pickerRef.current.contains(event.target)) pickerRef.current.open = false
    }
    document.addEventListener("mousedown", outside)
    return () => document.removeEventListener("mousedown", outside)
  }, [])
  const exportReport = () => {
    if (!data) return
    const { overview, logs } = data
    downloadCsv("bao-cao-quan-tri-" + overview.period.fromDate + "-" + overview.period.toDate + ".csv", [
      ["Chỉ số", "Giá trị"], ["Từ ngày", overview.period.fromDate], ["Đến ngày", overview.period.toDate], ["Múi giờ", overview.timeZone],
      ["Tổng tài khoản hiện tại", overview.totalUsers], ["Tài khoản hoạt động", overview.activeUsers],
      ["Tài khoản mới trong kỳ", overview.newUsers], ["Tài khoản mới kỳ trước", overview.previousNewUsers],
      ...overview.roleDistribution.map(role => [roleNames[role.role] ?? role.role, role.totalUsers]),
      ...overview.statusDistribution.map(row => [statusNames[row.status] ?? row.status, row.count]),
      ["Đăng nhập thành công", overview.successfulLogins], ["Thay đổi trạng thái tài khoản", overview.accountStatusChanges], ["SYSTEM_ERROR", overview.systemErrors],
      ["Tổng sự kiện", logs.totalEvents], ["Đăng nhập thất bại", logs.failedLogins], ["Sự kiện lỗi theo mức độ", logs.errorEvents],
      ["Sự kiện bảo mật", logs.securityEvents], ["Thay đổi dữ liệu", logs.dataChanges],
      ...logs.topEventTypes.map(event => [event.name, event.count]), [],
      ["Ngày", "Số sự kiện"], ...logs.dailyTrend.map(day => [day.date, day.count]), [],
      ["Tăng trưởng người dùng", overview.growthFromDate + " – " + overview.growthToDate],
      ["Ngày", "Tổng tài khoản mới", "Người tìm việc", "Nhà tuyển dụng"],
      ...overview.growth.map(day => [day.date, day.newUsers, day.newJobSeekers, day.newRecruiters]),
    ])
  }
  return <AdminShell active="reports" title="Báo cáo quản trị"
    intro="Phân tích tăng trưởng, trạng thái tài khoản và hoạt động hệ thống theo kỳ báo cáo."
    action={<div className="flex flex-wrap items-center gap-3">
      <details ref={pickerRef} className="relative" onToggle={event => { if (event.currentTarget.open) setDraftRange(range) }}
        onKeyDown={event => { if (event.key === "Escape" && pickerRef.current) pickerRef.current.open = false }}>
        <summary className={linkBtn("ghost") + " cursor-pointer list-none [&::-webkit-details-marker]:hidden"} aria-label="Chọn kỳ báo cáo">
          <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" aria-hidden="true"><rect x="3" y="5" width="18" height="16" rx="2" /><path d="M7 3v4M17 3v4M3 11h18" /></svg>
          {reportDate(range.fromDate)} – {reportDate(range.toDate)}
        </summary>
        <form noValidate className="absolute right-0 top-full z-30 mt-3 w-[min(90vw,430px)] rounded-[28px] border border-rule bg-white p-5 shadow-2xl"
          onSubmit={event => { event.preventDefault(); if (!draftValid) return; setRange({ ...draftRange }); query.reload(); if (pickerRef.current) pickerRef.current.open = false }}>
          <h2 className="mb-4 text-sm font-semibold text-navy">Chọn kỳ báo cáo</h2>
          <DateFilters {...draftRange} onChange={setDraftRange} />
          <div className="mt-4 flex justify-end gap-2">
            <Button type="button" variant="ghost" onClick={() => { setDraftRange(range); if (pickerRef.current) pickerRef.current.open = false }}>Hủy</Button>
            <Button type="submit" disabled={!draftValid}>Áp dụng</Button>
          </div>
        </form>
      </details>
      <Button type="button" disabled={!data || query.loading} onClick={exportReport}>
        <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" aria-hidden="true"><path d="M12 3v12m-4-4 4 4 4-4M4 16v5h16v-5" /></svg>Xuất báo cáo
      </Button>
    </div>}>
    <DataState loading={query.loading} error={query.error} retry={query.reload} />
    {data && <>
      <AdminReportContent data={data.overview} />
      <p className="mt-5 text-xs text-ink-soft">Kỳ báo cáo: {reportDate(data.overview.period.fromDate)} – {reportDate(data.overview.period.toDate)} · {data.overview.timeZone}. Cập nhật: {dateTime(data.overview.generatedAtUtc)}. Số lượng và trạng thái tài khoản là dữ liệu hiện tại.</p>
    </>}
  </AdminShell>
}
