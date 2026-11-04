import { useEffect, useRef, useState } from "react"
import { AdminShell } from "../../components/admin"
import AdminReportContent from "../../components/AdminReportContent"
import { Button } from "../../components/ui"
import { adminApi } from "../../api/admin"
import { validateDateRange } from "./formValidation"
import { reportDate } from "./reportMetrics"
import { DataState, DateFilters, dateRange, dateTime, downloadCsv, roleNames, statusNames, useAdminQuery, vietnamDate } from "../../components/adminData"

function downloadFile(filename: string, content: string, mime: string) {
  const url = URL.createObjectURL(new Blob([content], { type: mime }))
  const anchor = document.createElement("a")
  anchor.href = url
  anchor.download = filename
  document.body.appendChild(anchor)
  anchor.click()
  anchor.remove()
  setTimeout(() => URL.revokeObjectURL(url), 1000)
}

export default function Reports() {
  const [range, setRange] = useState(() => dateRange(30))
  const [activePreset, setActivePreset] = useState<number | null>(30)
  const [draftRange, setDraftRange] = useState(range)
  const [exportOpen, setExportOpen] = useState(false)
  const pickerRef = useRef<HTMLDetailsElement>(null)
  const exportRef = useRef<HTMLDivElement>(null)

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
        if (exportRef.current && !exportRef.current.contains(event.target)) {
          setExportOpen(false)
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
    setExportOpen(false)
    const { overview } = data
    downloadCsv(`bao-cao-quan-tri-${overview.period.fromDate}-${overview.period.toDate}.csv`, buildReportRows())
  }

  const exportExcel = () => {
    if (!data) return
    setExportOpen(false)
    const { overview } = data
    const rows = buildReportRows()
    const tsv = "\uFEFF" + rows.map(r => r.map(c => String(c ?? "")).join("\t")).join("\r\n")
    downloadFile(
      `bao-cao-quan-tri-${overview.period.fromDate}-${overview.period.toDate}.xls`,
      tsv,
      "application/vnd.ms-excel;charset=utf-8",
    )
  }

  const exportJson = () => {
    if (!data) return
    setExportOpen(false)
    const { overview } = data
    downloadFile(
      `bao-cao-quan-tri-${overview.period.fromDate}-${overview.period.toDate}.json`,
      JSON.stringify(data, null, 2),
      "application/json;charset=utf-8",
    )
  }

  const exportPdfPrint = () => {
    setExportOpen(false)
    window.print()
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
            ].map(([days, label]) => {
              const isAct = activePreset === days
              return (
                <button
                  key={label}
                  type="button"
                  onClick={() => applyPreset(Number(days))}
                  className={`rounded-md px-2.5 py-1.5 font-semibold transition cursor-pointer ${
                    isAct ? "bg-[#EFF6FF] text-[#1D4ED8]" : "text-[#64748B] hover:text-[#111827]"
                  }`}
                >
                  {label}
                </button>
              )
            })}
          </div>

          {/* Chọn khoảng ngày tùy chỉnh */}
          <details
            ref={pickerRef}
            className="relative"
            onToggle={event => {
              if (event.currentTarget.open) setDraftRange(range)
            }}
            onKeyDown={event => {
              if (event.key === "Escape" && pickerRef.current) pickerRef.current.open = false
            }}
          >
            <summary
              className="inline-flex h-10 cursor-pointer list-none items-center gap-2 rounded-lg border border-[#E2E8F0] bg-white px-3.5 text-xs font-semibold text-[#111827] transition hover:border-[#CBD5E1] hover:bg-[#F8FAFC] [&::-webkit-details-marker]:hidden"
              aria-label="Chọn kỳ báo cáo"
            >
              <svg viewBox="0 0 24 24" className="size-4 text-[#2563EB]" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" aria-hidden="true">
                <rect x="3" y="5" width="18" height="16" rx="2" />
                <path d="M7 3v4M17 3v4M3 11h18" />
              </svg>
              <span>
                {reportDate(range.fromDate)} – {reportDate(range.toDate)}
              </span>
              <svg viewBox="0 0 20 20" className="size-3.5 text-[#64748B]" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
                <path d="m5 7.5 5 5 5-5" />
              </svg>
            </summary>
            <form
              noValidate
              className="absolute right-0 top-full z-30 mt-2 w-[min(90vw,420px)] rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xl"
              onSubmit={event => {
                event.preventDefault()
                if (!draftValid) return
                setActivePreset(null)
                setRange({ ...draftRange })
                query.reload()
                if (pickerRef.current) pickerRef.current.open = false
              }}
            >
              <h2 className="mb-3.5 text-sm font-semibold text-[#111827]">Tùy chỉnh kỳ báo cáo</h2>
              <DateFilters {...draftRange} onChange={setDraftRange} />
              <div className="mt-4 flex justify-end gap-2">
                <Button
                  type="button"
                  variant="ghost"
                  onClick={() => {
                    setDraftRange(range)
                    if (pickerRef.current) pickerRef.current.open = false
                  }}
                >
                  Hủy
                </Button>
                <Button type="submit" disabled={!draftValid}>
                  Áp dụng
                </Button>
              </div>
            </form>
          </details>

          {/* Dropdown Xuất báo cáo (CSV / Excel / JSON / PDF) */}
          <div className="relative" ref={exportRef}>
            <button
              type="button"
              disabled={!data || query.loading}
              aria-expanded={exportOpen}
              onClick={() => setExportOpen(!exportOpen)}
              className="inline-flex h-10 items-center justify-center gap-2 rounded-lg bg-[#2563EB] px-4 text-sm font-semibold text-white transition hover:bg-[#1D4ED8] disabled:cursor-not-allowed disabled:opacity-50 cursor-pointer"
            >
              <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" aria-hidden="true">
                <path d="M12 3v12m-4-4 4 4 4-4M4 16v5h16v-5" />
              </svg>
              Xuất báo cáo
              <svg viewBox="0 0 20 20" className={`size-3.5 transition-transform ${exportOpen ? "rotate-180" : ""}`} fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
                <path d="m5 7.5 5 5 5-5" />
              </svg>
            </button>

            {exportOpen && data && (
              <div
                role="menu"
                aria-label="Chọn định dạng xuất báo cáo"
                className="absolute right-0 top-full z-40 mt-1.5 w-48 rounded-xl border border-[#E2E8F0] bg-white p-1.5 text-xs shadow-lg"
              >
                <button
                  type="button"
                  role="menuitem"
                  onClick={exportCsv}
                  className="flex w-full items-center justify-between rounded-lg px-3 py-2 font-medium text-[#111827] hover:bg-[#F8FAFC] cursor-pointer"
                >
                  <span>Bảng dữ liệu CSV</span>
                  <span className="rounded bg-[#F1F5F9] px-1.5 py-0.5 font-mono text-[10px] text-[#64748B]">.csv</span>
                </button>
                <button
                  type="button"
                  role="menuitem"
                  onClick={exportExcel}
                  className="flex w-full items-center justify-between rounded-lg px-3 py-2 font-medium text-[#111827] hover:bg-[#F8FAFC] cursor-pointer"
                >
                  <span>Bảng tính Excel</span>
                  <span className="rounded bg-[#DCFCE7] px-1.5 py-0.5 font-mono text-[10px] text-[#166534]">.xls</span>
                </button>
                <button
                  type="button"
                  role="menuitem"
                  onClick={exportJson}
                  className="flex w-full items-center justify-between rounded-lg px-3 py-2 font-medium text-[#111827] hover:bg-[#F8FAFC] cursor-pointer"
                >
                  <span>Dữ liệu thô JSON</span>
                  <span className="rounded bg-[#EFF6FF] px-1.5 py-0.5 font-mono text-[10px] text-[#1D4ED8]">.json</span>
                </button>
                <button
                  type="button"
                  role="menuitem"
                  onClick={exportPdfPrint}
                  className="mt-1 flex w-full items-center justify-between rounded-lg border-t border-[#E2E8F0] px-3 py-2 pt-2.5 font-medium text-[#111827] hover:bg-[#F8FAFC] cursor-pointer"
                >
                  <span>In / Lưu PDF</span>
                  <span className="rounded bg-[#FEF2F2] px-1.5 py-0.5 font-mono text-[10px] text-[#B91C1C]">.pdf</span>
                </button>
              </div>
            )}
          </div>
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
