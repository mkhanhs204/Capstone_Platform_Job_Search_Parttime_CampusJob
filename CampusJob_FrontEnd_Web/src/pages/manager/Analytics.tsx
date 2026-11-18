import { useState } from "react"
import { adminApi } from "../../api/admin"
import {
  DataState,
  DateFilters,
  EmptyData,
  Metric,
  adminInput,
  dateRange,
  dateTime,
  number,
  useAdminQuery,
  vietnamDate,
} from "../../components/adminData"
import { ManagerShell } from "../../components/manager"
import { Card } from "../../components/seeker"
import { Button } from "../../components/ui"
import { validateDateRange } from "../../utils/formValidation"
import { reportDate } from "../../utils/reportMetrics"

const REPORT_TYPE_LABELS: Record<string, string> = {
  USER: "Người dùng",
  JOB: "Tin tuyển dụng",
  POST: "Bài viết",
  COMMENT: "Bình luận",
  REVIEW: "Đánh giá",
}

const JOB_STATUS_LABELS: Record<string, string> = {
  OPEN: "Đang tuyển",
  CLOSED: "Đã đóng",
  EXPIRED: "Hết hạn",
  HIDDEN: "Đã ẩn",
  DRAFT: "Nháp",
  0: "Nháp",
  1: "Đang tuyển",
  2: "Đã đóng",
  3: "Hết hạn",
  4: "Đã ẩn",
}

function Bars({ rows }: { rows: { label: string; value: number; display?: string }[] }) {
  const max = Math.max(1, ...rows.map((r) => r.value))
  if (rows.length === 0) return <EmptyData>Chưa có dữ liệu trong kỳ đã chọn.</EmptyData>
  return (
    <ul className="space-y-3">
      {rows.map((row) => (
        <li key={row.label} className="grid grid-cols-[130px_1fr_auto] items-center gap-3 text-sm">
          <span className="truncate text-ink-soft">{row.label}</span>
          <span className="h-3 overflow-hidden rounded-full bg-mist">
            <span className="block h-3 rounded-full bg-brand" style={{ width: `${(row.value / max) * 100}%` }} />
          </span>
          <b className="text-navy">{row.display ?? number(row.value)}</b>
        </li>
      ))}
    </ul>
  )
}

