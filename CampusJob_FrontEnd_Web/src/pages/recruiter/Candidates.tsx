import { useEffect, useMemo, useState } from "react"
import { parseAppLocation } from "../../routing"
import { Pill, RecruiterShell } from "../../components/recruiter"
import AdminDropdown from "../../components/AdminDropdown"
import { ReviewCandidateModal } from "../../components/ReviewCandidateModal"
import { CandidateCompleteConfirmModal } from "../../components/CandidateActionModals"
import { Card, SafeAvatar, initials } from "../../components/seeker"
import { Button } from "../../components/ui"
import {
  AI_SCREENING_STATUS_META,
  formatDaysOfWeekVi,
  getApplicationStatusBadge,
  getErrorMessage,
  JobType,
  normalizeAiScreeningStatus,
  normalizeApplicationStatus,
  normalizeCriterionMatchStatus,
  normalizeJobStatus,
  normalizeJobType,
  recruitersApi,
  type JobCandidateCriterionDetailDto,
  type JobCandidateItemDto,
  type JobCandidateSort,
  type JobRecurringShiftDto,
  type RecruiterJobShiftDetailDto,
  type RecruiterJobSummaryDto,
} from "../../api"
import { formatShiftTimeRange, getShiftIntervalMs, toShortTime } from "../../utils/shiftTimeHelper"
import { formatAiMatchPercentage, useAutoDismiss } from "../../utils/recruiterHelpers"

const DEFAULT_SORT: JobCandidateSort = "AI_SCORE"
const CANDIDATE_SORT_LABELS: Record<JobCandidateSort, string> = {
  AI_SCORE: "Độ phù hợp AI cao → thấp",
  NEWEST: "Nộp mới nhất",
  OLDEST: "Nộp sớm nhất",
  RATING: "Đánh giá sao (Dự án/Online)",
  COMPLETED: "Số ca hoàn thành nhiều → ít",
}

function getApplicationStatusPriority(status: string | number): number {
  const norm = normalizeApplicationStatus(status)
  if (norm === "Pending") return 0
  if (norm === "Offered") return 1
  if (norm === "Confirmed") return 2
  if (norm === "Completed") return 3
  return 4
}

function getCompleteModalMeta(
  cand: JobCandidateItemDto | undefined,
  jobs: RecruiterJobSummaryDto[],
  selectedJobId: number
) {
  const effectiveJob = cand ? jobs.find((j) => j.id === (cand.jobId || selectedJobId)) : undefined
  const jt = cand
    ? normalizeJobType(cand.jobType ?? effectiveJob?.jobType)
    : JobType.SpecificShift
  const isReviewEligible = Boolean(
    cand?.isReviewEligible ??
      (Boolean(cand?.isRemote) || jt === JobType.ProjectDeadline)
  )
  return {
    jobTitle: effectiveJob?.title,
    isReviewEligible,
    title:
      jt === JobType.ProjectDeadline
        ? "Nghiệm thu & Hoàn thành dự án"
        : jt === JobType.RecurringParttime
        ? "Xác nhận hoàn thành công việc"
        : "Xác nhận hoàn thành ca làm việc",
    workLabel:
      jt === JobType.ProjectDeadline
        ? "dự án"
        : jt === JobType.RecurringParttime
        ? "kỳ làm việc"
        : "ca làm việc",
    noteText: isReviewEligible
      ? "Sau khi xác nhận hoàn thành, bạn có thể chấm sao và gửi nhận xét cho ứng viên trong vòng 14 ngày."
      : "Số ca hoàn thành sẽ được cộng vào hồ sơ uy tín của ứng viên. Đánh giá sao chỉ áp dụng cho công việc Dự án / Freelance / Online.",
  }
}

const GRACE_PERIOD_MS = 72 * 60 * 60 * 1000

function canCompleteCandidateShift(item: JobCandidateItemDto, jobType: JobType): boolean {
  const now = Date.now()
  if (jobType === JobType.ProjectDeadline) {
    if (item.deadline) {
      const deadlineMs = Date.parse(item.deadline)
      if (Number.isFinite(deadlineMs) && now > deadlineMs + GRACE_PERIOD_MS) return false
    }
    return true
  }
  const workEndsMs = item.workEndsAtUtc ? Date.parse(item.workEndsAtUtc) : NaN
  const firstShiftEndsMs = item.firstShiftEndsAtUtc ? Date.parse(item.firstShiftEndsAtUtc) : NaN
  if (jobType === JobType.RecurringParttime) {
    const minCompleteMs = Number.isFinite(firstShiftEndsMs) ? firstShiftEndsMs : workEndsMs
    if (!Number.isFinite(minCompleteMs) || now < minCompleteMs) return false
    if (Number.isFinite(workEndsMs) && now > workEndsMs + GRACE_PERIOD_MS) return false
    return true
  }
  if (Number.isFinite(workEndsMs)) {
    if (now < workEndsMs) return false
    if (now > workEndsMs + GRACE_PERIOD_MS) return false
    return true
  }
  if (item.workDate && item.startTime && item.endTime) {
    const interval = getShiftIntervalMs(item.workDate, item.startTime, item.endTime)
    if (!interval) return false
    if (now < interval.endMs) return false
    if (now > interval.endMs + GRACE_PERIOD_MS) return false
    return true
  }
  return false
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
  ["NoShow", "Vắng mặt / Không bàn giao"],
  ["Withdrawn", "Đã rút đơn"],
  ["OfferExpired", "Hết hạn lời mời"],
  ["Declined", "Ứng viên từ chối"],
  ["CancelledConflict", "Hủy do trùng ca"],
] as const

