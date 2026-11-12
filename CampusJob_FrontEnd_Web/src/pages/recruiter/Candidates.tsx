import { useEffect, useState } from "react"
import { Pill, RecruiterShell, Stars } from "../../components/recruiter"
import { Card, Empty, Modal, areaCls, initials } from "../../components/seeker"
import { Button } from "../../components/ui"
import {
  formatDaysOfWeekVi,
  getApplicationStatusBadge,
  getErrorMessage,
  JobType,
  normalizeApplicationStatus,
  normalizeCriterionMatchStatus,
  normalizeJobStatus,
  normalizeJobType,
  recruitersApi,
  type JobCandidateCriterionDetailDto,
  type JobCandidateItemDto,
  type JobRecurringShiftDto,
  type RecruiterJobShiftDetailDto,
  type RecruiterJobSummaryDto,
} from "../../api"
import { formatShiftTimeRange, toShortTime } from "../../utils/shiftTimeHelper"

const PRIMARY_STATUS_TABS = [
  ["ALL", "Tất cả"],
  ["Pending", "Chờ duyệt"],
  ["Offered", "Đã gửi lời mời"],
  ["Confirmed", "Đã chốt ca"],
  ["Completed", "Hoàn thành"],
  ["Rejected", "Đã từ chối"],
] as const

const SECONDARY_STATUS_OPTIONS = [
  ["NoShow", "Vắng mặt"],
  ["Withdrawn", "Đã rút đơn"],
  ["OfferExpired", "Hết hạn lời mời"],
  ["Declined", "Ứng viên từ chối"],
  ["CancelledConflict", "Hủy do trùng ca"],
] as const

