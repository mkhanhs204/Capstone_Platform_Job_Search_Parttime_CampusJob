import { useEffect, useState } from "react"
import { Pill, RecruiterShell } from "../../components/recruiter"
import { Card, Empty } from "../../components/seeker"
import { Button, linkBtn } from "../../components/ui"
import {
  getErrorMessage,
  recruitersApi,
  type RecruiterJobSummaryDto,
} from "../../api"

const statusLabels: Record<string, [string, string]> = {
  Draft: ["Bản nháp", "bg-mist text-ink-soft"],
  Open: ["Đang tuyển", "bg-mint text-[#12793a]"],
  Closed: ["Đã đóng", "bg-pink text-[#b4235a]"],
  Expired: ["Hết hạn", "bg-mist text-ink-soft"],
  DRAFT: ["Bản nháp", "bg-mist text-ink-soft"],
  OPEN: ["Đang tuyển", "bg-mint text-[#12793a]"],
  CLOSED: ["Đã đóng", "bg-pink text-[#b4235a]"],
  EXPIRED: ["Hết hạn", "bg-mist text-ink-soft"],
}

export default function RJobs() {
  const [filter, setFilter] = useState<string>("ALL")
  const [keyword, setKeyword] = useState("")
  const [page, setPage] = useState(1)
  const [pageSize] = useState(8)

  const [loading, setLoading] = useState(true)
  const [errorMsg, setErrorMsg] = useState("")
  const [jobs, setJobs] = useState<RecruiterJobSummaryDto[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [totalPages, setTotalPages] = useState(1)

  const [actionJobId, setActionJobId] = useState<number | null>(null)
  const [actionLoading, setActionLoading] = useState(false)

  const fetchJobs = async () => {
    setLoading(true)
    setErrorMsg("")
    try {
      const res = await recruitersApi.getMyJobs({
        pageNumber: page,
        pageSize,
        keyword: keyword.trim() || undefined,
        status: filter !== "ALL" ? filter : undefined,
      })
      setJobs(res.items || [])
      setTotalCount(res.totalCount || 0)
      setTotalPages(res.totalPages || 1)
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    void fetchJobs()
  }, [filter, page])

  const handleSearch = (e: React.FormEvent) => {
    e.preventDefault()
    setPage(1)
    void fetchJobs()
  }

  const handleToggleHide = async (job: RecruiterJobSummaryDto) => {
    setActionJobId(job.id)
    setActionLoading(true)
    try {
      await recruitersApi.toggleJobVisibility(job.id, !job.isHidden)
      await fetchJobs()
    } catch (e) {
      alert(getErrorMessage(e))
    } finally {
      setActionLoading(false)
      setActionJobId(null)
    }
  }

  const formatSalary = (salary?: number | null) => {
    if (!salary) return "Thỏa thuận"
    return `${salary.toLocaleString("vi-VN")} đ/giờ`
  }

  return (
    <RecruiterShell
      active="jobs"
      title="Tin tuyển dụng"
      intro="Quản lý tất cả tin tuyển dụng theo ca làm việc, theo dõi tiến độ ứng tuyển và điều chỉnh trạng thái tin."
      action={
        <a href="#/r/new" className={linkBtn("accent")}>
          + Đăng tin mới
        </a>
      }
    >
      {/* Thanh bộ lọc & Tìm kiếm */}
      <div className="mb-6 flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-wrap gap-2">
          {[
            ["ALL", "Tất cả"],
            ["Open", "Đang tuyển"],
            ["Draft", "Bản nháp"],
            ["Closed", "Đã đóng"],
            ["Expired", "Hết hạn"],
          ].map(([k, l]) => (
            <button
              key={k}
              aria-pressed={filter === k}
              onClick={() => {
                setFilter(k)
                setPage(1)
              }}
              className={`rounded-full px-4 py-1.5 text-sm font-semibold transition-colors ${
                filter === k ? "bg-navy text-white" : "bg-white text-ink-soft hover:text-brand"
              }`}
            >
              {l}
            </button>
          ))}
        </div>

        <form onSubmit={handleSearch} className="flex gap-2">
          <input
            type="text"
            placeholder="Tìm theo tiêu đề..."
            value={keyword}
            onChange={(e) => setKeyword(e.target.value)}
            className="rounded-full border border-rule bg-white px-4 py-1.5 text-sm outline-none focus:border-brand"
          />
          <Button type="submit" variant="ghost" className="!py-1.5 text-xs">
            Tìm
          </Button>
        </form>
      </div>

      {errorMsg && (
        <div className="mb-6 rounded-2xl bg-danger/10 p-4 text-sm text-danger font-medium">
          ⚠️ {errorMsg}
        </div>
      )}

      {loading ? (
        <div className="py-20 text-center text-ink-soft">Đang nạp danh sách tin tuyển dụng...</div>
      ) : jobs.length > 0 ? (
        <div className="space-y-4">
          <ul className="space-y-4">
            {jobs.map((p) => {
              const badge = statusLabels[p.status] || ["Đang xử lý", "bg-mist text-ink-soft"]

              return (
                <li key={p.id}>
                  <Card className="!p-5 transition-shadow hover:shadow-md">
                    <div className="flex flex-wrap items-start justify-between gap-3">
                      <div className="min-w-0 flex-1">
                        <div className="flex flex-wrap items-center gap-2">
                          <a
                            href={`#/r/job/${p.id}`}
                            className="font-display text-lg font-bold text-navy hover:text-brand"
                          >
                            {p.title}
                          </a>
                          <span className="text-xs font-mono text-ink-soft">#{p.id}</span>
                        </div>
                        <p className="mt-1 text-sm text-ink-soft">
                          📂 {p.categoryName} • 📍 {p.address} • 💵 {formatSalary(p.salary)}
                        </p>
                      </div>

                      <div className="flex flex-wrap items-center gap-2">
                        {p.urgent && (
                          <span className="rounded-full bg-sun px-3 py-1 text-xs font-bold text-navy">
                            Tuyển gấp
                          </span>
                        )}
                        <Pill t={badge} />
                        {p.isHidden && (
                          <span className="rounded-full bg-mist px-3 py-1 text-xs font-bold text-ink-soft">
                            Đang ẩn
                          </span>
                        )}
                      </div>
                    </div>

                    {/* Sĩ số ca & Ứng viên */}
                    <div className="mt-4 flex flex-wrap items-center justify-between gap-3 border-t border-rule pt-4 text-sm">
                      <div className="flex flex-wrap items-center gap-4 text-xs font-medium text-ink-soft">
                        <span className="rounded-lg bg-snow px-2.5 py-1">
                          📅 <b>{p.totalShifts}</b> ca làm việc
                        </span>
                        <span className="rounded-lg bg-snow px-2.5 py-1">
                          👥 <b>{p.totalVacancies}</b> chỉ tiêu cần tuyển
                        </span>
                        <span className="rounded-lg bg-sky px-2.5 py-1 text-brand font-bold">
                          📩 <b>{p.totalApplications}</b> ứng viên đã nộp
                        </span>
                      </div>

                      <div className="flex flex-wrap items-center gap-3 font-semibold text-sm">
                        <a
                          href={`#/r/candidates?jobId=${p.id}`}
                          className="rounded-full bg-navy px-4 py-1 text-xs font-bold text-white hover:bg-brand transition-colors"
                        >
                          Duyệt ứng viên ({p.totalApplications})
                        </a>

                        <a
                          href={`#/r/edit/${p.id}`}
                          className="text-brand hover:underline"
                        >
                          Sửa tin
                        </a>

                        <button
                          type="button"
                          disabled={actionLoading && actionJobId === p.id}
                          onClick={() => handleToggleHide(p)}
                          className="text-ink-soft hover:text-brand"
                        >
                          {p.isHidden ? "Hiện tin" : "Ẩn tin"}
                        </button>
                      </div>
                    </div>
                  </Card>
                </li>
              )
            })}
          </ul>

          {/* Phân trang */}
          <div className="flex flex-wrap items-center justify-between gap-3 pt-4 text-sm text-ink-soft">
            <span>
              Hiển thị <b>{jobs.length}</b> / <b>{totalCount}</b> tin tuyển dụng
            </span>

            <div className="flex items-center gap-2">
              <Button
                variant="ghost"
                disabled={page <= 1}
                onClick={() => setPage((p) => Math.max(1, p - 1))}
                className="!py-1 !px-3 text-xs"
              >
                Trang trước
              </Button>
              <span className="font-bold text-navy text-xs">
                {page} / {totalPages || 1}
              </span>
              <Button
                variant="ghost"
                disabled={page >= totalPages}
                onClick={() => setPage((p) => p + 1)}
                className="!py-1 !px-3 text-xs"
              >
                Trang sau
              </Button>
            </div>
          </div>
        </div>
      ) : (
        <Empty
          title="Không tìm thấy tin tuyển dụng nào"
          text="Bạn chưa có tin tuyển dụng nào phù hợp với bộ lọc hiện tại."
          href="#/r/new"
          cta="Đăng tin tuyển dụng mới ngay"
        />
      )}
    </RecruiterShell>
  )
}