export default function Candidates() {
  const queryParams = parseAppLocation(window.location).params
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
  const [sortBy, setSortBy] = useState<JobCandidateSort>(DEFAULT_SORT)
  const [keyword, setKeyword] = useState<string>("")
  const [debouncedKeyword, setDebouncedKeyword] = useState<string>("")
  const [selectedCriterionIds, setSelectedCriterionIds] = useState<number[]>([])
  const [matchMode, setMatchMode] = useState<"AND" | "OR">("AND")
  const [onlyRequiredMatched, setOnlyRequiredMatched] = useState<boolean>(false)

  const [page, setPage] = useState<number>(1)
  const [pageSize] = useState<number>(10)

  const [loadingJobs, setLoadingJobs] = useState<boolean>(true)
  const [loadingCandidates, setLoadingCandidates] = useState<boolean>(false)
  const [candidateRefreshVersion, setCandidateRefreshVersion] = useState(0)
  const [allMatchedCandidates, setAllMatchedCandidates] = useState<JobCandidateItemDto[]>([])
  const [showAdvancedFilters, setShowAdvancedFilters] = useState<boolean>(false)
  const [errorMsg, setErrorMsg] = useState<string>("")
  const [batchSuccessMsg, setBatchSuccessMsg] = useState<string>("")

  useAutoDismiss(batchSuccessMsg, () => setBatchSuccessMsg(""))

  // Quick Action Modal (Complete shift & Give feedback right on list)
  const [actionModal, setActionModal] = useState<{
    type: "complete" | "review"
    cand: JobCandidateItemDto
  } | null>(null)
  const [expandedCandidateKeys, setExpandedCandidateKeys] = useState<Record<string, boolean>>({})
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
      setOnlyRequiredMatched(false)
      setMatchMode("AND")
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
        setOnlyRequiredMatched(false)
        setMatchMode("AND")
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
  const fetchCandidates = async (signal: AbortSignal) => {
    if (loadingJobs) return

    setLoadingCandidates(true)
    setErrorMsg("")
    try {
      let fullList: JobCandidateItemDto[] = []
      if (selectedJobId > 0) {
        const queryBase = {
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
          sortBy,
        }
        const firstPage = await recruitersApi.getJobCandidates(selectedJobId, {
          ...queryBase,
          pageNumber: 1,
          pageSize: 50,
        }, signal)
        const merged = [...(firstPage.items || [])]
        if ((firstPage.totalPages || 1) > 1) {
          const maxPages = Math.min(firstPage.totalPages || 1, 10)
          const extraPages = await Promise.all(
            Array.from({ length: maxPages - 1 }, (_, idx) =>
              recruitersApi
                .getJobCandidates(selectedJobId, { ...queryBase, pageNumber: idx + 2, pageSize: 50 }, signal)
                .then((r) => r.items || [])
                .catch(() => [] as JobCandidateItemDto[]),
            ),
          )
          const seen = new Set(merged.map((it) => it.applicationId))
          for (const pageItems of extraPages) {
            for (const it of pageItems) {
              if (!seen.has(it.applicationId)) {
                seen.add(it.applicationId)
                merged.push(it)
              }
            }
          }
        }
        fullList = merged.map((item) => ({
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
                sortBy,
                pageNumber: 1,
                pageSize: 100,
              }, signal)
              .then((res) => ({
                items: (res.items || []).map((it) => ({ ...it, jobId: it.jobId || j.id })),
              }))
              .catch(() => ({ items: [] as JobCandidateItemDto[] }))
          )
        )

        fullList = results.flatMap((r) => r.items)
      }

      if (!signal.aborted) setAllMatchedCandidates(fullList)
    } catch (e) {
      if (!signal.aborted) {
        setErrorMsg(getErrorMessage(e))
        setAllMatchedCandidates([])
      }
    } finally {
      if (!signal.aborted) setLoadingCandidates(false)
    }
  }

  useEffect(() => {
    const controller = new AbortController()
    void fetchCandidates(controller.signal)
    return () => controller.abort()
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
    sortBy,
    candidateRefreshVersion,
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
    setSortBy(DEFAULT_SORT)
    setKeyword("")
    setDebouncedKeyword("")
    setSelectedCriterionIds([])
    setOnlyRequiredMatched(false)
    setPage(1)
  }

  const filteredCandidates = useMemo(() => {
    const groupedMap = new Map<string, JobCandidateItemDto>()
    const groupBestAiApplication = new Map<string, JobCandidateItemDto>()
    const groupMaxAppliedAt = new Map<string, number>()
    const groupMinAppliedAt = new Map<string, number>()
    const getGroupKey = (item: JobCandidateItemDto) => {
      const itemJobType =
        item.jobType !== undefined && item.jobType !== null
          ? normalizeJobType(item.jobType)
          : !item.jobTimeSlotId && !item.jobRecurringShiftId
          ? JobType.ProjectDeadline
          : item.jobRecurringShiftId
          ? JobType.RecurringParttime
          : JobType.SpecificShift
      return itemJobType === JobType.ProjectDeadline
        ? `app_${item.applicationId}`
        : `${item.jobId || selectedJobId}_${item.jobSeekerId}`
    }

    for (const item of allMatchedCandidates) {
      const key = getGroupKey(item)
      const bestAiApplication = groupBestAiApplication.get(key)
      const bestAiPercentage = bestAiApplication?.aiMatchPercentage
      if (
        item.aiMatchPercentage != null &&
        (bestAiPercentage == null || item.aiMatchPercentage > bestAiPercentage ||
          (item.aiMatchPercentage === bestAiPercentage &&
            bestAiApplication?.aiScreeningRecommendation === "REQUIRED_CRITERIA_NOT_MET" &&
            item.aiScreeningRecommendation !== "REQUIRED_CRITERIA_NOT_MET"))
      ) {
        groupBestAiApplication.set(key, item)
      }
      const appliedMs = Date.parse(item.appliedAtUtc || "") || 0
      const prevMax = groupMaxAppliedAt.get(key)
      if (prevMax === undefined || appliedMs > prevMax) {
        groupMaxAppliedAt.set(key, appliedMs)
      }
      const prevMin = groupMinAppliedAt.get(key)
      if (prevMin === undefined || (appliedMs > 0 && appliedMs < prevMin)) {
        groupMinAppliedAt.set(key, appliedMs)
      }
      const existing = groupedMap.get(key)
      if (!existing) {
        groupedMap.set(key, item)
      } else {
        const curPrio = getApplicationStatusPriority(item.status)
        const prevPrio = getApplicationStatusPriority(existing.status)
        const existingAppliedMs = Date.parse(existing.appliedAtUtc || "") || 0
        if (curPrio < prevPrio || (curPrio === prevPrio && appliedMs > existingAppliedMs)) {
          groupedMap.set(key, item)
        }
      }
    }
    let list = Array.from(groupedMap.values())

    if (selectedJobId === 0 && jobTypeFilter !== "ALL") {
      list = list.filter((c) => {
        const job = jobs.find((j) => j.id === (c.jobId || selectedJobId))
        return normalizeJobType(c.jobType ?? job?.jobType) === jobTypeFilter
      })
    }

    list = [...list].sort((a, b) => {
      const keyA = getGroupKey(a)
      const keyB = getGroupKey(b)
      if (sortBy === "AI_SCORE") {
        const diff =
          (groupBestAiApplication.get(keyB)?.aiMatchPercentage ?? -1) -
          (groupBestAiApplication.get(keyA)?.aiMatchPercentage ?? -1)
        if (diff !== 0) return diff
      }
      if (sortBy === "RATING") {
        const diff = (b.averageRating ?? -1) - (a.averageRating ?? -1)
        if (diff !== 0) return diff
      }
      if (sortBy === "COMPLETED") {
        const diff = (b.completedShiftsCount ?? 0) - (a.completedShiftsCount ?? 0)
        if (diff !== 0) return diff
      }
      if (sortBy === "OLDEST") {
        return (groupMinAppliedAt.get(keyA) ?? 0) - (groupMinAppliedAt.get(keyB) ?? 0)
      }
      return (groupMaxAppliedAt.get(keyB) ?? 0) - (groupMaxAppliedAt.get(keyA) ?? 0)
    })

    return list.map((candidate) => ({
      candidate,
      bestAiApplication: groupBestAiApplication.get(getGroupKey(candidate)),
    }))
  }, [allMatchedCandidates, jobs, selectedJobId, jobTypeFilter, sortBy])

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
    if (sortBy !== DEFAULT_SORT) {
      chips.push({
        key: "sort",
        label: `Sắp xếp theo ${CANDIDATE_SORT_LABELS[sortBy].toLocaleLowerCase("vi-VN")}`,
        onRemove: () => { setSortBy(DEFAULT_SORT); setPage(1) },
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
      const meta = getCompleteModalMeta(actionModal.cand, jobs, selectedJobId)
      if (meta.isReviewEligible) {
        // Chỉ tự động chuyển sang bước chấm sao đối với việc Dự án / Freelance / Online
        setActionModal((prev) => (prev ? { ...prev, type: "review" } : null))
        setRating(5)
        setReviewComment("")
      } else {
        setActionModal(null)
        setBatchSuccessMsg(`✓ Đã xác nhận hoàn thành cho ứng viên ${actionModal.cand.fullName}.`)
      }
      setCandidateRefreshVersion((version) => version + 1)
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
      setCandidateRefreshVersion((version) => version + 1)
    } catch (e) {
      setModalError(getErrorMessage(e))
    } finally {
      setModalSubmitting(false)
    }
  }

  const requiredCriterionIds = useMemo(
    () => jobCriteria.filter((c) => c.isRequired).map((c) => c.id),
    [jobCriteria]
  )

  const optionalSelectedCriterionIds = useMemo(
    () => selectedCriterionIds.filter((id) => !requiredCriterionIds.includes(id)),
    [selectedCriterionIds, requiredCriterionIds]
  )

  const toggleCriterionFilter = (criterionId: number) => {
    setPage(1)
    setSelectedCriterionIds((prev) => {
      const removing = prev.includes(criterionId)
      if (removing && onlyRequiredMatched && requiredCriterionIds.includes(criterionId)) {
        setOnlyRequiredMatched(false)
      }
      return removing ? prev.filter((id) => id !== criterionId) : [...prev, criterionId]
    })
  }

  const handleToggleOnlyRequired = (checked: boolean) => {
    setPage(1)
    setOnlyRequiredMatched(checked)
    if (checked) {
      setSelectedCriterionIds((prev) => Array.from(new Set([...prev, ...requiredCriterionIds])))
    } else {
      setSelectedCriterionIds((prev) => prev.filter((id) => !requiredCriterionIds.includes(id)))
    }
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
      <div className="mb-4 rounded-2xl border border-rule bg-white p-4 shadow-xs space-y-3">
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
                <AdminDropdown
                  value={String(selectedJobId)}
                  onChange={(val) => {
                    setSelectedJobId(Number(val))
                    setSelectedShiftId(0)
                    setSelectedRecurringShiftId(0)
                    setPage(1)
                  }}
                  ariaLabel="Chọn tin tuyển dụng cần quản lý"
                  className="w-full"
                  options={
                    jobs.length > 0
                      ? [
                          {
                            value: "0",
                            label: `Tất cả tin tuyển dụng (${jobs.reduce((sum, j) => sum + (j.totalApplications ?? 0), 0)} hồ sơ)`,
                          },
                          ...jobs.map((j) => ({
                            value: String(j.id),
                            label: `${j.title} (${j.totalApplications ?? 0} hồ sơ)`,
                          })),
                        ]
                      : [{ value: "0", label: "Chưa có tin tuyển dụng" }]
                  }
                />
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
                    className="w-full h-10 rounded-xl border border-rule bg-snow pl-9 pr-8 text-[13px] text-navy outline-none focus:border-brand focus:bg-white transition-colors"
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

        {/* Hàng 2: Tabs trạng thái dạng segmented bar & Đếm tổng số */}
        <div className="flex flex-wrap items-center justify-between gap-2 border-t border-rule/70 pt-3">
          <div className="flex flex-wrap items-center gap-2">
            <div className="inline-flex flex-wrap items-center gap-1 rounded-xl bg-slate-100/90 p-1">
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
                    className={`inline-flex items-center gap-1.5 rounded-lg px-3 py-1.5 text-xs font-semibold transition-all cursor-pointer ${
                      statusFilter === k
                        ? "bg-white text-navy shadow-xs ring-1 ring-slate-200/80"
                        : "text-ink-soft hover:text-navy"
                    }`}
                  >
                    <span>{label}</span>
                  </button>
                )
              })}
            </div>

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
              const nonRequiredSelectedCount = onlyRequiredMatched
                ? selectedCriterionIds.filter((id) => !requiredCriterionIds.includes(id)).length
                : selectedCriterionIds.length
              const advCount =
                (selectedJobId === 0 && jobTypeFilter !== "ALL" ? 1 : 0) +
                (sortBy !== DEFAULT_SORT ? 1 : 0) +
                nonRequiredSelectedCount +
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
                    const raw = e.target.value
                    setJobTypeFilter(raw === "ALL" ? "ALL" : (Number(raw) as JobType))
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
                  setSortBy(e.target.value as JobCandidateSort)
                  setPage(1)
                }}
                aria-label="Sắp xếp ứng viên"
                className="h-9 rounded-xl border border-rule bg-snow px-3 text-xs font-semibold text-navy outline-none focus:border-brand focus:bg-white transition-colors cursor-pointer"
              >
                {Object.entries(CANDIDATE_SORT_LABELS).map(([value, label]) => (
                  <option value={value} key={value}>{label}</option>
                ))}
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
                  {(!onlyRequiredMatched && selectedCriterionIds.length >= 2) && (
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

                  {(onlyRequiredMatched && optionalSelectedCriterionIds.length >= 2) && (
                    <div className="flex items-center gap-1.5 rounded-full border border-rule bg-white px-2.5 py-0.5 shadow-2xs">
                      <span className="text-[11px] font-medium text-ink-soft">Tiêu chí tùy chọn:</span>
                      <select
                        value={matchMode}
                        onChange={(e) => {
                          setMatchMode(e.target.value as "AND" | "OR")
                          setPage(1)
                        }}
                        className="bg-transparent font-bold text-navy outline-none text-xs cursor-pointer"
                        title="Các tiêu chí bắt buộc (*) luôn phải đạt đủ. Chế độ này áp dụng cho các tiêu chí tùy chọn còn lại."
                      >
                        <option value="AND">Đạt đủ cả {optionalSelectedCriterionIds.length} tiêu chí tùy chọn</option>
                        <option value="OR">Chỉ cần đạt 1 trong {optionalSelectedCriterionIds.length} tiêu chí tùy chọn</option>
                      </select>
                    </div>
                  )}

                  {(onlyRequiredMatched && optionalSelectedCriterionIds.length === 1) && (
                    <span className="rounded-full bg-sky/35 px-2.5 py-0.5 text-[11px] font-semibold text-navy">
                      Đạt đủ bắt buộc (*) VÀ tiêu chí tùy chọn đã chọn
                    </span>
                  )}

                  {requiredCriterionIds.length > 0 && (
                    <label
                      className="flex items-center gap-1.5 cursor-pointer font-semibold text-navy hover:text-brand select-none"
                      title="Ứng viên phải đạt tất cả tiêu chí có gắn dấu * đỏ"
                    >
                      <input
                        type="checkbox"
                        checked={onlyRequiredMatched}
                        onChange={(e) => handleToggleOnlyRequired(e.target.checked)}
                        className="size-3.5 rounded accent-[var(--color-brand)] cursor-pointer"
                      />
                      <span className="text-xs">Chỉ hiện ứng viên đạt tiêu chí bắt buộc (*)</span>
                    </label>
                  )}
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
            {displayedCandidates.map(({ candidate: c, bestAiApplication }, idx) => {
              const effectiveJobId = c.jobId || selectedJobId
              const groupKey = `${effectiveJobId}_${c.jobSeekerId}`
              const siblingApps = allMatchedCandidates
                .filter(
                  (item) =>
                    (item.jobId || selectedJobId) === effectiveJobId &&
                    item.jobSeekerId === c.jobSeekerId
                )
                .sort((a, b) => {
                  const prioDiff =
                    getApplicationStatusPriority(a.status) -
                    getApplicationStatusPriority(b.status)
                  if (prioDiff !== 0) return prioDiff
                  return `${a.workDate || ""}T${a.startTime || ""}`.localeCompare(
                    `${b.workDate || ""}T${b.startTime || ""}`
                  )
                })

              const isExpanded = Boolean(expandedCandidateKeys[groupKey])
              const pendingSiblings = siblingApps.filter(
                (item) => normalizeApplicationStatus(item.status) === "Pending"
              )

              const candJobType =
                c.jobType !== undefined && c.jobType !== null
                  ? normalizeJobType(c.jobType)
                  : selectedJobId > 0
                  ? selectedJobType
                  : !c.jobTimeSlotId && !c.jobRecurringShiftId
                  ? JobType.ProjectDeadline
                  : c.jobRecurringShiftId
                  ? JobType.RecurringParttime
                  : JobType.SpecificShift

              const primaryApp = siblingApps[0] || c
              const hasMultiShifts =
                candJobType !== JobType.ProjectDeadline && siblingApps.length > 1
              const applicationsInCard = hasMultiShifts ? siblingApps : [c]
              const notSuitable = applicationsInCard.every(
                (app) => app.aiScreeningRecommendation === "REQUIRED_CRITERIA_NOT_MET"
              )
              const scoredApplication = hasMultiShifts ? bestAiApplication : c
              const matchPercentage = scoredApplication?.aiScreeningRecommendation === "REQUIRED_CRITERIA_NOT_MET"
                ? null
                : scoredApplication?.aiMatchPercentage
              const needsVerification = scoredApplication?.aiScreeningRecommendation === "NEEDS_VERIFICATION" ||
                (matchPercentage == null && applicationsInCard.some((app) => app.aiScreeningRecommendation === "NEEDS_VERIFICATION"))
              const aiStatus = normalizeAiScreeningStatus(primaryApp.aiScreeningStatus)
              const noAiScoreLabel = primaryApp.totalCriteriaCount === 0
                ? "Không yêu cầu tiêu chí AI"
                : aiStatus && aiStatus !== "COMPLETED"
                ? AI_SCREENING_STATUS_META[aiStatus].label
                : "Chưa có điểm phù hợp AI"
              const aiCriteriaTooltip = bestAiApplication?.criteriaResults?.map((criterion) => {
                const status = normalizeCriterionMatchStatus(criterion.matchStatus)
                const label = status === "MATCH" ? "Đạt" : status === "NO_MATCH" ? "Chưa đạt" : "Chưa rõ"
                return `${criterion.criterionName}: ${label}`
              }).join(" | ")
              const pill = getApplicationStatusBadge(primaryApp.status, candJobType)
              const normStatus = normalizeApplicationStatus(primaryApp.status)
              const isContactUnlocked = siblingApps.some((item) => {
                const st = normalizeApplicationStatus(item.status)
                return st === "Confirmed" || st === "Completed" || st === "NoShow"
              })
              const unlockedContactApp =
                siblingApps.find((item) => item.phoneNumber || item.email) || c
              const workDateStr = c.workDate || ""
              const startTimeStr = c.startTime || ""
              const endTimeStr = c.endTime || ""
              const completedCount = c.completedShiftsCount ?? 0
              const detailHref = `/r/candidate/${effectiveJobId}/${primaryApp.applicationId}`
              const candidateJobTitle =
                selectedJobId === 0 ? jobs.find((j) => j.id === effectiveJobId)?.title : undefined

              return (
                <li
                  key={c.applicationId}
                  className="animate-in fade-in slide-in-from-bottom-1 duration-300"
                  style={{ animationDelay: `${Math.min(idx * 40, 320)}ms` }}
                >
                  <Card className="group !p-4 sm:!p-5 !border-slate-300/85 !shadow-[0_2px_8px_-2px_rgba(15,23,42,0.08),0_1px_3px_rgba(15,23,42,0.06)] transition-all duration-150 hover:!border-brand/50 hover:!shadow-[0_8px_20px_-6px_rgba(15,23,42,0.12),0_2px_6px_-1px_rgba(15,23,42,0.06)]">
                    <div className="grid gap-4 lg:grid-cols-[minmax(0,1.15fr)_minmax(290px,340px)_185px] items-center">
                      {/* CỘT 1: Hồ sơ ứng viên & Uy tín */}
                      <div className="flex items-center gap-3.5 min-w-0">
                        <SafeAvatar
                          src={c.avatarUrl}
                          alt={c.fullName}
                          className="size-14 sm:size-15 shrink-0 rounded-xl object-cover border border-rule"
                          fallback={
                            <span className="grid size-14 sm:size-15 shrink-0 place-items-center rounded-xl bg-sky font-display text-base font-bold text-brand">
                              {initials(c.fullName)}
                            </span>
                          }
                        />

                        <div className="min-w-0 flex-1 space-y-1">
                          <div className="flex flex-wrap items-center gap-2">
                            <a
                              href={detailHref}
                              className="font-display text-base font-semibold text-navy group-hover:text-brand transition-colors"
                            >
                              {c.fullName}
                            </a>
                            {c.hasCvSnapshot && (
                              <span className="rounded-md bg-sky px-2 py-0.5 text-[11px] font-semibold text-brand ring-1 ring-inset ring-blue-200/70">
                                Có CV
                              </span>
                            )}
                          </div>

                          {candidateJobTitle && (
                            <p
                              className="flex items-center gap-1.5 text-[13px] font-medium text-navy/85 truncate"
                              title={candidateJobTitle}
                            >
                              <svg viewBox="0 0 24 24" className="size-3.5 shrink-0 text-brand" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
                                <rect x="2" y="7" width="20" height="14" rx="2" />
                                <path d="M16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16" />
                              </svg>
                              <span className="truncate">{candidateJobTitle}</span>
                            </p>
                          )}

                          <p className="text-[13px] tabular-nums text-ink-soft truncate">
                            {isContactUnlocked ? (
                              <span className="font-medium text-navy">
                                {unlockedContactApp.phoneNumber || unlockedContactApp.email || "Chưa có liên hệ"}
                              </span>
                            ) : (
                              <span className="inline-flex items-center gap-1.5 text-xs text-ink-soft">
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

                          {(() => {
                            const isOnlineOrProject = Boolean(
                              c.isReviewEligible ??
                                (c.isRemote || candJobType === JobType.ProjectDeadline)
                            )
                            const noShowCount = c.noShowCount ?? 0
                            const ratingNode = (
                              <span
                                className={
                                  isOnlineOrProject
                                    ? "font-semibold text-amber-600"
                                    : "font-medium text-amber-600/85"
                                }
                                title="Đánh giá từ công việc Online / Dự án"
                              >
                                ★ {c.averageRating ? `${c.averageRating.toFixed(1)} (${c.totalReviewsCount})` : "—"}
                              </span>
                            )
                            const completedNode = (
                              <span className="font-semibold text-emerald-700">
                                {completedCount} hoàn thành
                              </span>
                            )
                            const noShowNode = (
                              <span
                                className={
                                  noShowCount > 0
                                    ? "font-semibold text-danger"
                                    : "text-ink-soft"
                                }
                                title="Số lần vắng mặt trong 12 tháng gần nhất"
                              >
                                {noShowCount} vắng (12t)
                              </span>
                            )

                            return (
                              <div className="flex flex-wrap items-center gap-2 text-xs tabular-nums text-ink-soft">
                                {isOnlineOrProject ? (
                                  <>
                                    {ratingNode}
                                    <span className="text-rule">·</span>
                                    {completedNode}
                                    {noShowCount > 0 && (
                                      <>
                                        <span className="text-rule">·</span>
                                        {noShowNode}
                                      </>
                                    )}
                                  </>
                                ) : (
                                  <>
                                    {completedNode}
                                    <span className="text-rule">·</span>
                                    {noShowNode}
                                    {c.averageRating != null && (
                                      <>
                                        <span className="text-rule">·</span>
                                        {ratingNode}
                                      </>
                                    )}
                                  </>
                                )}
                              </div>
                            )
                          })()}
                        </div>
                      </div>

                      {/* CỘT 2: Ca làm việc & Thanh độ khớp AI trực quan */}
                      <div className="space-y-2.5 rounded-xl border border-slate-100 bg-slate-50/75 p-3">
                        {hasMultiShifts ? (
                          <div className="space-y-2">
                            <div className="flex items-center justify-between text-[13px]">
                              <span className="font-semibold text-navy">
                                Đã nộp {siblingApps.length} ca
                              </span>
                              {pendingSiblings.length > 0 && (
                                <span className="rounded-md bg-amber-50 px-2 py-0.5 text-[11px] font-semibold text-amber-800 ring-1 ring-inset ring-amber-200/80">
                                  {pendingSiblings.length} chờ duyệt
                                </span>
                              )}
                            </div>

                            <div
                              className={
                                isExpanded && siblingApps.length > 3
                                  ? "max-h-44 overflow-y-auto space-y-1.5 pr-1"
                                  : "space-y-1.5"
                              }
                            >
                              {(isExpanded ? siblingApps : siblingApps.slice(0, 3)).map((appItem) => {
                                const appStatus = normalizeApplicationStatus(appItem.status)
                                const itemPill = getApplicationStatusBadge(appItem.status, candJobType)
                                const badgeCls =
                                  appStatus === "Confirmed" || appStatus === "Completed"
                                    ? "bg-emerald-50/70 text-emerald-800 border-emerald-200/80 hover:border-emerald-400"
                                    : appStatus === "Offered"
                                    ? "bg-sky text-brand border-blue-200/80 hover:border-brand"
                                    : appStatus === "Pending"
                                    ? "bg-amber-50/70 text-amber-800 border-amber-200/80 hover:border-amber-400"
                                    : "bg-white text-ink-soft border-rule hover:border-brand/40"
                                const dotCls =
                                  appStatus === "Confirmed" || appStatus === "Completed"
                                    ? "bg-emerald-500"
                                    : appStatus === "Offered"
                                    ? "bg-blue-500"
                                    : appStatus === "Pending"
                                    ? "bg-amber-500"
                                    : "bg-slate-400"
                                const dateFormatted = appItem.workDate
                                  ? new Date(appItem.workDate).toLocaleDateString("vi-VN", {
                                      day: "2-digit",
                                      month: "2-digit",
                                    })
                                  : "—"
                                const timeFormatted =
                                  appItem.startTime && appItem.endTime
                                    ? `${toShortTime(appItem.startTime)}-${toShortTime(appItem.endTime)}`
                                    : ""
                                const shiftPrimary = appItem.recurringShiftName
                                  ? appItem.recurringShiftName
                                  : timeFormatted
                                  ? `${dateFormatted} · ${timeFormatted}`
                                  : dateFormatted
                                const shiftSub = appItem.recurringShiftName ? timeFormatted : ""
                                return (
                                  <a
                                    key={appItem.applicationId}
                                    href={`/r/candidate/${effectiveJobId}/${appItem.applicationId}`}
                                    className={`flex items-center justify-between gap-2 rounded-lg border px-2.5 py-1.5 text-xs transition ${badgeCls}`}
                                    title={`Mở hồ sơ ca ${shiftPrimary}${shiftSub ? ` (${shiftSub})` : ""} (${itemPill[0]})`}
                                  >
                                    <div className="flex min-w-0 items-center gap-2">
                                      <span className={`size-1.5 shrink-0 rounded-full ${dotCls}`} aria-hidden="true" />
                                      <div className="min-w-0">
                                        <p className="font-semibold tabular-nums truncate">{shiftPrimary}</p>
                                        {shiftSub && (
                                          <p className="font-mono text-[10px] opacity-80">{shiftSub}</p>
                                        )}
                                      </div>
                                    </div>
                                    <span className="shrink-0 font-semibold text-[11px]">
                                      {itemPill[0]} →
                                    </span>
                                  </a>
                                )
                              })}
                            </div>

                            {siblingApps.length > 3 && (
                              <button
                                type="button"
                                onClick={() =>
                                  setExpandedCandidateKeys((prev) => ({
                                    ...prev,
                                    [groupKey]: !prev[groupKey],
                                  }))
                                }
                                className="inline-flex items-center gap-1 text-xs font-bold text-brand hover:underline cursor-pointer"
                              >
                                {isExpanded
                                  ? "Thu gọn danh sách ca ▴"
                                  : `+ ${siblingApps.length - 3} ca khác ▾`}
                              </button>
                            )}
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

                        {notSuitable ? (
                          <span className="text-sm font-semibold text-danger" title={aiCriteriaTooltip}>
                            Không phù hợp
                          </span>
                        ) : needsVerification ? (
                          <span className="text-sm font-semibold text-amber-800">Cần xác minh tiêu chí bắt buộc</span>
                        ) : matchPercentage != null ? (
                          <div className="space-y-1" title={aiCriteriaTooltip}>
                            <div className="flex items-center justify-between gap-2 text-xs">
                              <span className="font-medium text-ink-soft">
                                {hasMultiShifts ? "Độ phù hợp AI cao nhất" : "Độ phù hợp AI"}
                              </span>
                              <b className="shrink-0 text-sm tabular-nums text-brand">
                                {formatAiMatchPercentage(matchPercentage)}
                              </b>
                            </div>
                            <div aria-hidden="true" className="h-1.5 w-full overflow-hidden rounded-full border border-rule/60 bg-snow">
                              <div
                                className="h-full rounded-full bg-brand transition-all duration-500"
                                style={{ width: `${matchPercentage}%` }}
                              />
                            </div>
                          </div>
                        ) : (
                          <span className="block text-xs text-ink-soft">{noAiScoreLabel}</span>
                        )}
                      </div>

                      {/* CỘT 3: Trạng thái đơn & Hành động */}
                      <div className="flex w-full items-center justify-between lg:flex-col lg:items-end lg:justify-center gap-2.5 border-t border-rule pt-3 lg:border-t-0 lg:pt-0">
                        <div className="flex w-full items-center justify-between gap-2 lg:w-auto lg:flex-col lg:items-end min-w-0">
                        {hasMultiShifts ? (
                          <div className="flex w-full items-center justify-between gap-2 lg:flex-col lg:items-end lg:text-right">
                            <span className="text-xs font-medium text-ink-soft">
                              Chọn từng ca để xem & duyệt
                            </span>
                            <a
                              href={detailHref}
                              className="rounded-full border border-rule bg-white px-3.5 py-1.5 text-xs font-semibold text-navy shadow-2xs hover:border-brand hover:bg-sky hover:text-brand transition-colors whitespace-nowrap"
                              title="Mở hồ sơ ca ưu tiên nhất"
                            >
                              Xem hồ sơ →
                            </a>
                          </div>
                        ) : (
                          <>
                          <Pill t={pill} />
                          {normStatus === "Confirmed" ? (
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
                                {candJobType === JobType.ProjectDeadline
                                  ? "Nghiệm thu dự án"
                                  : "Xác nhận hoàn thành"}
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
                            ) : (c.canSubmitReview ?? (Boolean(c.isRemote) || normalizeJobType(c.jobType) === JobType.ProjectDeadline)) ? (
                              <button
                                type="button"
                                onClick={() => {
                                  setModalError("")
                                  setRating(5)
                                  setReviewComment("")
                                  setActionModal({ type: "review", cand: c })
                                }}
                                className="rounded-full bg-[#5b34c9] px-3 py-1 text-xs font-bold text-white hover:bg-[#4828a1] shadow-sm transition-all whitespace-nowrap cursor-pointer flex items-center gap-1"
                                title="Bấm để chấm sao và gửi nhận xét đánh giá trực tiếp (hạn 14 ngày)"
                              >
                                <span>★</span> Đánh giá & nhận xét
                              </button>
                            ) : (c.isReviewEligible ?? (Boolean(c.isRemote) || normalizeJobType(c.jobType) === JobType.ProjectDeadline)) ? (
                              <span
                                className="inline-flex items-center rounded-full border border-slate-200 bg-slate-100 px-2.5 py-0.5 text-[11px] font-medium text-slate-600"
                                title="Đã quá thời hạn 14 ngày để gửi đánh giá"
                              >
                                Hết hạn đánh giá
                              </span>
                            ) : null}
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
                        </>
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
              href="/r/jobs"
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
        reviewDeadlineUtc={actionModal?.cand.reviewDeadlineUtc}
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

      <CandidateCompleteConfirmModal
        isOpen={actionModal?.type === "complete"}
        title={getCompleteModalMeta(actionModal?.cand, jobs, selectedJobId).title}
        candidateName={actionModal?.cand.fullName || ""}
        avatarUrl={actionModal?.cand.avatarUrl}
        jobTitle={getCompleteModalMeta(actionModal?.cand, jobs, selectedJobId).jobTitle}
        workLabel={getCompleteModalMeta(actionModal?.cand, jobs, selectedJobId).workLabel}
        noteText={getCompleteModalMeta(actionModal?.cand, jobs, selectedJobId).noteText}
        submitting={modalSubmitting}
        error={modalError}
        onClose={() => {
          setActionModal(null)
          setModalError("")
        }}
        onConfirm={() => void handleModalComplete()}
      />
    </RecruiterShell>
  )
}