export default function Candidates() {
  const queryParams = new URLSearchParams(window.location.hash.split("?")[1] || "")
  const initialJobId = Number(queryParams.get("jobId")) || 0
  const initialShiftId = Number(queryParams.get("shiftId")) || 0
  const initialRecurringShiftId = Number(queryParams.get("recurringShiftId")) || 0

  const [jobs, setJobs] = useState<RecruiterJobSummaryDto[]>([])
  const [selectedJobId, setSelectedJobId] = useState<number>(initialJobId)
  const [selectedJobType, setSelectedJobType] = useState<JobType>(JobType.SpecificShift)
  const [shifts, setShifts] = useState<RecruiterJobShiftDetailDto[]>([])
  const [recurringShifts, setRecurringShifts] = useState<JobRecurringShiftDto[]>([])
  const [jobCriteria, setJobCriteria] = useState<JobCandidateCriterionDetailDto[]>([])
  const [selectedShiftId, setSelectedShiftId] = useState<number>(initialShiftId)
  const [selectedRecurringShiftId, setSelectedRecurringShiftId] = useState<number>(initialRecurringShiftId)

  // Filters
  const [statusFilter, setStatusFilter] = useState<string>("ALL")
  const [aiFilter, setAiFilter] = useState<string>("ALL")
  const [keyword, setKeyword] = useState<string>("")
  const [selectedCriterionIds, setSelectedCriterionIds] = useState<number[]>([])
  const [matchMode, setMatchMode] = useState<"AND" | "OR">("AND")
  const [onlyRequiredMatched, setOnlyRequiredMatched] = useState<boolean>(false)

  const [page, setPage] = useState<number>(1)
  const [pageSize] = useState<number>(10)

  const [loadingJobs, setLoadingJobs] = useState<boolean>(true)
  const [loadingCandidates, setLoadingCandidates] = useState<boolean>(false)
  const [allMatchedCandidates, setAllMatchedCandidates] = useState<JobCandidateItemDto[]>([])
  const [candidates, setCandidates] = useState<JobCandidateItemDto[]>([])
  const [totalCount, setTotalCount] = useState<number>(0)
  const [totalPages, setTotalPages] = useState<number>(1)
  const [errorMsg, setErrorMsg] = useState<string>("")
  const [batchSuccessMsg, setBatchSuccessMsg] = useState<string>("")

  // Quick Action Modal (Complete shift, Batch Offer, Batch Complete & Give feedback right on list)
  const [actionModal, setActionModal] = useState<{
    type: "complete" | "review" | "batch_offer" | "batch_complete"
    cand: JobCandidateItemDto
    batchItems?: JobCandidateItemDto[]
  } | null>(null)
  const [rating, setRating] = useState<number>(5)
  const [reviewComment, setReviewComment] = useState<string>("")
  const [modalSubmitting, setModalSubmitting] = useState<boolean>(false)
  const [modalError, setModalError] = useState<string>("")

  // 1. Load recruiter jobs
  useEffect(() => {
    let active = true
    setLoadingJobs(true)
    void recruitersApi
      .getMyJobs({ pageSize: 50 })
      .then((res) => {
        if (!active) return
        const rawList = res.items || []
        // Loại bỏ các tin Bản nháp (Draft) và sắp xếp ưu tiên tin có nhiều hồ sơ lên đầu
        const sortedList = rawList
          .filter((j) => normalizeJobStatus(j.status) !== "Draft")
          .sort((a, b) => (b.totalApplications ?? 0) - (a.totalApplications ?? 0))

        setJobs(sortedList)
        // Nếu URL truyền vào jobId nhưng không tồn tại trong danh sách thì đưa về Tất cả (0)
        if (selectedJobId > 0 && !sortedList.some((j) => j.id === selectedJobId)) {
          setSelectedJobId(0)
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

  // 2. Load shifts & AI criteria when job changes
  useEffect(() => {
    if (!selectedJobId) {
      setShifts([])
      setRecurringShifts([])
      setJobCriteria([])
      setSelectedCriterionIds([])
      setSelectedJobType(JobType.SpecificShift)
      return
    }

    let active = true
    void recruitersApi
      .getJobManageDetail(selectedJobId)
      .then((job) => {
        if (!active) return
        setSelectedJobType(normalizeJobType(job.jobType))
        setShifts(job.shifts || [])
        setRecurringShifts(job.recurringShifts || [])
        setJobCriteria(job.candidateCriteria || [])
        setSelectedCriterionIds([])
      })
      .catch(() => {
        if (!active) return
        setShifts([])
        setRecurringShifts([])
        setJobCriteria([])
        setSelectedJobType(JobType.SpecificShift)
      })

    return () => {
      active = false
    }
  }, [selectedJobId])

  // 3. Fetch candidates for current filters
  const fetchCandidates = async () => {
    if (loadingJobs) return

    setLoadingCandidates(true)
    setErrorMsg("")
    try {
      let fullList: JobCandidateItemDto[] = []
      if (selectedJobId > 0) {
        const res = await recruitersApi.getJobCandidates(selectedJobId, {
          jobTimeSlotId:
            selectedJobType === JobType.SpecificShift && selectedShiftId > 0 ? selectedShiftId : undefined,
          jobRecurringShiftId:
            selectedJobType === JobType.RecurringParttime && selectedRecurringShiftId > 0
              ? selectedRecurringShiftId
              : undefined,
          status: statusFilter !== "ALL" ? statusFilter : undefined,
          keyword: keyword.trim() || undefined,
          aiScreeningStatus: aiFilter !== "ALL" ? aiFilter : undefined,
          matchedCriterionIds: selectedCriterionIds.length > 0 ? selectedCriterionIds : undefined,
          matchMode: selectedCriterionIds.length > 0 ? matchMode : undefined,
          onlyRequiredCriteriaMatched: onlyRequiredMatched ? true : undefined,
          pageNumber: 1,
          pageSize: 100,
        })
        fullList = (res.items || []).map((item) => ({
          ...item,
          jobId: item.jobId || selectedJobId,
        }))
      } else {
        // Chế độ "Tất cả tin tuyển dụng" (selectedJobId === 0)
        const jobsWithApps = jobs.filter((j) => (j.totalApplications ?? 0) > 0)
        if (jobsWithApps.length === 0) {
          setAllMatchedCandidates([])
          setCandidates([])
          setTotalCount(0)
          setTotalPages(1)
          return
        }

        const results = await Promise.all(
          jobsWithApps.map((j) =>
            recruitersApi
              .getJobCandidates(j.id, {
                status: statusFilter !== "ALL" ? statusFilter : undefined,
                keyword: keyword.trim() || undefined,
                aiScreeningStatus: aiFilter !== "ALL" ? aiFilter : undefined,
                onlyRequiredCriteriaMatched: onlyRequiredMatched ? true : undefined,
                pageNumber: 1,
                pageSize: 100,
              })
              .then((res) => ({
                items: (res.items || []).map((it) => ({ ...it, jobId: it.jobId || j.id })),
              }))
              .catch(() => ({ items: [] as JobCandidateItemDto[] }))
          )
        )

        fullList = results
          .flatMap((r) => r.items || [])
          .sort(
            (a, b) =>
              new Date(b.appliedAtUtc || 0).getTime() - new Date(a.appliedAtUtc || 0).getTime()
          )
      }

      setAllMatchedCandidates(fullList)

      // Gộp các đơn của cùng 1 ứng viên trong cùng 1 tin tuyển dụng để hiển thị gọn gàng theo từng ứng viên
      const seen = new Set<string>()
      const displaySource = fullList.filter((item) => {
        const key = `${item.jobId || selectedJobId}_${item.jobSeekerId}`
        if (seen.has(key)) return false
        seen.add(key)
        return true
      })

      const total = displaySource.length
      const pages = Math.max(1, Math.ceil(total / pageSize))
      const safePage = Math.min(page, pages)
      const startIdx = (safePage - 1) * pageSize

      setCandidates(displaySource.slice(startIdx, startIdx + pageSize))
      setTotalCount(total)
      setTotalPages(pages)
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
      setAllMatchedCandidates([])
      setCandidates([])
    } finally {
      setLoadingCandidates(false)
    }
  }

  useEffect(() => {
    void fetchCandidates()
  }, [
    loadingJobs,
    jobs,
    selectedJobId,
    selectedJobType,
    selectedShiftId,
    selectedRecurringShiftId,
    statusFilter,
    aiFilter,
    selectedCriterionIds,
    matchMode,
    onlyRequiredMatched,
    page,
  ])

  const handleSearch = (e: React.FormEvent) => {
    e.preventDefault()
    setPage(1)
    void fetchCandidates()
  }

  const handleModalComplete = async () => {
    if (!actionModal) return
    setModalSubmitting(true)
    setModalError("")
    try {
      await recruitersApi.confirmJobCompletion(
        actionModal.cand.jobId || selectedJobId,
        actionModal.cand.applicationId
      )
      // Tự động chuyển tiếp sang bước chấm sao & nhận xét ngay lập tức
      setActionModal((prev) => (prev ? { ...prev, type: "review" } : null))
      setRating(5)
      setReviewComment("")
      void fetchCandidates()
    } catch (e) {
      setModalError(getErrorMessage(e))
    } finally {
      setModalSubmitting(false)
    }
  }

  const handleModalBatchOffer = async () => {
    if (!actionModal || !actionModal.batchItems || actionModal.batchItems.length === 0) return
    setModalSubmitting(true)
    setModalError("")
    setBatchSuccessMsg("")
    try {
      const targets = actionModal.batchItems
      const results = await Promise.allSettled(
        targets.map((item) =>
          recruitersApi.sendJobOffer(item.jobId || selectedJobId, item.applicationId)
        )
      )
      const okCount = results.filter((r) => r.status === "fulfilled").length
      const failItem = results.find((r) => r.status === "rejected") as PromiseRejectedResult | undefined

      if (okCount === 0 && failItem) {
        setModalError(getErrorMessage(failItem.reason))
        return
      }

      setActionModal(null)
      setBatchSuccessMsg(
        `✓ Đã gửi lời mời nhận việc đồng loạt cho ${okCount}/${targets.length} ca của ứng viên ${actionModal.cand.fullName}.`
      )
      void fetchCandidates()
    } catch (e) {
      setModalError(getErrorMessage(e))
    } finally {
      setModalSubmitting(false)
    }
  }

  const handleModalBatchComplete = async () => {
    if (!actionModal || !actionModal.batchItems || actionModal.batchItems.length === 0) return
    setModalSubmitting(true)
    setModalError("")
    setBatchSuccessMsg("")
    try {
      const targets = actionModal.batchItems
      const results = await Promise.allSettled(
        targets.map((item) =>
          recruitersApi.confirmJobCompletion(item.jobId || selectedJobId, item.applicationId)
        )
      )
      const okCount = results.filter((r) => r.status === "fulfilled").length
      const failItem = results.find((r) => r.status === "rejected") as PromiseRejectedResult | undefined

      if (okCount === 0 && failItem) {
        setModalError(getErrorMessage(failItem.reason))
        return
      }

      setBatchSuccessMsg(
        `✓ Đã xác nhận hoàn thành đồng loạt ${okCount}/${targets.length} ca của ứng viên ${actionModal.cand.fullName}.`
      )
      // Chuyển sang bước chấm sao đánh giá
      setActionModal((prev) => (prev ? { ...prev, type: "review" } : null))
      setRating(5)
      setReviewComment("")
      void fetchCandidates()
    } catch (e) {
      setModalError(getErrorMessage(e))
    } finally {
      setModalSubmitting(false)
    }
  }

  const handleModalReview = async () => {
    if (!actionModal) return
    if (reviewComment.trim().length > 1000) {
      setModalError("Nhận xét đánh giá không được vượt quá 1000 ký tự.")
      return
    }
    setModalSubmitting(true)
    setModalError("")
    try {
      await recruitersApi.reviewCandidate(
        actionModal.cand.jobId || selectedJobId,
        actionModal.cand.applicationId,
        {
          rating,
          comment: reviewComment.trim() || undefined,
        }
      )
      setActionModal(null)
      void fetchCandidates()
    } catch (e) {
      setModalError(getErrorMessage(e))
    } finally {
      setModalSubmitting(false)
    }
  }

  const toggleCriterionFilter = (criterionId: number) => {
    setPage(1)
    setSelectedCriterionIds((prev) =>
      prev.includes(criterionId) ? prev.filter((id) => id !== criterionId) : [...prev, criterionId]
    )
  }

  const resetAiFilters = () => {
    setPage(1)
    setSelectedCriterionIds([])
    setMatchMode("AND")
    setOnlyRequiredMatched(false)
    setAiFilter("ALL")
  }

  const isSecondaryStatus = SECONDARY_STATUS_OPTIONS.some(([k]) => k === statusFilter)

  return (
    <RecruiterShell
      active="candidates"
      title="Quản lý & Sàng lọc Ứng viên"
      intro="Lọc hồ sơ ứng viên theo ca làm việc, trạng thái đơn và kết quả đánh giá tiêu chí AI."
    >
      {/* KHỐI BỘ LỌC TINH GỌN (COMPACT TOOLBAR) */}
      <div className="mb-4 rounded-2xl border border-rule bg-white p-3.5 shadow-sm space-y-3">
        {/* Hàng 1: Chọn tin tuyển dụng, Chọn ca làm & Tìm kiếm */}
        <div className="grid gap-2.5 sm:grid-cols-2 lg:grid-cols-[1.3fr_1.1fr_260px]">
          <div>
            <select
              value={selectedJobId}
              onChange={(e) => {
                setSelectedJobId(Number(e.target.value))
                setSelectedShiftId(0)
                setSelectedRecurringShiftId(0)
                setPage(1)
              }}
              className="w-full h-9 rounded-xl border border-rule bg-snow px-3 text-xs font-semibold text-navy outline-none focus:border-brand focus:bg-white transition-colors"
              title="Chọn tin tuyển dụng cần quản lý"
            >
              {jobs.length > 0 ? (
                <>
                  <option value={0}>
                    Tất cả tin tuyển dụng (
                    {jobs.reduce((sum, j) => sum + (j.totalApplications ?? 0), 0)} hồ sơ)
                  </option>
                  {jobs.map((j) => (
                    <option key={j.id} value={j.id}>
                      {j.title} ({j.totalApplications ?? 0} hồ sơ)
                    </option>
                  ))}
                </>
              ) : (
                <option value={0}>Chưa có tin tuyển dụng</option>
              )}
            </select>
          </div>

          <div>
            {selectedJobId === 0 ? (
              <select
                disabled
                className="w-full h-9 rounded-xl border border-rule bg-snow px-3 text-xs font-semibold text-navy outline-none cursor-not-allowed opacity-60"
              >
                <option value={0}>Chọn 1 tin cụ thể để lọc theo ca</option>
              </select>
            ) : selectedJobType === JobType.RecurringParttime ? (
              <select
                value={selectedRecurringShiftId}
                onChange={(e) => {
                  setSelectedRecurringShiftId(Number(e.target.value))
                  setPage(1)
                }}
                className="w-full h-9 rounded-xl border border-rule bg-snow px-3 text-xs font-semibold text-navy outline-none focus:border-brand focus:bg-white transition-colors"
                title="Lọc theo nhóm ca cố định"
              >
                <option value={0}>Tất cả nhóm ca ({recurringShifts.length} nhóm)</option>
                {recurringShifts.map((rs) => (
                  <option key={rs.id} value={rs.id}>
                    {rs.shiftName} ({formatDaysOfWeekVi(rs.daysOfWeek)} · {toShortTime(rs.startTime)}–{toShortTime(rs.endTime)}) · Chốt {rs.confirmedCount}/{rs.vacancies}
                  </option>
                ))}
              </select>
            ) : selectedJobType === JobType.ProjectDeadline ? (
              <select
                disabled
                className="w-full h-9 rounded-xl border border-rule bg-snow px-3 text-xs font-semibold text-navy outline-none cursor-not-allowed opacity-75"
              >
                <option value={0}>Toàn bộ dự án (Không chia ca · Theo dõi theo deadline)</option>
              </select>
            ) : (
              <select
                value={selectedShiftId}
                onChange={(e) => {
                  setSelectedShiftId(Number(e.target.value))
                  setPage(1)
                }}
                className="w-full h-9 rounded-xl border border-rule bg-snow px-3 text-xs font-semibold text-navy outline-none focus:border-brand focus:bg-white transition-colors"
                title="Lọc theo ca làm việc cụ thể"
              >
                <option value={0}>Tất cả ca làm việc ({shifts.length} ca)</option>
                {shifts.map((s) => (
                  <option key={s.id} value={s.id}>
                    {new Date(s.workDate).toLocaleDateString("vi-VN", {
                      weekday: "short",
                      day: "2-digit",
                      month: "2-digit",
                    })}{" "}
                    ({formatShiftTimeRange(s.startTime, s.endTime)}) · Chốt {s.confirmedCount}/
                    {s.vacancies}
                  </option>
                ))}
              </select>
            )}
          </div>

          <form onSubmit={handleSearch} className="flex gap-1.5">
            <div className="relative flex-1">
              <span className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-ink-soft">
                <svg viewBox="0 0 24 24" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round">
                  <circle cx="11" cy="11" r="6" />
                  <path d="m16 16 4 4" />
                </svg>
              </span>
              <input
                type="text"
                placeholder="Tìm tên ứng viên..."
                value={keyword}
                onChange={(e) => setKeyword(e.target.value)}
                className="w-full h-9 rounded-xl border border-rule bg-snow pl-8 pr-3 text-xs text-navy outline-none focus:border-brand focus:bg-white"
              />
            </div>
            <Button type="submit" variant="ghost" className="h-9 !px-3.5 text-xs font-bold shrink-0">
              Tìm
            </Button>
          </form>
        </div>

        {/* Hàng 2: Tabs trạng thái tinh gọn & Đếm tổng số */}
        <div className="flex flex-wrap items-center justify-between gap-2 border-t border-rule/70 pt-2.5">
          <div className="flex flex-wrap items-center gap-1.5">
            {PRIMARY_STATUS_TABS.map(([k, l]) => {
              const label =
                k === "Confirmed"
                  ? selectedJobType === JobType.SpecificShift
                    ? "Đã chốt ca"
                    : "Đã nhận việc"
                  : l
              return (
                <button
                  key={k}
                  type="button"
                  aria-pressed={statusFilter === k}
                  onClick={() => {
                    setStatusFilter(k)
                    setPage(1)
                  }}
                  className={`rounded-full px-3 py-1 text-xs font-semibold transition-colors ${
                    statusFilter === k
                      ? "bg-navy text-white shadow-xs"
                      : "bg-snow text-ink-soft hover:bg-mist hover:text-navy"
                  }`}
                >
                  {label}
                </button>
              )
            })}

            <select
              value={isSecondaryStatus ? statusFilter : ""}
              onChange={(e) => {
                setStatusFilter(e.target.value || "ALL")
                setPage(1)
              }}
              className={`rounded-full border px-3 py-1 text-xs font-semibold outline-none transition-colors cursor-pointer ${
                isSecondaryStatus
                  ? "border-navy bg-navy text-white"
                  : "border-rule bg-white text-ink-soft hover:border-brand"
              }`}
            >
              <option value="">Trạng thái khác...</option>
              {SECONDARY_STATUS_OPTIONS.map(([k, l]) => (
                <option key={k} value={k} className="bg-white text-navy">
                  {l}
                </option>
              ))}
            </select>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            <select
              value={aiFilter}
              onChange={(e) => {
                setAiFilter(e.target.value)
                setPage(1)
              }}
              className="rounded-full border border-rule bg-white px-3 py-1 text-xs font-semibold text-ink-soft outline-none hover:border-brand transition-colors cursor-pointer"
            >
              <option value="ALL">Đánh giá AI: Tất cả</option>
              <option value="Completed">Đã có đánh giá AI</option>
              <option value="Pending">Đang đối chiếu AI</option>
            </select>
          </div>
        </div>

        {/* Hàng 3: Bộ lọc Tiêu chí AI tinh gọn 1 hàng mỏng (Single-row inline bar) */}
        {jobCriteria.length > 0 && (
          <div className="flex flex-wrap items-center justify-between gap-y-2 gap-x-3 rounded-xl border border-rule bg-snow/60 px-3 py-2 text-xs">
            {/* Nhóm chip tiêu chí */}
            <div className="flex flex-wrap items-center gap-1.5">
              <span className="font-bold text-navy flex items-center gap-1 mr-1">
                <span>⚡</span>
                <span>Tiêu chí AI:</span>
              </span>
              {jobCriteria.map((crit) => {
                const active = selectedCriterionIds.includes(crit.id)
                return (
                  <button
                    key={crit.id}
                    type="button"
                    onClick={() => toggleCriterionFilter(crit.id)}
                    className={`inline-flex items-center gap-1 rounded-full px-2.5 py-0.5 text-xs font-semibold transition ${
                      active
                        ? "bg-brand text-white shadow-xs"
                        : "border border-rule bg-white text-navy hover:border-brand hover:bg-sky/30"
                    }`}
                    title={crit.criterionValue ? `Chi tiết: ${crit.criterionValue}` : undefined}
                  >
                    <span>{active ? "✓" : "+"}</span>
                    <span>{crit.criterionName}</span>
                    {crit.isRequired && (
                      <span
                        className={active ? "text-white font-black" : "text-danger font-black"}
                        title="Tiêu chí bắt buộc của tin tuyển dụng"
                      >
                        *
                      </span>
                    )}
                  </button>
                )
              })}

              {(selectedCriterionIds.length > 0 || onlyRequiredMatched || aiFilter !== "ALL") && (
                <button
                  type="button"
                  onClick={resetAiFilters}
                  className="ml-1 text-[11px] font-semibold text-danger hover:underline cursor-pointer"
                >
                  ✕ Xóa lọc
                </button>
              )}
            </div>

            {/* Nhóm điều kiện kết hợp & checkbox bắt buộc */}
            <div className="flex flex-wrap items-center gap-3">
              {/* Chỉ hiện chọn điều kiện kết hợp khi chọn TỪ 2 TIÊU CHÍ TRỞ LÊN */}
              {selectedCriterionIds.length >= 2 && (
                <div className="flex items-center gap-1.5 rounded-full border border-rule bg-white px-2.5 py-0.5 shadow-2xs">
                  <span className="text-[11px] font-medium text-ink-soft">Điều kiện:</span>
                  <select
                    value={matchMode}
                    onChange={(e) => {
                      setMatchMode(e.target.value as "AND" | "OR")
                      setPage(1)
                    }}
                    className="bg-transparent font-bold text-navy outline-none text-xs cursor-pointer"
                    title="Chế độ lọc kết hợp: đạt tất cả tiêu chí hoặc chỉ cần đạt ít nhất một tiêu chí."
                  >
                    <option value="AND">Phải đạt đủ cả {selectedCriterionIds.length} tiêu chí</option>
                    <option value="OR">Chỉ cần đạt 1 trong {selectedCriterionIds.length} tiêu chí</option>
                  </select>
                </div>
              )}

              {/* Checkbox lọc bắt buộc */}
              <label
                className="flex items-center gap-1.5 cursor-pointer font-semibold text-navy hover:text-brand select-none"
                title="Ứng viên không đạt bất kỳ tiêu chí có gắn dấu * đỏ nào sẽ bị ẩn khỏi danh sách"
              >
                <input
                  type="checkbox"
                  checked={onlyRequiredMatched}
                  onChange={(e) => {
                    setOnlyRequiredMatched(e.target.checked)
                    setPage(1)
                  }}
                  className="size-3.5 rounded accent-[var(--color-brand)] cursor-pointer"
                />
                <span className="text-xs">Chỉ hiện ứng viên đạt tiêu chí bắt buộc (*)</span>
              </label>
            </div>
          </div>
        )}
      </div>

      {batchSuccessMsg && (
        <div className="mb-4 flex items-center justify-between rounded-2xl border border-emerald-200 bg-mint/40 p-3.5 text-sm font-bold text-[#12793a]">
          <span>{batchSuccessMsg}</span>
          <button
            type="button"
            onClick={() => setBatchSuccessMsg("")}
            className="ml-3 text-xs font-semibold text-[#12793a] hover:underline cursor-pointer"
          >
            Đóng
          </button>
        </div>
      )}

      {errorMsg && (
        <div className="mb-4 rounded-2xl bg-danger/10 p-3.5 text-sm font-semibold text-danger">
          ⚠️ {errorMsg}
        </div>
      )}

      {/* DANH SÁCH ỨNG VIÊN — BỐ CỤC GỌN GÀNG, MẬT ĐỘ CAO */}
      {loadingCandidates || loadingJobs ? (
        <div className="py-20 text-center text-ink-soft">Đang tải danh sách ứng viên...</div>
      ) : candidates.length > 0 ? (
        <div className="space-y-3">
          <ul className="space-y-2.5">
            {candidates.map((c) => {
              const effectiveJobId = c.jobId || selectedJobId
              const siblingApps = allMatchedCandidates
                .filter(
                  (item) =>
                    (item.jobId || selectedJobId) === effectiveJobId &&
                    item.jobSeekerId === c.jobSeekerId
                )
                .sort((a, b) =>
                  `${a.workDate || ""}T${a.startTime || ""}`.localeCompare(
                    `${b.workDate || ""}T${b.startTime || ""}`
                  )
                )

              const pendingSiblings = siblingApps.filter(
                (item) => normalizeApplicationStatus(item.status) === "Pending"
              )
              const confirmedSiblings = siblingApps.filter(
                (item) => normalizeApplicationStatus(item.status) === "Confirmed"
              )

              const candJobType =
                c.jobType !== undefined && c.jobType !== null
                  ? normalizeJobType(c.jobType)
                  : selectedJobType !== undefined
                  ? selectedJobType
                  : !c.jobTimeSlotId && !c.jobRecurringShiftId
                  ? JobType.ProjectDeadline
                  : c.jobRecurringShiftId
                  ? JobType.RecurringParttime
                  : JobType.SpecificShift

              const pill = getApplicationStatusBadge(c.status, candJobType)
              const normStatus = normalizeApplicationStatus(c.status)
              const isContactUnlocked = siblingApps.some((item) => {
                const st = normalizeApplicationStatus(item.status)
                return st === "Confirmed" || st === "Completed" || st === "NoShow"
              })
              const workDateStr = c.workDate || ""
              const startTimeStr = c.startTime || ""
              const endTimeStr = c.endTime || ""
              const completedCount = c.completedShiftsCount ?? 0
              const detailHref = `#/r/candidate/${effectiveJobId}/${c.applicationId}`
              const candidateJobTitle =
                selectedJobId === 0 ? jobs.find((j) => j.id === effectiveJobId)?.title : undefined

              return (
                <li key={c.applicationId}>
                  <Card className="!p-3.5 transition-shadow hover:shadow-md">
                    <div className="grid gap-3 lg:grid-cols-[1fr_260px_195px] items-center">
                      {/* CỘT 1: Hồ sơ ứng viên & Uy tín */}
                      <div className="flex items-start gap-3 min-w-0">
                        {c.avatarUrl ? (
                          <img
                            src={c.avatarUrl}
                            alt={c.fullName}
                            className="size-10 shrink-0 rounded-xl object-cover border border-rule"
                          />
                        ) : (
                          <span className="grid size-10 shrink-0 place-items-center rounded-xl bg-sun font-display text-sm font-bold text-navy">
                            {initials(c.fullName)}
                          </span>
                        )}

                        <div className="min-w-0 flex-1 space-y-1">
                          <div className="flex flex-wrap items-center gap-2">
                            <a
                              href={detailHref}
                              className="font-display text-sm font-bold text-navy hover:text-brand"
                            >
                              {c.fullName}
                            </a>
                            {c.hasCvSnapshot && (
                              <span className="rounded-md bg-sky px-2 py-0.5 text-[11px] font-semibold text-brand">
                                Có CV
                              </span>
                            )}
                          </div>

                          {candidateJobTitle && (
                            <p
                              className="text-xs font-semibold text-brand truncate"
                              title={candidateJobTitle}
                            >
                              💼 {candidateJobTitle}
                            </p>
                          )}

                          <p className="text-xs text-ink-soft truncate">
                            {isContactUnlocked ? (
                              c.phoneNumber || c.email || "Chưa có liên hệ"
                            ) : (
                              <span className="inline-flex items-center gap-1 text-ink-soft">
                                <span>🔒</span>
                                <span>
                                  {candJobType === JobType.SpecificShift
                                    ? "Liên hệ mở sau khi chốt ca"
                                    : "Liên hệ mở sau khi tuyển"}
                                </span>
                              </span>
                            )}
                          </p>

                          <div className="flex flex-wrap items-center gap-2.5 text-xs text-ink-soft">
                            <span className="font-semibold text-[#b88700]">
                              ★ {c.averageRating ? c.averageRating.toFixed(1) : "—"}
                            </span>
                            <span>·</span>
                            <span className="font-medium text-[#12793a]">
                              {completedCount} ca hoàn thành
                            </span>
                            {c.noShowCount > 0 && (
                              <>
                                <span>·</span>
                                <span className="font-medium text-danger">
                                  {c.noShowCount} vắng mặt
                                </span>
                              </>
                            )}
                          </div>
                        </div>
                      </div>

                      {/* CỘT 2: Ca làm việc (Hỗ trợ hiển thị gom nhiều ca) & Tóm tắt Tiêu chí AI */}
                      <div className="space-y-1.5 border-t border-rule pt-2.5 lg:border-t-0 lg:border-l lg:pl-4 lg:pt-0">
                        {siblingApps.length > 1 ? (
                          <div className="space-y-1.5">
                            <div className="flex items-center justify-between text-xs">
                              <span className="font-bold text-navy">
                                Đã nộp {siblingApps.length} ca
                              </span>
                              {pendingSiblings.length > 0 && (
                                <span className="rounded bg-butter/60 px-1.5 py-0.2 text-[10px] font-bold text-[#8a6a00]">
                                  {pendingSiblings.length} chờ duyệt
                                </span>
                              )}
                            </div>

                            {/* Dải chip ngày siêu gọn gàng */}
                            <div className="flex flex-wrap gap-1">
                              {siblingApps.map((appItem) => {
                                const appStatus = normalizeApplicationStatus(appItem.status)
                                const badgeCls =
                                  appStatus === "Confirmed" || appStatus === "Completed"
                                    ? "bg-mint/60 text-[#12793a] border-emerald-200"
                                    : appStatus === "Offered"
                                    ? "bg-sky text-brand border-sky-300"
                                    : appStatus === "Pending"
                                    ? "bg-butter/60 text-[#8a6a00] border-amber-200"
                                    : "bg-snow text-ink-soft border-rule"
                                const dateFormatted = appItem.workDate
                                  ? new Date(appItem.workDate).toLocaleDateString("vi-VN", {
                                      day: "2-digit",
                                      month: "2-digit",
                                    })
                                  : "—"
                                return (
                                  <a
                                    key={appItem.applicationId}
                                    href={`#/r/candidate/${effectiveJobId}/${appItem.applicationId}`}
                                    className={`inline-flex items-center rounded-md border px-1.5 py-0.5 text-[11px] font-semibold hover:opacity-80 transition ${badgeCls}`}
                                    title={`Ca ${dateFormatted} (${formatShiftTimeRange(appItem.startTime || "", appItem.endTime || "")}): ${appStatus}`}
                                  >
                                    {dateFormatted}
                                  </a>
                                )
                              })}
                            </div>

                            <p className="font-mono text-[11px] text-ink-soft">
                              {formatShiftTimeRange(startTimeStr, endTimeStr)}
                            </p>
                          </div>
                        ) : (
                          <div>
                            <p className="text-xs font-bold text-navy">
                              {c.recurringShiftName ? (
                                <span className="text-brand font-bold">
                                  {c.recurringShiftName}
                                  {c.recurringDaysOfWeek ? ` (${formatDaysOfWeekVi(c.recurringDaysOfWeek)})` : ""}
                                </span>
                              ) : !c.jobTimeSlotId && !c.jobRecurringShiftId ? (
                                <span className="text-indigo-700 font-bold">Dự án / Freelance</span>
                              ) : workDateStr ? (
                                new Date(workDateStr).toLocaleDateString("vi-VN", {
                                  weekday: "short",
                                  day: "2-digit",
                                  month: "2-digit",
                                  year: "numeric",
                                })
                              ) : (
                                "Chưa rõ ngày"
                              )}
                            </p>
                            <p className="font-mono text-[11px] text-ink-soft mt-0.5">
                              {candJobType === JobType.ProjectDeadline ? (
                                <span className="font-sans text-[11px] text-ink-soft">Theo dõi theo hạn chót</span>
                              ) : startTimeStr && endTimeStr ? (
                                formatShiftTimeRange(startTimeStr, endTimeStr)
                              ) : c.recurringShiftName ? (
                                <span className="text-[11px] text-ink-soft">Nhóm ca cố định</span>
                              ) : (
                                ""
                              )}
                              {c.shiftVacancies > 0
                                ? ` · ${
                                    candJobType === JobType.ProjectDeadline
                                      ? "Đã tuyển"
                                      : "Đã chốt"
                                  } ${c.shiftConfirmedCount}/${c.shiftVacancies}`
                                : ""}
                            </p>
                          </div>
                        )}

                        {c.criteriaResults && c.criteriaResults.length > 0 ? (
                          <div className="flex flex-wrap gap-1">
                            {c.criteriaResults.map((cr) => {
                              const mStatus = normalizeCriterionMatchStatus(cr.matchStatus)
                              const cls =
                                mStatus === "MATCH"
                                  ? "bg-mint/70 text-[#12793a]"
                                  : mStatus === "NO_MATCH"
                                  ? "bg-pink/60 text-[#b4235a]"
                                  : "bg-butter/60 text-[#8a6a00]"
                              const symbol = mStatus === "MATCH" ? "✓" : mStatus === "NO_MATCH" ? "✕" : "?"
                              return (
                                <span
                                  key={cr.criterionId}
                                  className={`rounded-md px-1.5 py-0.5 text-[10px] font-semibold ${cls}`}
                                  title={`${cr.criterionName}: ${mStatus}`}
                                >
                                  {symbol} {cr.criterionName}
                                </span>
                              )
                            })}
                          </div>
                        ) : (
                          <span className="block text-[11px] text-ink-soft">
                            Không yêu cầu tiêu chí riêng
                          </span>
                        )}
                      </div>

                      {/* CỘT 3: Trạng thái đơn & Hành động nhanh (Hỗ trợ duyệt trọn gói nhiều ca) */}
                      <div className="flex flex-row lg:flex-col items-center lg:items-end justify-between gap-2 border-t border-rule pt-2.5 lg:border-t-0 lg:pt-0">
                        <Pill t={pill} />

                        {pendingSiblings.length >= 2 ? (
                          <div className="flex flex-col items-end gap-1">
                            <button
                              type="button"
                              onClick={() => {
                                setModalError("")
                                setActionModal({
                                  type: "batch_offer",
                                  cand: c,
                                  batchItems: pendingSiblings,
                                })
                              }}
                              className="rounded-full bg-brand px-3 py-1 text-xs font-bold text-white hover:bg-brand-dark shadow-sm transition-all whitespace-nowrap cursor-pointer flex items-center gap-1"
                              title={`Gửi lời mời nhận việc đồng loạt cho cả ${pendingSiblings.length} ca đang chờ duyệt của ứng viên này`}
                            >
                              <span>✨</span> Mời cả {pendingSiblings.length} ca
                            </button>
                            <a
                              href={detailHref}
                              className="text-[11px] font-semibold text-ink-soft hover:text-brand transition-colors"
                            >
                              Xem hồ sơ →
                            </a>
                          </div>
                        ) : confirmedSiblings.length >= 2 ? (
                          <div className="flex flex-col items-end gap-1">
                            <button
                              type="button"
                              onClick={() => {
                                setModalError("")
                                setActionModal({
                                  type: "batch_complete",
                                  cand: c,
                                  batchItems: confirmedSiblings,
                                })
                              }}
                              className="rounded-full bg-[#12793a] px-3 py-1 text-xs font-bold text-white hover:bg-[#0e6330] shadow-sm transition-all whitespace-nowrap cursor-pointer flex items-center gap-1"
                              title={`Xác nhận hoàn thành đồng loạt cả ${confirmedSiblings.length} ca đã chốt của ứng viên này`}
                            >
                              <span>✓</span> Hoàn thành cả {confirmedSiblings.length} ca
                            </button>
                            <a
                              href={detailHref}
                              className="text-[11px] font-semibold text-ink-soft hover:text-brand transition-colors"
                            >
                              Xem hồ sơ →
                            </a>
                          </div>
                        ) : normStatus === "Confirmed" ? (
                          <div className="flex flex-col items-end gap-1">
                            <button
                              type="button"
                              onClick={() => {
                                setModalError("")
                                setActionModal({ type: "complete", cand: c })
                              }}
                              className="rounded-full bg-[#12793a] px-3 py-1 text-xs font-bold text-white hover:bg-[#0e6330] shadow-sm transition-all whitespace-nowrap cursor-pointer flex items-center gap-1"
                              title="Bấm để xác nhận hoàn thành ngay tại đây"
                            >
                              <span>✓</span>{" "}
                              {candJobType === JobType.ProjectDeadline
                                ? "Nghiệm thu xong"
                                : candJobType === JobType.RecurringParttime
                                ? "Hoàn thành"
                                : "Hoàn thành ca"}
                            </button>
                            <a
                              href={detailHref}
                              className="text-[11px] font-semibold text-ink-soft hover:text-brand transition-colors"
                            >
                              Xem hồ sơ →
                            </a>
                          </div>
                        ) : normStatus === "Completed" ? (
                          <div className="flex flex-col items-end gap-1">
                            {c.hasReview ? (
                              <span
                                className="inline-flex items-center gap-1 rounded-full bg-lilac/30 border border-lilac px-2.5 py-0.5 text-xs font-semibold text-[#5b34c9]"
                                title="Hồ sơ này đã được bạn gửi đánh giá"
                              >
                                <span>✓</span> Đã đánh giá
                              </span>
                            ) : (
                              <button
                                type="button"
                                onClick={() => {
                                  setModalError("")
                                  setRating(5)
                                  setReviewComment("")
                                  setActionModal({ type: "review", cand: c })
                                }}
                                className="rounded-full bg-[#5b34c9] px-3 py-1 text-xs font-bold text-white hover:bg-[#4828a1] shadow-sm transition-all whitespace-nowrap cursor-pointer flex items-center gap-1"
                                title="Bấm để chấm sao và gửi nhận xét đánh giá trực tiếp"
                              >
                                <span>★</span> Đánh giá & nhận xét
                              </button>
                            )}
                            <a
                              href={detailHref}
                              className="text-[11px] font-semibold text-ink-soft hover:text-brand transition-colors"
                            >
                              Xem hồ sơ →
                            </a>
                          </div>
                        ) : (
                          <a
                            href={detailHref}
                            className="rounded-full border border-rule bg-snow px-3.5 py-1 text-xs font-bold text-navy hover:border-brand hover:bg-sky hover:text-brand transition-colors whitespace-nowrap"
                          >
                            Xem hồ sơ →
                          </a>
                        )}
                      </div>
                    </div>
                  </Card>
                </li>
              )
            })}
          </ul>

          {/* Phân trang */}
          <div className="flex flex-wrap items-center justify-between gap-3 pt-2 text-sm text-ink-soft">
            <span>
              Hiển thị <b>{candidates.length}</b> / <b>{totalCount}</b> ứng viên
            </span>

            <div className="flex items-center gap-2">
              <Button
                variant="ghost"
                disabled={page <= 1}
                onClick={() => setPage((p) => Math.max(1, p - 1))}
                className="!py-1.5 !px-3.5 text-xs"
              >
                Trang trước
              </Button>
              <span className="font-bold text-navy text-xs px-2">
                {page} / {totalPages || 1}
              </span>
              <Button
                variant="ghost"
                disabled={page >= totalPages}
                onClick={() => setPage((p) => p + 1)}
                className="!py-1.5 !px-3.5 text-xs"
              >
                Trang sau
              </Button>
            </div>
          </div>
        </div>
      ) : (
        <Empty
          title="Chưa có ứng viên nào"
          text="Không có hồ sơ nào phù hợp với bộ lọc hiện tại."
          href="#/r/jobs"
          cta="Quay lại danh sách tin tuyển dụng"
        />
      )}
      {/* MODAL HÀNH ĐỘNG NHANH: DUYỆT TRỌN GÓI NHIỀU CA, HOÀN THÀNH CA & ĐÁNH GIÁ */}
      {actionModal && (
        <Modal
          title={
            actionModal.type === "batch_offer"
              ? `Mời nhận việc trọn gói (${actionModal.batchItems?.length ?? 0} ca)`
              : actionModal.type === "batch_complete"
              ? `Xác nhận hoàn thành trọn gói (${actionModal.batchItems?.length ?? 0} ca)`
              : actionModal.type === "complete"
              ? "Xác nhận hoàn thành ca làm việc"
              : "Đánh giá & Phản hồi ứng viên"
          }
          onClose={() => {
            if (!modalSubmitting) {
              setActionModal(null)
              setModalError("")
            }
          }}
        >
          <div className="space-y-4">
            <div className="flex items-center gap-3 rounded-2xl bg-snow p-3 border border-rule">
              {actionModal.cand.avatarUrl ? (
                <img
                  src={actionModal.cand.avatarUrl}
                  alt={actionModal.cand.fullName}
                  className="size-11 rounded-xl object-cover border border-rule"
                />
              ) : (
                <span className="grid size-11 place-items-center rounded-xl bg-sun font-display text-sm font-bold text-navy">
                  {initials(actionModal.cand.fullName)}
                </span>
              )}
              <div className="min-w-0 flex-1">
                <p className="font-display font-bold text-navy text-sm">
                  {actionModal.cand.fullName}
                </p>
              </div>
            </div>

            {modalError && (
              <div className="rounded-xl bg-danger/10 p-3 text-xs font-semibold text-danger">
                ⚠️ {modalError}
              </div>
            )}

            {actionModal.type === "batch_offer" ? (
              <div className="space-y-3">
                <p className="text-sm text-navy leading-relaxed">
                  Gửi lời mời nhận việc đồng loạt cho <b>{actionModal.batchItems?.length ?? 0} ca làm việc</b> đang chờ duyệt của ứng viên <b>{actionModal.cand.fullName}</b>:
                </p>
                <div className="max-h-40 overflow-y-auto space-y-1.5 rounded-xl border border-rule bg-snow p-3 text-xs">
                  {(actionModal.batchItems || []).map((item, idx) => (
                    <div key={item.applicationId} className="flex items-center justify-between">
                      <span className="font-semibold text-navy">
                        Ca {idx + 1}:{" "}
                        {item.workDate
                          ? new Date(item.workDate).toLocaleDateString("vi-VN", {
                              weekday: "short",
                              day: "2-digit",
                              month: "2-digit",
                              year: "numeric",
                            })
                          : "—"}
                      </span>
                      <span className="font-mono text-ink-soft">
                        {formatShiftTimeRange(item.startTime || "", item.endTime || "")}
                      </span>
                    </div>
                  ))}
                </div>
                <div className="flex items-center justify-end gap-2 pt-2">
                  <Button
                    type="button"
                    variant="ghost"
                    disabled={modalSubmitting}
                    onClick={() => setActionModal(null)}
                  >
                    Hủy
                  </Button>
                  <Button
                    type="button"
                    variant="primary"
                    disabled={modalSubmitting}
                    onClick={() => void handleModalBatchOffer()}
                  >
                    {modalSubmitting
                      ? "Đang gửi lời mời..."
                      : `✨ Gửi lời mời cả ${actionModal.batchItems?.length ?? 0} ca`}
                  </Button>
                </div>
              </div>
            ) : actionModal.type === "batch_complete" ? (
              <div className="space-y-3">
                <p className="text-sm text-navy leading-relaxed">
                  Xác nhận ứng viên <b>{actionModal.cand.fullName}</b> đã hoàn thành cả{" "}
                  <b>{actionModal.batchItems?.length ?? 0} ca làm việc</b> sau đây:
                </p>
                <div className="max-h-40 overflow-y-auto space-y-1.5 rounded-xl border border-rule bg-snow p-3 text-xs">
                  {(actionModal.batchItems || []).map((item, idx) => (
                    <div key={item.applicationId} className="flex items-center justify-between">
                      <span className="font-semibold text-navy">
                        Ca {idx + 1}:{" "}
                        {item.workDate
                          ? new Date(item.workDate).toLocaleDateString("vi-VN", {
                              weekday: "short",
                              day: "2-digit",
                              month: "2-digit",
                              year: "numeric",
                            })
                          : "—"}
                      </span>
                      <span className="font-mono text-ink-soft">
                        {formatShiftTimeRange(item.startTime || "", item.endTime || "")}
                      </span>
                    </div>
                  ))}
                </div>
                <div className="flex items-center justify-end gap-2 pt-2">
                  <Button
                    type="button"
                    variant="ghost"
                    disabled={modalSubmitting}
                    onClick={() => setActionModal(null)}
                  >
                    Hủy
                  </Button>
                  <Button
                    type="button"
                    variant="primary"
                    disabled={modalSubmitting}
                    onClick={() => void handleModalBatchComplete()}
                    className="!bg-[#12793a] hover:!bg-[#0e6330]"
                  >
                    {modalSubmitting
                      ? "Đang xác nhận..."
                      : `✓ Hoàn thành cả ${actionModal.batchItems?.length ?? 0} ca`}
                  </Button>
                </div>
              </div>
            ) : actionModal.type === "complete" ? (
              <div className="space-y-3">
                <p className="text-sm text-navy leading-relaxed">
                  Bạn có chắc chắn muốn xác nhận ứng viên <b>{actionModal.cand.fullName}</b> đã hoàn
                  thành ca làm việc theo đúng thỏa thuận?
                </p>
                <div className="rounded-xl bg-mint/20 border border-[#12793a]/30 p-3 text-xs text-[#12793a]">
                  💡 Sau khi xác nhận hoàn thành, bạn có thể ngay lập tức chấm điểm sao và gửi nhận xét
                  đánh giá uy tín cho sinh viên này.
                </div>
                <div className="flex items-center justify-end gap-2 pt-2">
                  <Button
                    type="button"
                    variant="ghost"
                    disabled={modalSubmitting}
                    onClick={() => setActionModal(null)}
                  >
                    Hủy
                  </Button>
                  <Button
                    type="button"
                    variant="primary"
                    disabled={modalSubmitting}
                    onClick={() => void handleModalComplete()}
                    className="!bg-[#12793a] hover:!bg-[#0e6330]"
                  >
                    {modalSubmitting ? "Đang xác nhận..." : "✓ Xác nhận hoàn thành"}
                  </Button>
                </div>
              </div>
            ) : (
              <div className="space-y-4">
                <div>
                  <label className="block text-xs font-bold uppercase tracking-wider text-ink-soft mb-2">
                    Chất lượng làm việc (1 – 5 sao)
                  </label>
                  <div className="flex flex-col items-center justify-center gap-2 py-4 rounded-2xl bg-snow border border-rule">
                    <Stars value={rating} onChange={setRating} size="xl" />
                    <span className="text-base font-bold text-[#b88700]">
                      {rating}/5 sao
                    </span>
                  </div>
                </div>

                <div>
                  <label className="block text-xs font-bold uppercase tracking-wider text-ink-soft mb-1.5">
                    Nhận xét & Góp ý (Tùy chọn)
                  </label>
                  <textarea
                    rows={4}
                    value={reviewComment}
                    onChange={(e) => setReviewComment(e.target.value)}
                    placeholder="Nhập nhận xét về thái độ và chất lượng công việc..."
                    className={areaCls}
                    maxLength={1000}
                  />
                </div>

                <div className="flex items-center justify-end gap-2 pt-2">
                  <Button
                    type="button"
                    variant="ghost"
                    disabled={modalSubmitting}
                    onClick={() => setActionModal(null)}
                  >
                    Đóng
                  </Button>
                  <Button
                    type="button"
                    variant="primary"
                    disabled={modalSubmitting}
                    onClick={() => void handleModalReview()}
                    className="!bg-[#5b34c9] hover:!bg-[#4828a1]"
                  >
                    {modalSubmitting ? "Đang gửi..." : "Gửi đánh giá"}
                  </Button>
                </div>
              </div>
            )}
          </div>
        </Modal>
      )}
    </RecruiterShell>
  )
}
