import { useEffect, useState } from "react"
import { Pill, RecruiterShell } from "../../components/recruiter"
import { CandidateModal } from "../../components/CandidateModal"
import { Card, Empty, areaCls, initials } from "../../components/seeker"
import { Button } from "../../components/ui"
import {
  getErrorMessage,
  recruitersApi,
  type JobCandidateItemDto,
  type JobShiftDetailDto,
  type RecruiterJobSummaryDto,
} from "../../api"

const statusTone: Record<string, [string, string]> = {
  Pending: ["Chờ duyệt", "bg-sky text-brand"],
  Offered: ["Đã gửi lời mời", "bg-butter text-[#8a6a00]"],
  Confirmed: ["Đã chốt ca", "bg-mint text-[#12793a]"],
  Completed: ["Hoàn thành", "bg-lilac text-[#5b34c9]"],
  Rejected: ["Đã từ chối", "bg-pink text-[#b4235a]"],
  NoShow: ["Vắng mặt", "bg-mist text-ink-soft"],
  Withdrawn: ["Đã rút đơn", "bg-mist text-ink-soft"],
  PENDING: ["Chờ duyệt", "bg-sky text-brand"],
  OFFERED: ["Đã gửi lời mời", "bg-butter text-[#8a6a00]"],
  CONFIRMED: ["Đã chốt ca", "bg-mint text-[#12793a]"],
  COMPLETED: ["Hoàn thành", "bg-lilac text-[#5b34c9]"],
  REJECTED: ["Đã từ chối", "bg-pink text-[#b4235a]"],
  NO_SHOW: ["Vắng mặt", "bg-mist text-ink-soft"],
}

