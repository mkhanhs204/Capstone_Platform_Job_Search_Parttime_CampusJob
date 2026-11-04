import { useEffect, useState } from "react"
import { Pill, RecruiterShell } from "../../components/recruiter"
import { Card, Empty } from "../../components/seeker"
import { Button, linkBtn } from "../../components/ui"
import {
  getAiModerationBadge,
  getErrorMessage,
  getJobStatusBadge,
  getManagerModerationBadge,
  normalizeJobStatus,
  recruitersApi,
  type RecruiterJobSummaryDto,
} from "../../api"

export default function RJobs() {
  const [filter, setFilter] = useState<string>("ALL")
  const [visibilityFilter, setVisibilityFilter] = useState<"ALL" | "VISIBLE" | "HIDDEN">("ALL")
  const [aiModFilter, setAiModFilter] = useState<string>("ALL")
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
        isHidden:
          visibilityFilter === "HIDDEN"
            ? true
            : visibilityFilter === "VISIBLE"
            ? false
            : undefined,
        aiModerationStatus: aiModFilter !== "ALL" ? aiModFilter : undefined,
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
  }, [filter, visibilityFilter, aiModFilter, page])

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
      setErrorMsg(getErrorMessage(e))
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
      intro="Quản lý danh sách tin đăng, theo dõi số lượng hồ sơ ứng tuyển và điều chỉnh trạng thái hiển thị."
      action={
        <a href="#/r/new" className={linkBtn("accent")}>
          + Đăng tin mới
        </a>
      }
    >
      {/* KHỐI BỘ LỌC GỌN GÀNG */}
      <div className="mb-6 rounded-3xl border border-rule bg-white p-4 shadow-sm">
        <div className="flex flex-wrap items-center justify-between gap-3">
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
                type="button"
                aria-pressed={filter === k}
                onClick={() => {
                  setFilter(k)
                  setPage(1)
                }}
                className={`rounded-full px-4 py-1.5 text-xs font-semibold transition-colors ${
                  filter === k
                    ? "bg-navy text-white"
                    : "bg-snow text-ink-soft hover:text-navy"
                }`}
              >
                {l}
              </button>
            ))}
          </div>

          <div className="flex flex-wrap items-center gap-2.5">
            <select
              value={visibilityFilter}
              onChange={(e) => {
                setVisibilityFilter(e.target.value as "ALL" | "VISIBLE" | "HIDDEN")
                setPage(1)
              }}
              className="rounded-full border border-rule bg-white px-3.5 py-1.5 text-xs font-semibold text-ink-soft outline-none"
            >
              <option value="ALL">Hiển thị: Tất cả</option>
              <option value="VISIBLE">Đang hiển thị</option>
              <option value="HIDDEN">Đang ẩn</option>
            </select>

            <select
              value={aiModFilter}
              onChange={(e) => {
                setAiModFilter(e.target.value)
                setPage(1)
              }}
              className="rounded-full border border-rule bg-white px-3.5 py-1.5 text-xs font-semibold text-ink-soft outline-none"
            >
              <option value="ALL">Kiểm duyệt: Tất cả</option>
              <option value="Passed">AI Hợp lệ</option>
              <option value="Pending">Đang quét AI</option>
              <option value="Flagged">AI Gắn cờ</option>
            </select>

            <form onSubmit={handleSearch} className="flex gap-2">
              <input
                type="text"
                placeholder="Tìm theo tiêu đề..."
                value={keyword}
                onChange={(e) => setKeyword(e.target.value)}
                className="rounded-full border border-rule bg-white px-4 py-1.5 text-xs outline-none focus:border-brand"
              />
              <Button type="submit" variant="ghost" className="!py-1.5 !px-3.5 text-xs">
                Tìm
              </Button>
            </form>
          </div>
        </div>
      </div>

      {errorMsg && (
        <div className="mb-6 rounded-2xl bg-danger/10 p-4 text-sm text-danger font-medium">
          ⚠️ {errorMsg}
        </div>
      )}

      {loading ? (
        <div className="py-20 text-center text-ink-soft">Đang tải danh sách tin tuyển dụng...</div>
      ) : jobs.length > 0 ? (
        <div className="space-y-4">
          <ul className="space-y-4">
            {jobs.map((p) => {
              const normStatus = normalizeJobStatus(p.status)
              const badge = getJobStatusBadge(p.status)
              const aiBadge = getAiModerationBadge(p.aiModerationStatus)
              const mgrBadge = getManagerModerationBadge(p.managerModerationStatus)
              const isEditable = normStatus === "Draft" || normStatus === "Open"

              // Chỉ hiện cảnh báo kiểm duyệt khi cần chú ý (Đang quét, Gắn cờ, Chờ Manager duyệt, Từ chối)
              const showAiNotice =
                normStatus !== "Draft" &&
                (aiBadge[0] === "AI: Đang quét" || aiBadge[0] === "AI: Gắn cờ")
              const showMgrNotice =
                normStatus !== "Draft" &&
                (mgrBadge[0] === "Chờ Manager duyệt" || mgrBadge[0] === "Manager: Từ chối")

              return (
                <li key={p.id}>
                  <Card className="!p-5 transition-shadow hover:shadow-md">
                    <div className="flex flex-wrap items-start justify-between gap-4">
                      <div className="min-w-0 flex-1 space-y-2">
                        <div className="flex flex-wrap items-center gap-2.5">
                          <a
                            href={`#/r/job/${p.id}`}
                            className="font-display text-lg font-bold text-navy hover:text-brand"
                          >
                            {p.title}
                          </a>
                          <span className="font-mono text-xs text-ink-soft">#{p.id}</span>
                        </div>

                        <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-ink-soft">
                          <span className="font-semibold text-navy">{p.categoryName}</span>
                          <span>·</span>
                          <span className="font-semibold text-[#12793a]">{formatSalary(p.salary)}</span>
                          <span>·</span>
                          <span>{p.address}</span>
                          {p.expiredAtUtc && (
                            <>
                              <span>·</span>
                              <span>
                                Hạn nộp: {new Date(p.expiredAtUtc).toLocaleDateString("vi-VN")}
                              </span>
                            </>
                          )}
                        </div>
                      </div>

                      {/* Nhóm trạng thái tối giản, không chồng chéo */}
                      <div className="flex flex-wrap items-center gap-2">
                        {p.urgent && (
                          <span className="rounded-full bg-sun px-3 py-1 text-xs font-bold text-navy">
                            Tuyển gấp
                          </span>
                        )}
                        <Pill t={badge} />
                        {showAiNotice && <Pill t={aiBadge} />}
                        {showMgrNotice && <Pill t={mgrBadge} />}
                        {p.isHidden && (
                          <span className="rounded-full bg-mist px-3 py-1 text-xs font-bold text-ink-soft">
                            Đang ẩn
                          </span>
                        )}
                      </div>
                    </div>

                    {/* Hàng dưới: Thống kê ca làm & Các nút thao tác tách biệt */}
                    <div className="mt-4 flex flex-wrap items-center justify-between gap-4 border-t border-rule pt-4">
                      <div className="flex flex-wrap items-center gap-3 text-xs font-medium text-ink-soft">
                        <span className="rounded-xl bg-snow border border-rule px-3 py-1.5">
                          <b className="text-navy">{p.totalShifts}</b> ca làm việc
                        </span>
                        <span className="rounded-xl bg-snow border border-rule px-3 py-1.5">
                          <b className="text-navy">{p.totalVacancies}</b> chỉ tiêu
                        </span>
                        <span className="rounded-xl bg-sky/70 px-3 py-1.5 text-brand font-bold">
                          <b>{p.totalApplications}</b> hồ sơ ứng tuyển
                        </span>
                      </div>

                      <div className="flex flex-wrap items-center gap-2.5">
                        <a
                          href={`#/r/candidates?jobId=${p.id}`}
                          className="rounded-full bg-navy px-4 py-1.5 text-xs font-bold text-white hover:bg-brand transition-colors"
                        >
                          Duyệt ứng viên ({p.totalApplications})
                        </a>

                        <a
                          href={`#/r/job/${p.id}`}
                          className="rounded-full border border-rule bg-snow px-4 py-1.5 text-xs font-semibold text-navy hover:border-brand hover:bg-sky hover:text-brand transition-colors"
                        >
                          Chi tiết tin
                        </a>

                        {isEditable && (
                          <a
                            href={`#/r/edit/${p.id}`}
                            className="rounded-full border border-rule bg-white px-4 py-1.5 text-xs font-semibold text-navy hover:border-brand hover:text-brand transition-colors"
                          >
                            Chỉnh sửa
                          </a>
                        )}

                        <button
                          type="button"
                          disabled={actionLoading && actionJobId === p.id}
                          onClick={() => void handleToggleHide(p)}
                          className="rounded-full border border-rule bg-white px-4 py-1.5 text-xs font-semibold text-ink-soft hover:border-brand hover:text-navy transition-colors"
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