export default function Analytics() {
  const [range, setRange] = useState(() => dateRange(30))
  const [role, setRole] = useState("")
  const [exporting, setExporting] = useState(false)
  const [exportError, setExportError] = useState("")

  const datesValid = Object.keys(validateDateRange(range, vietnamDate())).length === 0

  const query = useAdminQuery(
    async (signal) => {
      if (!datesValid) throw new Error("Vui lòng chọn khoảng ngày hợp lệ để xem phân tích.")
      const [stats, perf] = await Promise.all([
        adminApi.operationalStatistics({ ...range, role: role || undefined }, signal),
        adminApi.jobPostingPerformance({ ...range, pageNumber: 1, pageSize: 8 }, signal),
      ])
      return { stats, perf }
    },
    [range.fromDate, range.toDate, role],
  )

  const data = datesValid ? query.data : null

  const applyPreset = (days: number) => {
    setRange(dateRange(days))
  }

  const handleExport = async () => {
    if (!datesValid) return
    setExporting(true)
    setExportError("")
    try {
      const blob = await adminApi.operationalStatisticsExport({ ...range, role: role || undefined })
      const url = window.URL.createObjectURL(blob)
      const a = document.createElement("a")
      a.href = url
      a.download = `operational-statistics-${range.fromDate}-${range.toDate}.csv`
      document.body.appendChild(a)
      a.click()
      a.remove()
      window.URL.revokeObjectURL(url)
    } catch (err) {
      setExportError(err instanceof Error ? err.message : "Không thể xuất tệp CSV.")
    } finally {
      setExporting(false)
    }
  }

  return (
    <ManagerShell
      active="analytics"
      title="Phân tích vận hành"
      intro="Số liệu tổng hợp trực tiếp từ dữ liệu người dùng, tin tuyển dụng, báo cáo và giao dịch trong kỳ."
      action={
        <div className="flex flex-wrap items-center gap-2">
          {[7, 30, 90].map((d) => (
            <button
              key={d}
              type="button"
              onClick={() => applyPreset(d)}
              className="rounded-full border border-slate-200/90 bg-white px-3.5 py-1.5 text-xs font-semibold text-ink-soft transition hover:border-brand/50 hover:text-navy cursor-pointer"
            >
              {d} ngày
            </button>
          ))}
          <Button variant="primary" onClick={() => void handleExport()} disabled={exporting || !data}>
            {exporting ? "Đang xuất…" : "Xuất CSV"}
          </Button>
        </div>
      }
    >
      <div className="mb-5 flex flex-wrap items-end justify-between gap-4 rounded-[24px] border-2 border-slate-400/75 bg-white p-4">
        <DateFilters fromDate={range.fromDate} toDate={range.toDate} onChange={setRange} />
        <label className="grid gap-1 text-xs font-semibold text-ink-soft">
          <span>Vai trò</span>
          <select
            aria-label="Lọc vai trò phân tích"
            value={role}
            onChange={(e) => setRole(e.target.value)}
            className={adminInput}
          >
            <option value="">Tất cả vai trò</option>
            <option value="JOBSEEKER">Sinh viên</option>
            <option value="RECRUITER">Nhà tuyển dụng</option>
          </select>
        </label>
      </div>

      {exportError && (
        <div role="alert" className="mb-4 rounded-2xl bg-pink px-4 py-3 text-sm text-danger">
          {exportError}
        </div>
      )}

      <DataState loading={query.loading} error={query.error} retry={query.reload} />

      {data && (
        <div className="space-y-6">
          <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <Metric
              label="Người dùng hoạt động"
              value={number(data.stats.activeUsers)}
              hint={`${number(data.stats.newUsers)} tài khoản mới trong kỳ`}
              tone="bg-sky"
            />
            <Metric
              label="Tin tuyển dụng đã đăng"
              value={number(data.stats.jobsPosted)}
              hint={`${number(data.perf.expiredJobs)} tin hết hạn trong kỳ`}
              tone="bg-lilac"
            />
            <Metric
              label="Đơn ứng tuyển"
              value={number(data.stats.applications)}
              hint={`Hoàn tất ${number(data.stats.completedApplications)} (${data.stats.completionRate.toLocaleString("vi-VN", { maximumFractionDigits: 1 })}%)`}
              tone="bg-mint/60"
            />
            <Metric
              label="Doanh thu gói tin"
              value={`${number(data.stats.revenue)}đ`}
              hint={`${number(data.stats.paidTransactions)}/${number(data.stats.transactions)} giao dịch PAID`}
              tone="bg-butter"
            />
          </div>

          <div className="grid gap-6 lg:grid-cols-2">
            <Card title="Phễu tuyển dụng trong kỳ">
              <Bars
                rows={[
                  { label: "Đơn ứng tuyển", value: data.perf.applications },
                  { label: "Đã chọn lọc", value: data.perf.selectedApplications },
                  { label: "Đã nhận việc", value: data.perf.hiredApplications },
                  { label: "Đã hoàn tất", value: data.perf.completedApplications },
                ]}
              />
              <p className="mt-4 text-xs text-ink-soft">
                Tỷ lệ tuyển dụng đạt{" "}
                <b className="text-navy">{data.perf.hiringRate.toLocaleString("vi-VN", { maximumFractionDigits: 1 })}%</b>{" "}
                trên tổng số {number(data.perf.totalJobs)} tin phát sinh trong kỳ.
              </p>
            </Card>

            <Card title="Báo cáo vi phạm theo đối tượng">
              <Bars
                rows={(data.stats.reportDistribution ?? []).map((item) => ({
                  label: REPORT_TYPE_LABELS[(item.targetType ?? "").toUpperCase()] ?? item.targetType ?? "Khác",
                  value: item.count,
                }))}
              />
            </Card>

            <Card title="Hoạt động gần đây theo ngày (tin & ứng tuyển)">
              <Bars
                rows={(data.stats.activity ?? []).slice(-8).map((day) => ({
                  label: reportDate(day.date),
                  value: day.jobsPosted + day.applications,
                  display: `${number(day.jobsPosted)} tin · ${number(day.applications)} đơn`,
                }))}
              />
            </Card>

            <Card title="Doanh thu theo ngày (nghìn đồng)">
              <Bars
                rows={(data.stats.activity ?? [])
                  .filter((day) => day.revenue > 0 || day.transactions > 0)
                  .slice(-8)
                  .map((day) => ({
                    label: reportDate(day.date),
                    value: Math.round(day.revenue / 1000),
                    display: `${number(day.revenue)}đ (${number(day.transactions)} gd)`,
                  }))}
              />
            </Card>
          </div>

          <Card title="Hiệu quả tin tuyển dụng trong kỳ" className="overflow-hidden">
            {data.perf.jobs.items.length > 0 ? (
              <div className="overflow-x-auto">
                <table className="w-full min-w-[680px] text-left text-sm">
                  <thead className="border-b border-rule text-xs uppercase tracking-wide text-ink-soft">
                    <tr>
                      <th className="py-2.5 pr-4">Tin tuyển dụng</th>
                      <th className="py-2.5 pr-4">Danh mục</th>
                      <th className="py-2.5 pr-4">Trạng thái</th>
                      <th className="py-2.5 pr-4 text-right">Ứng tuyển / Chỉ tiêu</th>
                      <th className="py-2.5 pr-4 text-right">Nhận việc / Hoàn tất</th>
                      <th className="py-2.5 text-right">Tỷ lệ tuyển</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-rule">
                    {data.perf.jobs.items.map((job) => (
                      <tr key={job.jobId}>
                        <td className="py-3 pr-4">
                          <span className="block font-semibold text-navy">{job.title ?? `Tin #${job.jobId}`}</span>
                          <span className="text-xs text-ink-soft">{job.companyName ?? job.recruiterId ?? "—"}</span>
                        </td>
                        <td className="py-3 pr-4 text-ink-soft">{job.categoryName ?? `#${job.categoryId}`}</td>
                        <td className="py-3 pr-4 text-ink-soft">
                          {JOB_STATUS_LABELS[String(job.status).toUpperCase()] ?? String(job.status)}
                        </td>
                        <td className="py-3 pr-4 text-right">
                          {number(job.applications)} / {number(job.vacancies)}
                        </td>
                        <td className="py-3 pr-4 text-right">
                          {number(job.hiredApplications)} / {number(job.completedApplications)}
                        </td>
                        <td className="py-3 text-right font-semibold text-navy">
                          {job.hiringRate.toLocaleString("vi-VN", { maximumFractionDigits: 1 })}%
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            ) : (
              <EmptyData>Chưa có tin tuyển dụng nào trong khoảng thời gian đã chọn.</EmptyData>
            )}
          </Card>

          <p className="text-xs text-ink-soft">Dữ liệu cập nhật lúc {dateTime(data.stats.generatedAtUtc)}.</p>
        </div>
      )}
    </ManagerShell>
  )
}