export default function Candidates() {
  // Parse initial query params if navigated with ?jobId=...&shiftId=...
  const queryParams = new URLSearchParams(window.location.hash.split("?")[1] || "")
  const initialJobId = Number(queryParams.get("jobId")) || 0
  const initialShiftId = Number(queryParams.get("shiftId")) || 0

  const [jobs, setJobs] = useState<RecruiterJobSummaryDto[]>([])
  const [selectedJobId, setSelectedJobId] = useState<number>(initialJobId)
  const [shifts, setShifts] = useState<JobShiftDetailDto[]>([])
  const [selectedShiftId, setSelectedShiftId] = useState<number>(initialShiftId)

  const [statusFilter, setStatusFilter] = useState<string>("ALL")
  const [aiFilter, setAiFilter] = useState<string>("ALL")
  const [keyword, setKeyword] = useState<string>("")
  const [page, setPage] = useState<number>(1)
  const [pageSize] = useState<number>(10)

  const [loadingJobs, setLoadingJobs] = useState<boolean>(true)
  const [loadingCandidates, setLoadingCandidates] = useState<boolean>(false)
  const [candidates, setCandidates] = useState<JobCandidateItemDto[]>([])
  const [totalCount, setTotalCount] = useState<number>(0)
  const [totalPages, setTotalPages] = useState<number>(1)
  const [errorMsg, setErrorMsg] = useState<string>("")

  // Active modal application id
  const [activeAppId, setActiveAppId] = useState<number | null>(null)

  // 1. Load recruiter jobs
  useEffect(() => {
    let active = true
    setLoadingJobs(true)
    void recruitersApi
      .getMyJobs({ pageSize: 50 })
      .then((res) => {
        if (!active) return
        const list = res.items || []
        setJobs(list)
        if (list.length > 0) {
          if (!selectedJobId || !list.some((j) => j.id === selectedJobId)) {
            setSelectedJobId(list[0].id)
          }
        }
      })
      .catch((e) => {
        if (!active) return
        setErrorMsg(getErrorMessage(e))
      })
      .finally(() => {
        if (active) setLoadingJobs(false)
      })

    return () => {
      active = false
    }
  }, [])

  // 2. Load shifts when job changes
  useEffect(() => {
    if (!selectedJobId) {
      setShifts([])
      return
    }

    let active = true
    void recruitersApi
      .getJobManageDetail(selectedJobId)
      .then((job) => {
        if (!active) return
        setShifts(job.shifts || [])
      })
      .catch(() => {
        if (!active) return
        setShifts([])
      })

    return () => {
      active = false
    }
  }, [selectedJobId])

  // 3. Fetch candidates for current filters
  const fetchCandidates = async () => {
    if (!selectedJobId) return

    setLoadingCandidates(true)
    setErrorMsg("")
    try {
      const res = await recruitersApi.getJobCandidates(selectedJobId, {
        jobTimeSlotId: selectedShiftId > 0 ? selectedShiftId : undefined,
        status: statusFilter !== "ALL" ? statusFilter : undefined,
        keyword: keyword.trim() || undefined,
        aiScreeningStatus: aiFilter !== "ALL" ? aiFilter : undefined,
        pageNumber: page,
        pageSize,
      })

      setCandidates(res.items || [])
      setTotalCount(res.totalCount || 0)
      setTotalPages(res.totalPages || 1)
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
      setCandidates([])
    } finally {
      setLoadingCandidates(false)
    }
  }

  useEffect(() => {
    void fetchCandidates()
  }, [selectedJobId, selectedShiftId, statusFilter, aiFilter, page])

  const handleSearch = (e: React.FormEvent) => {
    e.preventDefault()
    setPage(1)
    void fetchCandidates()
  }

  return (
    <RecruiterShell
      active="candidates"
      title="Tuyển dụng & Quản lý Ứng viên"
      intro="Sàng lọc hồ sơ bằng AI Gemini, gửi lời mời nhận việc, xác nhận hoàn thành ca làm và đánh giá sinh viên."
    >
      {/* Thanh bộ lọc theo Tin tuyển dụng & Ca làm việc */}
      <div className="mb-6 grid gap-3 sm:grid-cols-2 rounded-2xl border border-rule bg-white p-4">
        <div>
          <label className="block text-xs font-bold uppercase text-ink-soft mb-1">
            Chọn công việc cần duyệt ứng viên
          </label>
          <select
            value={selectedJobId}
            onChange={(e) => {
              setSelectedJobId(Number(e.target.value))
              setSelectedShiftId(0)
              setPage(1)
            }}
            className={`${areaCls} !py-2 text-sm font-semibold`}
          >
            {jobs.length > 0 ? (
              jobs.map((j) => (
                <option key={j.id} value={j.id}>
                  #{j.id} — {j.title} ({j.totalApplications} đơn)
                </option>
              ))
            ) : (
              <option value={0}>Không có tin tuyển dụng nào</option>
            )}
          </select>
        </div>

        <div>
          <label className="block text-xs font-bold uppercase text-ink-soft mb-1">
            Lọc theo ca làm việc cụ thể
          </label>
          <select
            value={selectedShiftId}
            onChange={(e) => {
              setSelectedShiftId(Number(e.target.value))
              setPage(1)
            }}
            className={`${areaCls} !py-2 text-sm font-semibold`}
          >
            <option value={0}>Tất cả ca làm việc ({shifts.length} ca)</option>
            {shifts.map((s) => (
              <option key={s.id} value={s.id}>
                {new Date(s.workDate).toLocaleDateString("vi-VN", { weekday: "short", day: "2-digit", month: "2-digit" })}{" "}
                (⏰ {s.startTime.slice(0, 5)} - {s.endTime.slice(0, 5)}) • Còn {Math.max(0, s.vacancies - s.confirmedCount - s.activeOfferedCount)}/{s.vacancies} chỗ
              </option>
            ))}
          </select>
        </div>
      </div>

      {/* Tabs trạng thái đơn */}
      <div className="mb-5 flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-wrap gap-1.5">
          {[
            ["ALL", "Tất cả"],
            ["Pending", "Chờ duyệt"],
            ["Offered", "Đã gửi Offer"],
            ["Confirmed", "Đã chốt ca"],
            ["Completed", "Hoàn thành"],
            ["Rejected", "Đã từ chối"],
            ["NoShow", "Vắng mặt"],
          ].map(([k, l]) => (
            <button
              key={k}
              aria-pressed={statusFilter === k}
              onClick={() => {
                setStatusFilter(k)
                setPage(1)
              }}
              className={`rounded-full px-3.5 py-1.5 text-xs font-semibold transition-colors ${
                statusFilter === k ? "bg-navy text-white" : "bg-white text-ink-soft hover:text-brand"
              }`}
            >
              {l}
            </button>
          ))}
        </div>

        {/* Lọc AI & Tìm kiếm */}
        <div className="flex flex-wrap items-center gap-2">
          <select
            value={aiFilter}
            onChange={(e) => {
              setAiFilter(e.target.value)
              setPage(1)
            }}
            className="rounded-full border border-rule bg-white px-3 py-1.5 text-xs font-semibold text-ink-soft outline-none"
          >
            <option value="ALL">Tiến trình AI: Tất cả</option>
            <option value="Completed">✨ AI đã chấm xong</option>
            <option value="Processing">🔄 AI đang phân tích</option>
            <option value="Pending">⏳ AI đang chờ lượt</option>
          </select>

          <form onSubmit={handleSearch} className="flex gap-1.5">
            <input
              type="text"
              placeholder="Tìm tên, trường..."
              value={keyword}
              onChange={(e) => setKeyword(e.target.value)}
              className="w-36 sm:w-44 rounded-full border border-rule bg-white px-3 py-1.5 text-xs outline-none focus:border-brand"
            />
            <Button type="submit" variant="ghost" className="!py-1.5 !px-2.5 text-xs">
              Tìm
            </Button>
          </form>
        </div>
      </div>

      {errorMsg && (
        <div className="mb-6 rounded-2xl bg-danger/10 p-4 text-sm font-semibold text-danger">
          ⚠️ {errorMsg}
        </div>
      )}

      {/* Danh sách Ứng viên */}
      {loadingCandidates || loadingJobs ? (
        <div className="py-20 text-center text-ink-soft">Đang nạp danh sách ứng viên & phân tích AI...</div>
      ) : candidates.length > 0 ? (
        <div className="space-y-3">
          <ul className="space-y-3">
            {candidates.map((c) => {
              const pill = statusTone[c.status] || [c.status, "bg-mist text-ink-soft"]
              const isAiReady = c.totalCriteriaCount > 0

              return (
                <li key={c.applicationId}>
                  <Card className="!p-4 transition-shadow hover:shadow-md">
                    <div className="flex flex-wrap items-center justify-between gap-4">
                      {/* Avatar & Thông tin cá nhân */}
                      <div className="flex items-center gap-3.5 min-w-0 flex-1">
                        {c.avatarUrl ? (
                          <img
                            src={c.avatarUrl}
                            alt={c.fullName}
                            className="size-12 rounded-2xl object-cover border border-rule"
                          />
                        ) : (
                          <span className="grid size-12 place-items-center rounded-2xl bg-sun font-display text-base font-bold text-navy">
                            {initials(c.fullName)}
                          </span>
                        )}

                        <div className="min-w-0">
                          <div className="flex items-center gap-2">
                            <span className="font-display font-bold text-navy text-base hover:text-brand">
                              {c.fullName}
                            </span>
                            <span className="text-xs font-mono text-ink-soft">#{c.applicationId}</span>
                          </div>

                          <p className="text-xs text-ink-soft">
                            {c.school || "Sinh viên"} {c.major ? `• ${c.major}` : ""}
                          </p>

                          {/* Điểm uy tín */}
                          <div className="mt-1 flex flex-wrap items-center gap-3 text-xs">
                            <span className="font-bold text-[#b88700]">
                              ⭐ {c.averageRating ? c.averageRating.toFixed(1) : "5.0"}
                              <span className="text-[11px] font-normal text-ink-soft ml-1">
                                ({c.totalReviews} đánh giá)
                              </span>
                            </span>
                            <span className="text-ink-soft">•</span>
                            <span className="text-[#12793a] font-semibold">
                              ✓ {c.completedCount} ca đã làm
                            </span>
                            {c.noShowCount > 0 && (
                              <>
                                <span className="text-ink-soft">•</span>
                                <span className="text-danger font-semibold">
                                  ⚠️ {c.noShowCount} lần bùng ca
                                </span>
                              </>
                            )}
                          </div>
                        </div>
                      </div>

                      {/* Ca làm việc đăng ký */}
                      <div className="text-right text-xs">
                        <span className="font-semibold text-navy block">
                          📅 {new Date(c.shiftWorkDate).toLocaleDateString("vi-VN", {
                            weekday: "short",
                            day: "2-digit",
                            month: "2-digit",
                          })}
                        </span>
                        <span className="font-mono text-ink-soft block">
                          ⏰ {c.shiftStartTime?.slice(0, 5)} - {c.shiftEndTime?.slice(0, 5)}
                        </span>
                      </div>

                      {/* Kết quả AI & Trạng thái */}
                      <div className="flex flex-col items-end gap-1.5">
                        <div className="flex items-center gap-2">
                          {isAiReady && (
                            <span
                              className={`rounded-full px-2.5 py-0.5 text-xs font-bold ${
                                c.matchedCriteriaCount === c.totalCriteriaCount
                                  ? "bg-mint text-[#12793a]"
                                  : c.matchedCriteriaCount > 0
                                  ? "bg-butter text-[#8a6a00]"
                                  : "bg-pink text-[#b4235a]"
                              }`}
                            >
                              ✨ {c.matchedCriteriaCount}/{c.totalCriteriaCount} Tiêu chí đạt
                            </span>
                          )}
                          <Pill t={pill} />
                        </div>

                        <Button
                          variant="ghost"
                          onClick={() => setActiveAppId(c.applicationId)}
                          className="!py-1 !px-3 text-xs font-bold !text-brand hover:underline"
                        >
                          Xem CV & Đánh giá AI ↗
                        </Button>
                      </div>
                    </div>
                  </Card>
                </li>
              )
            })}
          </ul>

          {/* Phân trang */}
          <div className="flex flex-wrap items-center justify-between gap-3 pt-3 text-sm text-ink-soft">
            <span>
              Hiển thị <b>{candidates.length}</b> / <b>{totalCount}</b> ứng viên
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
          title="Chưa có ứng viên nào"
          text="Không có hồ sơ nào phù hợp với bộ lọc ca làm và trạng thái hiện tại."
          href="#/r/jobs"
          cta="Quay lại danh sách tin tuyển dụng"
        />
      )}

      {/* Modal Chi tiết Ứng viên & Sàng lọc AI */}
      {activeAppId !== null && (
        <CandidateModal
          jobId={selectedJobId}
          applicationId={activeAppId}
          onClose={() => setActiveAppId(null)}
          onActionSuccess={() => {
            void fetchCandidates()
          }}
        />
      )}
    </RecruiterShell>
  )
}
