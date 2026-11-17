import { useEffect, useMemo, useState } from "react"
import { Pill, RecruiterShell } from "../../components/recruiter"
import { ReviewCandidateModal } from "../../components/ReviewCandidateModal"
import { Card, Modal, areaCls, initials } from "../../components/seeker"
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
import { formatShiftTimeRange, getShiftIntervalMs, toShortTime } from "../../utils/shiftTimeHelper"
import { useAutoDismiss } from "../../utils/recruiterHelpers"

function canCompleteCandidateShift(item: JobCandidateItemDto, jobType: JobType): boolean {
  if (jobType === JobType.ProjectDeadline) return true
  if (item.workDate && item.startTime && item.endTime) {
    const interval = getShiftIntervalMs(item.workDate, item.startTime, item.endTime)
    if (interval) return Date.now() >= interval.endMs
  }
  return true
}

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
  const initialStatus = queryParams.get("status") || "ALL"

  const [jobs, setJobs] = useState<RecruiterJobSummaryDto[]>([])
  const [selectedJobId, setSelectedJobId] = useState<number>(initialJobId)
  const [selectedJobType, setSelectedJobType] = useState<JobType>(JobType.SpecificShift)
  const [shifts, setShifts] = useState<RecruiterJobShiftDetailDto[]>([])
  const [recurringShifts, setRecurringShifts] = useState<JobRecurringShiftDto[]>([])
  const [jobCriteria, setJobCriteria] = useState<JobCandidateCriterionDetailDto[]>([])
  const [selectedShiftId, setSelectedShiftId] = useState<number>(initialShiftId)
  const [selectedRecurringShiftId, setSelectedRecurringShiftId] = useState<number>(initialRecurringShiftId)

  // Filters
  const [statusFilter, setStatusFilter] = useState<string>(initialStatus)
  const [jobTypeFilter, setJobTypeFilter] = useState<"ALL" | JobType>("ALL")
  const [sortBy, setSortBy] = useState<"NEWEST" | "OLDEST" | "AI_SCORE_DESC" | "RATING_DESC" | "COMPLETED_DESC">("NEWEST")
  const [keyword, setKeyword] = useState<string>("")
  const [debouncedKeyword, setDebouncedKeyword] = useState<string>("")
  const [selectedCriterionIds, setSelectedCriterionIds] = useState<number[]>([])
  const [matchMode, setMatchMode] = useState<"AND" | "OR">("AND")
  const [onlyRequiredMatched, setOnlyRequiredMatched] = useState<boolean>(false)

  const [page, setPage] = useState<number>(1)
  const [pageSize] = useState<number>(10)

  const [loadingJobs, setLoadingJobs] = useState<boolean>(true)
  const [loadingCandidates, setLoadingCandidates] = useState<boolean>(false)
  const [allMatchedCandidates, setAllMatchedCandidates] = useState<JobCandidateItemDto[]>([])
  const [showAdvancedFilters, setShowAdvancedFilters] = useState<boolean>(false)
  const [errorMsg, setErrorMsg] = useState<string>("")
  const [batchSuccessMsg, setBatchSuccessMsg] = useState<string>("")

  useAutoDismiss(batchSuccessMsg, () => setBatchSuccessMsg(""))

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

  // Bổ sung các nhóm ca từ danh sách ứng viên đã tải để dropdown không bị mất lựa chọn khi lọc từng ca
  useEffect(() => {
    if (!selectedJobId || allMatchedCandidates.length === 0) return
    setRecurringShifts((prev) => {
      const seen = new Set(prev.map((r) => r.id))
      const additions: JobRecurringShiftDto[] = []
      for (const item of allMatchedCandidates) {
        if (
          (item.jobId || selectedJobId) === selectedJobId &&
          item.jobRecurringShiftId &&
          !seen.has(item.jobRecurringShiftId)
        ) {
          seen.add(item.jobRecurringShiftId)
          additions.push({
            id: item.jobRecurringShiftId,
            jobId: selectedJobId,
            shiftName: item.recurringShiftName || `Nhóm ca #${item.jobRecurringShiftId}`,
            daysOfWeek: item.recurringDaysOfWeek || "",
            startTime: item.startTime || "",
            endTime: item.endTime || "",
            startDate: item.workDate || "",
            endDate: item.workDate || "",
            vacancies: item.shiftVacancies || 0,
            confirmedCount: item.shiftConfirmedCount || 0,
            activeOfferedCount: 0,
            availableVacancies: Math.max(0, (item.shiftVacancies || 0) - (item.shiftConfirmedCount || 0)),
          })
        }
      }
      return additions.length > 0 ? [...prev, ...additions] : prev
    })
  }, [selectedJobId, allMatchedCandidates])

  useEffect(() => {
    const next = keyword.trim()
    if (next === debouncedKeyword) return
    const timer = setTimeout(() => {
      setPage(1)
      setDebouncedKeyword(next)
    }, 350)
    return () => clearTimeout(timer)
  }, [keyword, debouncedKeyword])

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
          keyword: debouncedKeyword || undefined,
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
          return
        }

        const results = await Promise.all(
          jobsWithApps.map((j) =>
            recruitersApi
              .getJobCandidates(j.id, {
                status: statusFilter !== "ALL" ? statusFilter : undefined,
                keyword: debouncedKeyword || undefined,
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
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
      setAllMatchedCandidates([])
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
    debouncedKeyword,
    selectedCriterionIds,
    matchMode,
    onlyRequiredMatched,
  ])

  const handleSearch = (e: React.FormEvent) => {
    e.preventDefault()
    setPage(1)
    setDebouncedKeyword(keyword.trim())
  }

  const resetAllFilters = () => {
    setSelectedJobId(0)
    setSelectedShiftId(0)
    setSelectedRecurringShiftId(0)
    setStatusFilter("ALL")
    setJobTypeFilter("ALL")
    setSortBy("NEWEST")
    setKeyword("")
    setDebouncedKeyword("")
    setSelectedCriterionIds([])
    setOnlyRequiredMatched(false)
    setPage(1)
  }

  const filteredCandidates = useMemo(() => {
    const seen = new Set<string>()
    let list = allMatchedCandidates.filter((item) => {
      const key = `${item.jobId || selectedJobId}_${item.jobSeekerId}`
      if (seen.has(key)) return false
      seen.add(key)
      return true
    })

    if (selectedJobId === 0 && jobTypeFilter !== "ALL") {
      list = list.filter((c) => {
        const job = jobs.find((j) => j.id === (c.jobId || selectedJobId))
        return normalizeJobType(c.jobType ?? job?.jobType) === jobTypeFilter
      })
    }

    const q = debouncedKeyword.trim().toLowerCase()
    if (q) {
      list = list.filter((c) => {
        const jobTitle = jobs.find((j) => j.id === (c.jobId || selectedJobId))?.title || ""
        const skillsText = (c.skills || []).join(" ")
        return (
          (c.fullName || "").toLowerCase().includes(q) ||
          skillsText.toLowerCase().includes(q) ||
          jobTitle.toLowerCase().includes(q)
        )
      })
    }

    const getAiRatio = (c: JobCandidateItemDto) =>
      c.totalCriteriaCount > 0 ? c.matchedCriteriaCount / c.totalCriteriaCount : -1

    list = [...list].sort((a, b) => {
      if (sortBy === "AI_SCORE_DESC") {
        const diff = getAiRatio(b) - getAiRatio(a)
        if (diff !== 0) return diff
        return (b.matchedCriteriaCount ?? 0) - (a.matchedCriteriaCount ?? 0)
      }
      if (sortBy === "RATING_DESC") {
        return (b.averageRating ?? -1) - (a.averageRating ?? -1)
      }
      if (sortBy === "COMPLETED_DESC") {
        return (b.completedShiftsCount ?? 0) - (a.completedShiftsCount ?? 0)
      }
      if (sortBy === "OLDEST") {
        return (Date.parse(a.appliedAtUtc || "") || 0) - (Date.parse(b.appliedAtUtc || "") || 0)
      }
      return (Date.parse(b.appliedAtUtc || "") || 0) - (Date.parse(a.appliedAtUtc || "") || 0)
    })

    return list
  }, [allMatchedCandidates, jobs, selectedJobId, jobTypeFilter, debouncedKeyword, sortBy])

  const computedTotalCount = filteredCandidates.length
  const computedTotalPages = Math.max(1, Math.ceil(computedTotalCount / pageSize))
  const safePage = Math.min(page, computedTotalPages)
  const displayedCandidates = useMemo(
    () => filteredCandidates.slice((safePage - 1) * pageSize, safePage * pageSize),
    [filteredCandidates, safePage, pageSize]
  )

  const activeFilterChips = useMemo(() => {
    const chips: { key: string; label: string; onRemove: () => void }[] = []
    if (selectedJobId > 0) {
      const jobTitle = jobs.find((j) => j.id === selectedJobId)?.title || `Tin #${selectedJobId}`
      chips.push({
        key: "job",
        label: `Tin: ${jobTitle}`,
        onRemove: () => {
          setSelectedJobId(0)
          setSelectedShiftId(0)
          setSelectedRecurringShiftId(0)
          setPage(1)
        },
      })
    }
    if (selectedShiftId > 0 || selectedRecurringShiftId > 0) {
      chips.push({
        key: "shift",
        label: "Đang lọc theo ca cụ thể",
        onRemove: () => {
          setSelectedShiftId(0)
          setSelectedRecurringShiftId(0)
          setPage(1)
        },
      })
    }
    if (statusFilter !== "ALL") {
      const allStatuses = [...PRIMARY_STATUS_TABS, ...SECONDARY_STATUS_OPTIONS]
      const label = allStatuses.find(([k]) => k === statusFilter)?.[1] ?? statusFilter
      chips.push({
        key: "status",
        label: `Trạng thái: ${label}`,
        onRemove: () => { setStatusFilter("ALL"); setPage(1) },
      })
    }
    if (selectedJobId === 0 && jobTypeFilter !== "ALL") {
      const jtLabels: Record<string, string> = {
        [JobType.SpecificShift]: "Loại hình: Theo ca cụ thể",
        [JobType.RecurringParttime]: "Loại hình: Part-time định kỳ",
        [JobType.ProjectDeadline]: "Loại hình: Dự án / Freelance",
      }
      chips.push({
        key: "jobType",
        label: jtLabels[jobTypeFilter] ?? `Loại hình: ${jobTypeFilter}`,
        onRemove: () => { setJobTypeFilter("ALL"); setPage(1) },
      })
    }
    if (sortBy !== "NEWEST") {
      const sortLabels: Record<string, string> = {
        AI_SCORE_DESC: "Sắp xếp: Điểm AI cao → thấp",
        RATING_DESC: "Sắp xếp: Đánh giá sao cao → thấp",
        COMPLETED_DESC: "Sắp xếp: Số ca hoàn thành nhiều → ít",
      }
      chips.push({
        key: "sort",
        label: sortLabels[sortBy] ?? sortBy,
        onRemove: () => setSortBy("NEWEST"),
      })
    }
    if (debouncedKeyword) {
      chips.push({
        key: "keyword",
        label: `Từ khóa: "${debouncedKeyword}"`,
        onRemove: () => { setKeyword(""); setDebouncedKeyword(""); setPage(1) },
      })
    }
    return chips
  }, [selectedJobId, jobs, selectedShiftId, selectedRecurringShiftId, statusFilter, jobTypeFilter, sortBy, debouncedKeyword])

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
      const failedResults = results.filter((r): r is PromiseRejectedResult => r.status === "rejected")

      if (okCount === 0 && failedResults.length > 0) {
        setModalError(getErrorMessage(failedResults[0].reason))
        return
      }

      setActionModal(null)
      setBatchSuccessMsg(
        `✓ Đã gửi lời mời nhận việc đồng loạt cho ${okCount}/${targets.length} ca của ứng viên ${actionModal.cand.fullName}.`
      )
      if (failedResults.length > 0) {
        const reasons = Array.from(new Set(failedResults.map((r) => getErrorMessage(r.reason))))
        setErrorMsg(`Có ${failedResults.length} ca gửi lời mời thất bại: ${reasons.join(" | ")}`)
      }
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
      const failedResults = results.filter((r): r is PromiseRejectedResult => r.status === "rejected")

      if (okCount === 0 && failedResults.length > 0) {
        setModalError(getErrorMessage(failedResults[0].reason))
        return
      }

      setBatchSuccessMsg(
        `✓ Đã xác nhận hoàn thành đồng loạt ${okCount}/${targets.length} ca của ứng viên ${actionModal.cand.fullName}.`
      )
      if (failedResults.length > 0) {
        const reasons = Array.from(new Set(failedResults.map((r) => getErrorMessage(r.reason))))
        setErrorMsg(`Có ${failedResults.length} ca xác nhận hoàn thành thất bại: ${reasons.join(" | ")}`)
      }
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
      setBatchSuccessMsg(`✓ Đã gửi đánh giá cho ứng viên ${actionModal.cand.fullName}.`)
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
        {/* Hàng 1: Chọn tin tuyển dụng, Chọn ca làm (khi cần) & Tìm kiếm */}
        {(() => {
          const showShiftSelect =
            selectedJobId > 0 && selectedJobType !== JobType.ProjectDeadline
          return (
            <div
              className={`grid gap-2.5 sm:grid-cols-2 ${
                showShiftSelect
                  ? "lg:grid-cols-[1.2fr_1fr_1fr]"
                  : "lg:grid-cols-[1.35fr_1fr]"
              }`}
            >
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

              {showShiftSelect && (
                <div>
                  {selectedJobType === JobType.RecurringParttime ? (
                    <select
                      value={selectedRecurringShiftId}
                      onChange={(e) => {
                        setSelectedRecurringShiftId(Number(e.target.value))
                        setPage(1)
                      }}
                      className="w-full h-9 rounded-xl border border-rule bg-snow px-3 text-xs font-semibold text-navy outline-none focus:border-brand focus:bg-white transition-colors"
                      title="Lọc theo nhóm ca cố định"
                    >
                      <option value={0}>
                        {recurringShifts.length > 0
                          ? `Tất cả nhóm ca (${recurringShifts.length} nhóm)`
                          : "Tất cả nhóm ca"}
                      </option>
                      {recurringShifts.map((rs) => (
                        <option key={rs.id} value={rs.id}>
                          {rs.shiftName} ({formatDaysOfWeekVi(rs.daysOfWeek)} · {toShortTime(rs.startTime)}–{toShortTime(rs.endTime)}) · Chốt {rs.confirmedCount}/{rs.vacancies}
                        </option>
                      ))}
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
                      <option value={0}>
                        {shifts.length > 0
                          ? `Tất cả ca làm việc (${shifts.length} ca)`
                          : "Tất cả ca làm việc"}
                      </option>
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
              )}

              <form onSubmit={handleSearch} className={showShiftSelect ? "" : "sm:col-span-1"}>
                <div className="relative">
                  <span className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-ink-soft">
                    <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round">
                      <circle cx="11" cy="11" r="6" />
                      <path d="m16 16 4 4" />
                    </svg>
                  </span>
                  <input
                    type="text"
                    placeholder="Tìm theo tên ứng viên..."
                    value={keyword}
                    onChange={(e) => setKeyword(e.target.value)}
                    className="w-full h-9 rounded-xl border border-rule bg-snow pl-9 pr-8 text-xs text-navy outline-none focus:border-brand focus:bg-white transition-colors"
                  />
                  {keyword && (
                    <button
                      type="button"
                      onClick={() => {
                        setKeyword("")
                        setDebouncedKeyword("")
                        setPage(1)
                      }}
                      title="Xóa từ khóa"
                      aria-label="Xóa từ khóa"
                      className="absolute right-2.5 top-1/2 -translate-y-1/2 flex size-4 items-center justify-center rounded-full bg-white text-ink-soft hover:bg-rule hover:text-ink text-[10px] font-bold cursor-pointer"
                    >
                      ×
                    </button>
                  )}
                </div>
              </form>
            </div>
          )
        })()}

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
                  className={`inline-flex items-center gap-1.5 rounded-full px-3.5 py-1.5 text-xs font-semibold transition-colors cursor-pointer ${
                    statusFilter === k
                      ? "bg-navy text-white shadow-xs"
                      : "bg-snow text-ink-soft hover:bg-mist hover:text-navy"
                  }`}
                >
                  <span>{label}</span>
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
            {(() => {
              const advCount =
                (selectedJobId === 0 && jobTypeFilter !== "ALL" ? 1 : 0) +
                (sortBy !== "NEWEST" ? 1 : 0) +
                selectedCriterionIds.length +
                (onlyRequiredMatched ? 1 : 0)
              return (
                <button
                  type="button"
                  onClick={() => setShowAdvancedFilters((v) => !v)}
                  className={`inline-flex h-8 items-center gap-1.5 rounded-xl border px-3 text-xs font-semibold transition-colors cursor-pointer ${
                    showAdvancedFilters || advCount > 0
                      ? "border-brand bg-sky/40 text-brand"
                      : "border-rule bg-white text-ink-soft hover:border-brand hover:text-navy"
                  }`}
                >
                  <svg viewBox="0 0 24 24" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
                    <polygon points="22 3 2 3 10 12.46 10 19 14 21 14 12.46 22 3" />
                  </svg>
                  <span>{showAdvancedFilters ? "Thu gọn bộ lọc" : `Bộ lọc nâng cao${advCount > 0 ? ` (${advCount})` : ""}`}</span>
                </button>
              )
            })()}
          </div>
        </div>

        {(showAdvancedFilters || selectedCriterionIds.length > 0 || onlyRequiredMatched) && (
          <div className="space-y-2.5 border-t border-rule/70 pt-2.5">
            <div className="flex flex-wrap items-center gap-2">
              {selectedJobId === 0 && (
                <select
                  value={jobTypeFilter}
                  onChange={(e) => {
                    setJobTypeFilter(e.target.value as "ALL" | JobType)
                    setPage(1)
                  }}
                  aria-label="Lọc theo loại hình công việc"
                  className="h-9 rounded-xl border border-rule bg-snow px-3 text-xs font-semibold text-navy outline-none focus:border-brand focus:bg-white transition-colors cursor-pointer"
                >
                  <option value="ALL">Loại hình: Tất cả</option>
                  <option value={JobType.SpecificShift}>Theo ca cụ thể</option>
                  <option value={JobType.RecurringParttime}>Part-time định kỳ</option>
                  <option value={JobType.ProjectDeadline}>Dự án / Freelance</option>
                </select>
              )}

              <select
                value={sortBy}
                onChange={(e) => {
                  setSortBy(e.target.value as "NEWEST" | "OLDEST" | "AI_SCORE_DESC" | "RATING_DESC" | "COMPLETED_DESC")
                  setPage(1)
                }}
                aria-label="Sắp xếp ứng viên"
                className="h-9 rounded-xl border border-rule bg-snow px-3 text-xs font-semibold text-navy outline-none focus:border-brand focus:bg-white transition-colors cursor-pointer"
              >
                <option value="NEWEST">Sắp xếp: Nộp mới nhất</option>
                <option value="OLDEST">Nộp sớm nhất (duyệt trước)</option>
                <option value="AI_SCORE_DESC">Điểm AI cao → thấp</option>
                <option value="RATING_DESC">Đánh giá sao cao → thấp</option>
                <option value="COMPLETED_DESC">Số ca hoàn thành nhiều → ít</option>
              </select>
            </div>

            {jobCriteria.length > 0 && (
              <div className="flex flex-wrap items-center justify-between gap-y-2 gap-x-3 rounded-xl border border-rule bg-snow/60 px-3 py-2 text-xs">
                <div className="flex flex-wrap items-center gap-1.5">
                  <span className="font-bold text-navy mr-1">Tiêu chí AI:</span>
                  {jobCriteria.map((crit) => {
                    const active = selectedCriterionIds.includes(crit.id)
                    return (
                      <button
                        key={crit.id}
                        type="button"
                        onClick={() => toggleCriterionFilter(crit.id)}
                        className={`inline-flex items-center gap-1 rounded-full px-2.5 py-0.5 text-xs font-semibold transition cursor-pointer ${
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

                  {(selectedCriterionIds.length > 0 || onlyRequiredMatched) && (
                    <button
                      type="button"
                      onClick={resetAiFilters}
                      className="ml-1 text-[11px] font-semibold text-danger hover:underline cursor-pointer"
                    >
                      ✕ Xóa lọc AI
                    </button>
                  )}
                </div>

                <div className="flex flex-wrap items-center gap-3">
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
        )}

        {activeFilterChips.length > 0 && (
          <div className="pt-2.5 border-t border-rule/70 flex flex-wrap items-center gap-2">
            <span className="text-[11px] font-semibold text-ink-soft">Đang lọc:</span>
            {activeFilterChips.map((chip) => (
              <span
                key={chip.key}
                className="inline-flex items-center gap-1.5 rounded-full bg-sky/35 border border-sky/60 px-2.5 py-1 text-[11px] font-semibold text-navy"
              >
                <span>{chip.label}</span>
                <button
                  type="button"
                  onClick={chip.onRemove}
                  aria-label={`Gỡ bộ lọc ${chip.label}`}
                  className="flex size-3.5 items-center justify-center rounded-full hover:bg-navy/10 text-[10px] font-bold"
                >
                  ×
                </button>
              </span>
            ))}
            <button
              type="button"
              onClick={resetAllFilters}
              className="ml-auto text-[11px] font-bold text-brand hover:underline"
            >
              Đặt lại bộ lọc
            </button>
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
        <div className="mb-4 flex items-center justify-between gap-3 rounded-2xl border border-danger/30 bg-danger/10 p-3.5 text-sm font-semibold text-danger">
          <span>⚠️ {errorMsg}</span>
          <button
            type="button"
            onClick={() => setErrorMsg("")}
            className="shrink-0 text-xs font-bold text-danger/70 hover:text-danger cursor-pointer"
          >
            ✕
          </button>
        </div>
      )}

      {/* DANH SÁCH ỨNG VIÊN — BỐ CỤC GỌN GÀNG, MẬT ĐỘ CAO */}
      {loadingCandidates || loadingJobs ? (
        <div className="space-y-2.5">
          {[1, 2, 3].map((idx) => (
            <div
              key={idx}
              className="rounded-3xl border border-rule bg-white p-4 shadow-sm animate-pulse space-y-2.5"
            >
              <div className="flex items-center justify-between gap-4">
                <div className="flex items-center gap-3">
                  <div className="size-10 rounded-full bg-snow" />
                  <div className="space-y-1.5">
                    <div className="h-4 w-36 rounded bg-snow" />
                    <div className="h-3 w-48 rounded bg-snow" />
                  </div>
                </div>
                <div className="h-6 w-24 rounded-full bg-snow" />
              </div>
            </div>
          ))}
        </div>
      ) : displayedCandidates.length > 0 ? (
        <div className="space-y-3">
          <ul className="space-y-2.5">
            {displayedCandidates.map((c, idx) => {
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
                <li
                  key={c.applicationId}
                  className="animate-in fade-in slide-in-from-bottom-1 duration-300"
                  style={{ animationDelay: `${Math.min(idx * 40, 320)}ms` }}
                >
                  <Card className="group !p-4 sm:!p-5 transition-all duration-200 hover:-translate-y-0.5 hover:border-brand/40 hover:shadow-md">
                    <div className="grid gap-4 lg:grid-cols-[1.2fr_270px_210px] items-center">
                      {/* CỘT 1: Hồ sơ ứng viên & Uy tín */}
                      <div className="flex items-center gap-4 min-w-0">
                        {c.avatarUrl ? (
                          <img
                            src={c.avatarUrl}
                            alt={c.fullName}
                            className="size-16 sm:size-[72px] shrink-0 rounded-2xl object-cover border border-rule shadow-2xs"
                          />
                        ) : (
                          <span className="grid size-16 sm:size-[72px] shrink-0 place-items-center rounded-2xl bg-sun font-display text-lg font-bold text-navy shadow-2xs">
                            {initials(c.fullName)}
                          </span>
                        )}

                        <div className="min-w-0 flex-1 space-y-1.5">
                          <div className="flex flex-wrap items-center gap-2">
                            <a
                              href={detailHref}
                              className="font-display text-base font-bold text-navy group-hover:text-brand transition-colors"
                            >
                              {c.fullName}
                            </a>
                            {c.hasCvSnapshot && (
                              <span className="rounded-md bg-sky/70 px-2 py-0.5 text-xs font-semibold text-brand">
                                Có CV
                              </span>
                            )}
                          </div>

                          {candidateJobTitle && (
                            <p
                              className="flex items-center gap-1.5 text-[13px] font-semibold text-navy/85 truncate"
                              title={candidateJobTitle}
                            >
                              <svg viewBox="0 0 24 24" className="size-3.5 shrink-0 text-brand" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
                                <rect x="2" y="7" width="20" height="14" rx="2" />
                                <path d="M16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16" />
                              </svg>
                              <span className="truncate">{candidateJobTitle}</span>
                            </p>
                          )}

                          <p className="text-xs text-ink-soft truncate">
                            {isContactUnlocked ? (
                              <span className="font-medium text-navy">{c.phoneNumber || c.email || "Chưa có liên hệ"}</span>
                            ) : (
                              <span className="inline-flex items-center gap-1.5 text-ink-soft">
                                <svg viewBox="0 0 24 24" className="size-3.5 shrink-0 text-ink-soft" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
                                  <rect x="3" y="11" width="18" height="11" rx="2" />
                                  <path d="M7 11V7a5 5 0 0 1 10 0v4" />
                                </svg>
                                <span>
                                  {candJobType === JobType.SpecificShift
                                    ? "Liên hệ mở sau khi chốt ca"
                                    : "Liên hệ mở sau khi tuyển"}
                                </span>
                              </span>
                            )}
                          </p>

                          <div className="flex flex-wrap items-center gap-2 text-xs text-ink-soft">
                            <span className="font-semibold text-[#b88700]">
                              ★ {c.averageRating ? c.averageRating.toFixed(1) : "—"}
                            </span>
                            <span>·</span>
                            <span className="font-medium text-navy">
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

                      {/* CỘT 2: Ca làm việc & Thanh độ khớp AI trực quan */}
                      <div className="space-y-2.5 border-t border-rule pt-3 lg:border-t-0 lg:border-l lg:pl-5 lg:pt-0">
                        {siblingApps.length > 1 ? (
                          <div className="space-y-1.5">
                            <div className="flex items-center justify-between text-[13px]">
                              <span className="font-bold text-navy">
                                Đã nộp {siblingApps.length} ca
                              </span>
                              {pendingSiblings.length > 0 && (
                                <span className="rounded-md bg-butter/70 px-2 py-0.5 text-[11px] font-bold text-[#8a6a00]">
                                  {pendingSiblings.length} chờ duyệt
                                </span>
                              )}
                            </div>

                            <div className="flex flex-wrap items-center gap-1">
                              {siblingApps.slice(0, 3).map((appItem) => {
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
                                    className={`inline-flex items-center rounded-md border px-2 py-0.5 text-xs font-semibold hover:opacity-80 transition ${badgeCls}`}
                                    title={`Ca ${dateFormatted} (${formatShiftTimeRange(appItem.startTime || "", appItem.endTime || "")})`}
                                  >
                                    {dateFormatted}
                                  </a>
                                )
                              })}
                              {siblingApps.length > 3 && (
                                <a
                                  href={detailHref}
                                  className="inline-flex items-center rounded-md border border-rule bg-snow px-2 py-0.5 text-xs font-semibold text-ink-soft hover:border-brand hover:text-brand"
                                >
                                  +{siblingApps.length - 3} ca
                                </a>
                              )}
                            </div>

                            <p className="font-mono text-xs text-ink-soft">
                              {formatShiftTimeRange(startTimeStr, endTimeStr)}
                            </p>
                          </div>
                        ) : (
                          <div>
                            <p className="text-[13px] font-bold text-navy">
                              {c.recurringShiftName ? (
                                <span className="text-brand font-bold">
                                  {c.recurringShiftName}
                                  {c.recurringDaysOfWeek ? ` (${formatDaysOfWeekVi(c.recurringDaysOfWeek)})` : ""}
                                </span>
                              ) : !c.jobTimeSlotId && !c.jobRecurringShiftId ? (
                                <span className="text-navy font-bold">Dự án / Freelance</span>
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
                            <p className="font-mono text-xs text-ink-soft mt-0.5">
                              {candJobType === JobType.ProjectDeadline ? (
                                <span className="font-sans text-xs text-ink-soft">Theo dõi theo hạn chót</span>
                              ) : startTimeStr && endTimeStr ? (
                                formatShiftTimeRange(startTimeStr, endTimeStr)
                              ) : c.recurringShiftName ? (
                                <span className="font-sans text-xs text-ink-soft">Nhóm ca cố định</span>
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
                          (() => {
                            const total = c.criteriaResults.length
                            const matched = c.criteriaResults.filter(
                              (cr) => normalizeCriterionMatchStatus(cr.matchStatus) === "MATCH"
                            ).length
                            const pct = Math.round((matched / total) * 100)
                            const tooltipText = c.criteriaResults
                              .map((cr) => {
                                const st = normalizeCriterionMatchStatus(cr.matchStatus)
                                const label = st === "MATCH" ? "Đạt" : st === "NO_MATCH" ? "Chưa đạt" : "Chưa rõ"
                                return `${cr.criterionName}: ${label}`
                              })
                              .join(" | ")
                            return (
                              <div className="space-y-1" title={tooltipText}>
                                <div className="flex items-center justify-between text-xs">
                                  <span className="font-medium text-ink-soft">Độ khớp AI</span>
                                  <b className={matched === total ? "text-[#12793a]" : "text-navy"}>
                                    {matched}/{total} tiêu chí
                                  </b>
                                </div>
                                <div className="h-1.5 w-full overflow-hidden rounded-full bg-snow border border-rule/60">
                                  <div
                                    className={`h-full rounded-full transition-all duration-500 ${
                                      matched === total
                                        ? "bg-[#12793a]"
                                        : matched > 0
                                        ? "bg-brand"
                                        : "bg-ink-soft/30"
                                    }`}
                                    style={{ width: `${Math.max(pct, matched > 0 ? 12 : 4)}%` }}
                                  />
                                </div>
                              </div>
                            )
                          })()
                        ) : (
                          <span className="block text-xs text-ink-soft">
                            Không yêu cầu tiêu chí AI
                          </span>
                        )}
                      </div>

                      {/* CỘT 3: Trạng thái đơn & Hành động */}
                      <div className="flex items-center justify-between lg:flex-col lg:items-end lg:justify-center gap-2.5 border-t border-rule pt-3 lg:border-t-0 lg:pt-0">
                        <div className="flex flex-col items-end gap-2 min-w-0">
                          <Pill t={pill} />

                        {pendingSiblings.length >= 2 ? (
                          <div className="flex flex-col items-end gap-1.5">
                            <span className="rounded-full bg-sky/70 px-2.5 py-0.5 text-xs font-semibold text-brand">
                              Nộp {pendingSiblings.length} ca chờ duyệt
                            </span>
                            <a
                              href={detailHref}
                              className="inline-flex items-center gap-1 rounded-full border border-rule bg-snow px-4 py-1.5 text-xs font-bold text-navy group-hover:border-brand group-hover:bg-brand group-hover:text-white transition-all whitespace-nowrap"
                            >
                              <span>Xem hồ sơ</span>
                              <span className="transition-transform group-hover:translate-x-0.5">→</span>
                            </a>
                          </div>
                        ) : confirmedSiblings.length >= 2 ? (
                          (() => {
                            const completableBatch = confirmedSiblings.filter((it) =>
                              canCompleteCandidateShift(it, candJobType)
                            )
                            return completableBatch.length >= 2 ? (
                              <div className="flex flex-col items-end gap-1">
                                <button
                                  type="button"
                                  onClick={() => {
                                    setModalError("")
                                    setActionModal({
                                      type: "batch_complete",
                                      cand: c,
                                      batchItems: completableBatch,
                                    })
                                  }}
                                  className="rounded-full bg-[#12793a] px-3 py-1 text-xs font-bold text-white hover:bg-[#0e6330] shadow-sm transition-all whitespace-nowrap cursor-pointer flex items-center gap-1"
                                  title={`Xác nhận hoàn thành đồng loạt cả ${completableBatch.length} ca đã kết thúc của ứng viên này`}
                                >
                                  <span>✓</span> Hoàn thành cả {completableBatch.length} ca
                                </button>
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
                                title="Ca làm việc chưa kết thúc"
                              >
                                Xem hồ sơ →
                              </a>
                            )
                          })()
                        ) : normStatus === "Confirmed" ? (
                          <div className="flex flex-col items-end gap-1">
                            {canCompleteCandidateShift(c, candJobType) && (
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
                            )}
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
                    </div>
                  </Card>
                </li>
              )
            })}
          </ul>

          {/* Phân trang */}
          <div className="flex flex-wrap items-center justify-between gap-3 pt-2 text-sm text-ink-soft">
            <span>
              Hiển thị <b>{displayedCandidates.length}</b> / <b>{computedTotalCount}</b> ứng viên
            </span>

            <div className="flex items-center gap-2">
              <Button
                variant="ghost"
                disabled={safePage <= 1}
                onClick={() => setPage((p) => Math.max(1, p - 1))}
                className="!py-1.5 !px-3.5 text-xs"
              >
                Trang trước
              </Button>
              <span className="font-bold text-navy text-xs px-2">
                {safePage} / {computedTotalPages || 1}
              </span>
              <Button
                variant="ghost"
                disabled={safePage >= computedTotalPages}
                onClick={() => setPage((p) => p + 1)}
                className="!py-1.5 !px-3.5 text-xs"
              >
                Trang sau
              </Button>
            </div>
          </div>
        </div>
      ) : (
        <div className="rounded-3xl border border-dashed border-sky bg-white p-8 text-center shadow-2xs space-y-4">
          <div className="space-y-1.5 max-w-md mx-auto">
            <h3 className="font-display text-lg font-extrabold text-navy">
              Chưa có ứng viên nào ở trạng thái này
            </h3>
            <p className="text-xs sm:text-sm text-ink-soft leading-relaxed">
              Không có hồ sơ nào phù hợp với bộ lọc hoặc từ khóa hiện tại. Hãy thử đổi bộ lọc hoặc quay lại xem các tin tuyển dụng khác.
            </p>
          </div>
          <div className="flex flex-wrap items-center justify-center gap-3 pt-1">
            {activeFilterChips.length > 0 && (
              <button
                type="button"
                onClick={resetAllFilters}
                className="inline-flex items-center gap-1.5 rounded-full border border-rule bg-white px-5 py-2.5 text-xs font-bold text-navy hover:border-brand hover:text-brand transition cursor-pointer"
              >
                ↺ Đặt lại bộ lọc
              </button>
            )}
            <a
              href="#/r/jobs"
              className="inline-flex items-center gap-1.5 rounded-full bg-brand px-5 py-2.5 text-xs font-bold text-white shadow-sm hover:bg-brand-hover transition"
            >
              Quay lại danh sách tin tuyển dụng
            </a>
          </div>
        </div>
      )}
      {/* MODAL ĐÁNH GIÁ ỨNG VIÊN */}
      <ReviewCandidateModal
        open={actionModal?.type === "review"}
        subtitle={actionModal?.cand.fullName}
        rating={rating}
        onRatingChange={setRating}
        comment={reviewComment}
        onCommentChange={setReviewComment}
        submitting={modalSubmitting}
        error={modalError}
        onClose={() => {
          if (!modalSubmitting) setActionModal(null)
        }}
        onSubmit={() => void handleModalReview()}
      />

      {/* MODAL HÀNH ĐỘNG NHANH: DUYỆT TRỌN GÓI NHIỀU CA, HOÀN THÀNH CA */}
      {actionModal && actionModal.type !== "review" && (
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
                  đánh giá uy tín cho ứng viên này.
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
            ) : null}
          </div>
        </Modal>
      )}
    </RecruiterShell>
  )
}
