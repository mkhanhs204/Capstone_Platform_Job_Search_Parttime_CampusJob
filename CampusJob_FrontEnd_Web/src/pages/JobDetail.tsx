import { normalizeJobType, formatDaysOfWeekVi, recruitersApi } from "../api/recruiters"
import { getErrorMessage } from "../api/client"
import { useCallback, useEffect, useMemo, useRef, useState } from "react"
import {
  APPLICATION_STATUS_META,
  MAX_COVER_NOTE_LENGTH,
  applicationsApi,
  formatShiftSalaryVi,
  formatShiftWindowVi,
  formatUtcDateTimeVi,
  formatWorkDateVi,
  getApplicationErrorMessage,
  isCvNotFoundError,
  isJobNotFoundError,
  jobSeekersApi,
  jobsApi,
  type SeekerApplicationSummaryDto as ApplicationSummaryDto,
  type CurrentCvDto,
  type JobShiftOptionDto,
  type JobSummaryDto,
  type PublicJobDetailDto,
} from "../api"
import { Modal, areaCls } from "../components/seeker"
import { extractNameInitials } from "../utils/nameInitials"
import ReportEvidenceUploader from "../components/ReportEvidenceUploader"
import { JobCard } from "../components/JobCard"
import { JobLocationMap } from "../components/JobLocationMap"
import { navigate } from "../routing"
import { buildJourneyLink, upcomingWorkDate } from "../utils/journeyLink"
import { AfterApplyCard, type AppliedShift } from "../components/AfterApplyCard"
import { shiftPairsApi } from "../api/shiftPairs"
import {
  clearPendingShiftPair,
  readPendingShiftPair,
  savePendingShiftPair,
  shiftIdFromRef,
  type PendingShiftPair,
} from "../utils/pendingShiftPair"
import { Button, linkBtn } from "../components/ui"
import { actions, useStore } from "../store"

function splitLines(text?: string | null, fallback: string[] = []): string[] {
  if (!text || !text.trim()) return fallback
  const lines = text
    .split(/\r?\n/)
    .map((line) => line.replace(/^[-•*]\s*/, "").trim())
    .filter(Boolean)
  return lines.length > 0 ? lines : fallback
}

const JOB_REPORT_OPTIONS = [
  {
    id: "Yêu cầu đặt cọc hoặc thu phí",
    label: "Yêu cầu đặt cọc hoặc thu phí",
    desc: "Yêu cầu nộp tiền giữ chỗ, phí đồng phục hoặc phí đào tạo trái quy định.",
  },
  {
    id: "Thông tin sai lệch hoặc lừa đảo",
    label: "Thông tin sai lệch hoặc lừa đảo",
    desc: "Mức lương, địa điểm, mô tả công việc không trung thực hoặc có dấu hiệu lừa đảo.",
  },
  {
    id: "Nội dung không phù hợp",
    label: "Nội dung không phù hợp",
    desc: "Chứa nội dung phản cảm, vi phạm pháp luật hoặc tiêu chuẩn cộng đồng.",
  },
  {
    id: "Lý do khác",
    label: "Lý do khác",
    desc: "Mô tả điều bạn muốn ban quản lý xem xét.",
  },
] as const

export default function JobDetail({ id }: { id: number }) {
  const [copied, setCopied] = useState(false)
  const { user, saved = [], removedSavedIds = [] } = useStore()
  const userId = user?.id
  const isSeeker = user?.role === "seeker"
  const authSession = actions.getAuthSessionVersion()

  const requestScope = useRef(0)
  const jobRequestRef = useRef(0)
  const cvRequestRef = useRef(0)
  const contextRequestRef = useRef(0)
  const contextAbortRef = useRef<AbortController | null>(null)
  const applyRequestRef = useRef(0)
  const applyLockRef = useRef(false)

  // Public Job Detail & Shifts state (loaded strictly from GET /api/jobs/{id})
  const [jobDetail, setJobDetail] = useState<PublicJobDetailDto | null>(null)
  const [loadingJob, setLoadingJob] = useState(true)
  const [jobNotFound, setJobNotFound] = useState(false)
  const [jobLoadError, setJobLoadError] = useState("")
  const [similarJobs, setSimilarJobs] = useState<JobSummaryDto[]>([])
  const relatedCategoryId = jobDetail?.id === id ? jobDetail.categoryId : undefined

  useEffect(() => {
    setSimilarJobs([])
    if (!relatedCategoryId) return

    let active = true
    void jobsApi
      .getJobs({ categoryId: relatedCategoryId, page: 1, pageSize: 4 })
      .then(({ items }) => {
        if (active) setSimilarJobs(items.filter((job) => job.id !== id).slice(0, 3))
      })
      .catch(() => {
        if (active) setSimilarJobs([])
      })
    return () => {
      active = false
    }
  }, [id, relatedCategoryId])

  const [modal, setModal] = useState<null | "apply" | "report">(null)
  const [selectedShiftId, setSelectedShiftId] = useState<number | null>(null)
  const [myApps, setMyApps] = useState<ApplicationSummaryDto[]>([])
  const [loadingApplications, setLoadingApplications] = useState(true)
  const [applicationsError, setApplicationsError] = useState("")
  const [applicationsReadyKey, setApplicationsReadyKey] = useState("")
  const contextKey = `${authSession}:${userId ?? ""}:${id}`
  const seekerContextReady = isSeeker && applicationsReadyKey === contextKey

  // Optional CV attachment & Cover Note states
  const [currentCv, setCurrentCv] = useState<CurrentCvDto | null>(null)
  const [loadingCv, setLoadingCv] = useState(false)
  const [cvLoadError, setCvLoadError] = useState("")
  const [confirmApplyWithoutCvOnError, setConfirmApplyWithoutCvOnError] = useState(false)
  const [attachCv, setAttachCv] = useState(false)
  const [aiConsent, setAiConsent] = useState(false)
  const [note, setNote] = useState("")
  const [submittingApply, setSubmittingApply] = useState(false)

  const [reason, setReason] = useState<string>(JOB_REPORT_OPTIONS[0].id)
  const [detail, setDetail] = useState("")
  const [reportEvidenceUrls, setReportEvidenceUrls] = useState<string[]>([])
  const [uploadingReportEvidence, setUploadingReportEvidence] = useState(false)
  const [submittingReport, setSubmittingReport] = useState(false)
  const reportOtherInputRef = useRef<HTMLTextAreaElement>(null)
  const [err, setErr] = useState("")

  const openReportModal = () => {
    setErr("")
    setReason(JOB_REPORT_OPTIONS[0].id)
    setDetail("")
    setReportEvidenceUrls([])
    setUploadingReportEvidence(false)
    setModal("report")
  }
  const [done, setDone] = useState("")
  const [doneKind, setDoneKind] = useState<"apply" | "report">("apply")
  // Ca 2 đang chờ ghép, đến từ "Ứng tuyển ca 2" trên bản đồ.
  const [pendingPair, setPendingPair] = useState<PendingShiftPair | null>(null)
  const [afterApply, setAfterApply] = useState<AppliedShift | null>(null)
  const [pairResult, setPairResult] = useState<{ linked: boolean; detail?: string } | null>(null)
  const [linkingPair, setLinkingPair] = useState(false)

  const isOwnJob = Boolean(
    user?.id &&
      jobDetail?.recruiter?.id &&
      user.id.toLowerCase() === jobDetail.recruiter.id.toLowerCase(),
  )

  const isProjectJob = normalizeJobType(jobDetail?.jobType) === 3
  const isRecurringJob = normalizeJobType(jobDetail?.jobType) === 2
  const shifts: JobShiftOptionDto[] = useMemo(() => isRecurringJob ? (jobDetail?.recurringShifts ?? []).map(r=>({id:r.id,workDate:r.startDate,startTime:r.startTime,endTime:r.endTime,vacancies:r.vacancies,remainingVacancies:r.availableVacancies})) : jobDetail?.shifts ?? [], [jobDetail,isRecurringJob])

  const isCurrentRequest = useCallback(
    (scope: number) => requestScope.current === scope && actions.isCurrentUser(userId) &&
      actions.getAuthSessionVersion() === authSession,
    [userId, authSession],
  )

  const loadJobDetail = useCallback(async () => {
    const scope = requestScope.current
    const reqId = ++jobRequestRef.current
    setLoadingJob(true)
    setJobNotFound(false)
    setJobLoadError("")

    try {
      const detailDto = await applicationsApi.getPublicJobDetail(id)
      if (requestScope.current !== scope || jobRequestRef.current !== reqId) return

      setJobDetail(detailDto)
      const serverShifts = detailDto.shifts
      if (serverShifts.length > 0) {
        setSelectedShiftId((prev) =>
          prev !== null && serverShifts.some((s) => s.id === prev) ? prev : serverShifts[0].id,
        )
      } else {
        setSelectedShiftId(null)
      }
    } catch (error) {
      if (requestScope.current !== scope || jobRequestRef.current !== reqId) return
      setJobDetail(null)
      setSelectedShiftId(null)
      if (isJobNotFoundError(error)) {
        setJobNotFound(true)
      } else {
        setJobLoadError(getApplicationErrorMessage(error))
      }
    } finally {
      if (requestScope.current === scope && jobRequestRef.current === reqId) {
        setLoadingJob(false)
      }
    }
  }, [id])

  const loadCurrentCvOnly = useCallback(async () => {
    if (!userId || !isSeeker || !actions.isCurrentUser(userId)) {
      setCurrentCv(null)
      setCvLoadError("")
      setConfirmApplyWithoutCvOnError(false)
      setAttachCv(false)
      setLoadingCv(false)
      return
    }
    const scope = requestScope.current
    const reqId = ++cvRequestRef.current
    setLoadingCv(true)
    setCvLoadError("")

    try {
      const cv = await jobSeekersApi.getCurrentCv()
      if (!isCurrentRequest(scope) || cvRequestRef.current !== reqId) return
      setCurrentCv(cv)
      setCvLoadError("")
      setConfirmApplyWithoutCvOnError(false)
      setAttachCv(Boolean(cv))
    } catch (error) {
      if (!isCurrentRequest(scope) || cvRequestRef.current !== reqId) return
      setCurrentCv(null)
      setAttachCv(false)
      setConfirmApplyWithoutCvOnError(false)
      if (isCvNotFoundError(error)) {
        setCvLoadError("")
      } else {
        setCvLoadError(
          getApplicationErrorMessage(error) ||
            "Không thể kiểm tra CV hiện hành của bạn do lỗi kết nối máy chủ.",
        )
      }
    } finally {
      if (isCurrentRequest(scope) && cvRequestRef.current === reqId) {
        setLoadingCv(false)
      }
    }
  }, [isCurrentRequest, isSeeker, userId])

  const loadMyApplications = useCallback(async () => {
    contextAbortRef.current?.abort()
    const controller = new AbortController()
    contextAbortRef.current = controller
    const request = ++contextRequestRef.current
    if (!userId || !isSeeker || !actions.isCurrentUser(userId)) {
      setMyApps([])
      setApplicationsReadyKey("")
      setLoadingApplications(false)
      setApplicationsError("")
      return
    }
    const scope = requestScope.current
    const current = () => isCurrentRequest(scope) && request === contextRequestRef.current && !controller.signal.aborted
    setLoadingApplications(true)
    setApplicationsReadyKey("")
    setApplicationsError("")
    setMyApps([])
    try {
      const items = await applicationsApi.getApplicationsForJob(id, controller.signal)
      if (!current()) return
      setMyApps(items)
      setApplicationsReadyKey(contextKey)
    } catch (error) {
      if (!current()) return
      setApplicationsError(getApplicationErrorMessage(error))
    } finally {
      if (current()) setLoadingApplications(false)
    }
  }, [contextKey, id, isCurrentRequest, isSeeker, userId])

  const loadSeekerContext = useCallback(async () => {
    await Promise.all([loadMyApplications(), loadCurrentCvOnly()])
  }, [loadMyApplications, loadCurrentCvOnly])

  useEffect(() => {
    requestScope.current += 1
    jobRequestRef.current += 1
    cvRequestRef.current += 1
    contextRequestRef.current += 1
    applyRequestRef.current += 1
    applyLockRef.current = false
    setSubmittingApply(false)
    setNote("")
    setAiConsent(false)
    setConfirmApplyWithoutCvOnError(false)
    setReason("")
    setDetail("")
    setDone("")
    setAfterApply(null)
    setErr("")
    setModal(null)
    setJobDetail(null)
    setSelectedShiftId(null)
    setMyApps([])
    setApplicationsReadyKey("")
    void loadJobDetail()
    void loadSeekerContext()
    return () => {
      requestScope.current += 1
      contextAbortRef.current?.abort()
    }
  }, [id, userId, loadJobDetail, loadSeekerContext])

  useEffect(() => {
    const pair = readPendingShiftPair(userId)
    setPendingPair(pair && pair.secondJobId === id ? pair : null)
    setPairResult(null)
  }, [id, userId])

  // Map applications by jobTimeSlotId for Per-shift Uniqueness
  const appliedByShiftId = useMemo(() => {
    const map = new Map<number, ApplicationSummaryDto>()
    const shiftIds = new Set(shifts.map((s) => s.id))
    for (const app of myApps) {
      if (app.jobId === id || shiftIds.has(app.jobTimeSlotId ?? -1)) {
        map.set(isRecurringJob ? app.jobRecurringShiftId ?? -1 : app.jobTimeSlotId ?? -1, app)
      }
    }
    return map
  }, [id, myApps, shifts,isRecurringJob])

  const availableShiftsForApply = useMemo(
    () => shifts.filter((s) => !appliedByShiftId.has(s.id) && s.remainingVacancies > 0),
    [appliedByShiftId, shifts],
  )

  const allShiftsApplied = isProjectJob ? myApps.some(a=>a.jobId===id) : shifts.length > 0 && shifts.every((s) => appliedByShiftId.has(s.id))
  const projectUnavailable = allShiftsApplied || (jobDetail?.remainingVacancies ?? 0)<=0

  const daysRemaining = useMemo(() => {
    if (!jobDetail?.expiredAtUtc) return null
    try {
      const deadline = new Date(jobDetail.expiredAtUtc).getTime()
      const now = Date.now()
      const diffMs = deadline - now
      const diffDays = Math.ceil(diffMs / (1000 * 60 * 60 * 24))
      if (diffDays < 0) return "đã hết hạn"
      if (diffDays === 0) return "hết hạn hôm nay"
      return `còn ${diffDays} ngày`
    } catch {
      return null
    }
  }, [jobDetail?.expiredAtUtc])

  const shiftDisplayText = useMemo(() => {
    if (isProjectJob) return "Theo tiến độ dự án"
    if (isRecurringJob) return "Lịch định kỳ tuần"
    if (shifts.length === 0) return "Chưa mở ca"
    if (shifts.length === 1) {
      return `${shifts[0].startTime.slice(0, 5)} - ${shifts[0].endTime.slice(0, 5)}`
    }
    return `${shifts.length} ca làm việc`
  }, [shifts, isProjectJob, isRecurringJob])

  const shiftSubText = useMemo(() => {
    if (isProjectJob) return jobDetail?.deadline ? `Hạn: ${formatWorkDateVi(jobDetail.deadline)}` : "Khoán việc dự án"
    if (isRecurringJob) return "Cố định trong tuần"
    if (shifts.length === 0) return "Đang cập nhật"
    if (shifts.length === 1) {
      return `Ngày ${formatWorkDateVi(shifts[0].workDate)}`
    }
    return "Đăng ký theo ca"
  }, [shifts, isProjectJob, isRecurringJob, jobDetail?.deadline])

  if (loadingJob && !jobDetail) {
    return (
      <div className="min-h-[60vh] flex flex-col items-center justify-center px-5 py-24 text-center" role="status">
        <div className="size-12 animate-spin rounded-full border-4 border-brand border-t-transparent" />
        <h1 className="mt-5 font-display text-xl font-bold text-navy">
          Đang tải thông tin tin tuyển dụng...
        </h1>
        <p className="mt-2 text-sm text-ink-soft">
          Hệ thống đang đồng bộ chi tiết công việc và danh sách ca làm việc thực tế từ máy chủ.
        </p>
      </div>
    )
  }

  if (jobNotFound) {
    return (
      <div className="min-h-[60vh] flex flex-col items-center justify-center px-5 py-24 text-center">
        <div className="grid size-16 place-items-center rounded-3xl bg-snow text-ink-soft">
          <svg className="size-8" fill="none" stroke="currentColor" viewBox="0 0 24 24">
            <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.8} d="M21 21l-6-6m2-5a7 7 0 11-14 0 7 7 0 0114 0z" />
          </svg>
        </div>
        <h1 className="mt-4 font-display text-2xl font-bold text-navy">Không tìm thấy tin tuyển dụng</h1>
        <p className="mt-2 text-sm text-ink-soft">Tin này có thể đã hết hạn hoặc bị gỡ bỏ khỏi hệ thống.</p>
        <a href="/jobs" className={`${linkBtn()} mt-6 inline-block`}>
          Quay lại danh sách việc làm
        </a>
      </div>
    )
  }

  if (jobLoadError && !jobDetail) {
    return (
      <div className="min-h-[60vh] flex flex-col items-center justify-center px-5 py-24 text-center" role="alert">
        <h1 className="font-display text-2xl font-bold text-navy">
          Không thể tải thông tin tin tuyển dụng
        </h1>
        <p className="mt-3 text-sm text-danger">{jobLoadError}</p>
        <div className="mt-6 flex flex-wrap justify-center gap-3">
          <Button type="button" onClick={() => void loadJobDetail()}>
            Thử lại tải dữ liệu
          </Button>
          <a href="/jobs" className={linkBtn("ghost")}>
            Quay lại danh sách
          </a>
        </div>
      </div>
    )
  }

  if (!jobDetail) return null

  const jobTitle = jobDetail.title || `Tin tuyển dụng #${jobDetail.id}`
  const companyName = jobDetail.recruiter.companyName || "Nhà tuyển dụng CampusJob"
  const recruiterProfileHref = `/recruiters/${encodeURIComponent(jobDetail.recruiter.id)}`
  const isRecruiterVerified = Boolean(jobDetail.recruiter.isVerified)
  const verificationBadgeLabel =
    jobDetail.recruiter.verificationBadgeLabel || "Đã xác minh"
  const companyTagline = jobDetail.categoryName || "Đối tác tuyển dụng trên CampusJob"
  const jobAddress =
    jobDetail.address || jobDetail.recruiter.companyAddress || "Chưa cập nhật địa chỉ cụ thể"
  const isCoordinateAddress = /^\s*Vị trí\s*\(/i.test(jobAddress)
  const districtLabel = isCoordinateAddress
    ? "Đã ghim trên bản đồ"
    : jobAddress.split(",")[0]?.trim() || "Khu vực làm việc"
  const salaryLabel = formatShiftSalaryVi(
    jobDetail.salaryPerHour,
    (jobDetail as any).salaryType,
    jobTitle,
  )
  const isRemoteJob = Boolean(
    (jobDetail as any).isRemote ||
      jobAddress.toLowerCase().includes("online") ||
      jobAddress.toLowerCase().includes("trực tuyến"),
  )
  // Chỉ khách và ứng viên, việc có chỗ làm cụ thể và có ca mới tính được đường đi.
  const canCheckJourney = Boolean(
    (!userId || isSeeker) && !isRemoteJob && !isProjectJob && jobDetail.latitude && jobDetail.longitude,
  )
  const deadlineLabel = jobDetail.expiredAtUtc
    ? formatWorkDateVi(jobDetail.expiredAtUtc)
    : "Đang mở nhận hồ sơ"

  const totalSlots = isProjectJob
    ? Math.max(0, jobDetail.vacancies ?? 0)
    : shifts.reduce((sum, s) => sum + Math.max(0, s.vacancies), 0)
  const totalRemainingSlots = isProjectJob
    ? Math.max(0, jobDetail.remainingVacancies ?? 0)
    : shifts.reduce(
        (sum, s) => sum + Math.max(0, s.remainingVacancies),
        0,
      )

  const descriptionItems = splitLines(jobDetail.description, [
    "Thực hiện công việc theo phân công ca làm việc của quản lý.",
  ])

  const requirementItems = splitLines(jobDetail.requirements)

  const companyInitials = extractNameInitials(companyName, {
    position: "first",
    fallback: "CJ",
  })

  const share = () => {
    navigator.clipboard?.writeText(window.location.href).catch(() => {})
    setCopied(true)
    setTimeout(() => setCopied(false), 1800)
  }

  const gate = `/login?next=job/${jobDetail.id}`
  const isSaved = Boolean(
    user && (
      saved?.includes(jobDetail.id) ||
      (Boolean(jobDetail.isSaved) && !removedSavedIds?.includes(jobDetail.id))
    )
  )

  const openApplyModal = (preferredShiftId?: number) => {
    if (!seekerContextReady || loadingApplications) return
    setErr("")
    setDone("")
    const wantedShiftId = preferredShiftId ?? (pendingPair ? shiftIdFromRef(pendingPair.secondShiftRef) : undefined)
    if (
      wantedShiftId &&
      shifts.some((s) => s.id === wantedShiftId && s.remainingVacancies > 0) &&
      !appliedByShiftId.has(wantedShiftId)
    ) {
      setSelectedShiftId(wantedShiftId)
    } else if (availableShiftsForApply.length > 0) {
      setSelectedShiftId(availableShiftsForApply[0].id)
    } else {
      setSelectedShiftId(null)
    }
    setAiConsent(false)
    setModal("apply")
  }

  const close = () => {
    if (submittingApply || submittingReport || uploadingReportEvidence) return
    setModal(null)
    setErr("")
    setReportEvidenceUrls([])
  }

  const canSubmitApply =
    seekerContextReady &&
    !submittingApply &&
    !loadingJob &&
    !jobLoadError &&
    !loadingCv &&
    (isProjectJob ? !projectUnavailable : (shifts.length > 0 &&
    availableShiftsForApply.length > 0 &&
    selectedShiftId !== null &&
    selectedShiftId > 0 &&
    shifts.some((s) => s.id === selectedShiftId && s.remainingVacancies > 0) &&
    !appliedByShiftId.has(selectedShiftId))) &&
    (!cvLoadError || confirmApplyWithoutCvOnError)

  const submitApply = async () => {
    if (applyLockRef.current || submittingApply) return
    setErr("")

    if (!seekerContextReady || loadingApplications) {
      setErr("Chưa xác nhận đầy đủ các đơn đã nộp. Vui lòng tải lại trước khi ứng tuyển.")
      return
    }

    if (loadingJob || jobLoadError || (isProjectJob ? projectUnavailable : shifts.length === 0)) {
      setErr("Chưa tải được danh sách ca làm việc hợp lệ. Vui lòng thử tải lại trước khi gửi đơn.")
      return
    }
    if (!isProjectJob && (
      !selectedShiftId ||
      selectedShiftId <= 0 ||
      !shifts.some((s) => s.id === selectedShiftId)
    )) {
      setErr("Vui lòng chọn một ca làm việc hợp lệ.")
      return
    }
    if (!isProjectJob && selectedShiftId !== null && appliedByShiftId.has(selectedShiftId)) {
      setErr("Bạn đã ứng tuyển vào ca làm việc này rồi. Vui lòng chọn một ca khác.")
      return
    }
    if (loadingCv) {
      setErr("Hệ thống đang kiểm tra CV hiện hành của bạn, vui lòng chờ giây lát.")
      return
    }
    if (cvLoadError && !confirmApplyWithoutCvOnError) {
      setErr(
        "Không thể kiểm tra CV hiện tại của bạn. Vui lòng bấm 'Thử lại tải CV' hoặc tích xác nhận gửi đơn không kèm CV.",
      )
      return
    }
    if (note.length > MAX_COVER_NOTE_LENGTH) {
      setErr(`Lời nhắn gửi nhà tuyển dụng không được vượt quá ${MAX_COVER_NOTE_LENGTH} ký tự.`)
      return
    }

    const scope = requestScope.current
    const applyReqId = ++applyRequestRef.current
    applyLockRef.current = true
    setSubmittingApply(true)

    try {
      const createdId = await applicationsApi.applyForShift({
        jobId: jobDetail.id,
        jobTimeSlotId: isProjectJob || isRecurringJob ? null : selectedShiftId,
        jobRecurringShiftId: isRecurringJob ? selectedShiftId : null,
        coverNote: note.trim() ? note.trim() : null,
        attachCurrentCv: Boolean(currentCv && attachCv && !cvLoadError),
        aiScreeningConsent: aiConsent && jobDetail.candidateCriteria.length > 0,
      })
      if (!isCurrentRequest(scope) || applyRequestRef.current !== applyReqId) return

      setModal(null)
      setNote("")
      setDoneKind("apply")
      setDone(
        `Đã gửi đơn ứng tuyển #${createdId} cho công việc này ở trạng thái Đang chờ duyệt.`,
      )
      const appliedRef = `${isRecurringJob ? "recurring" : "slot"}:${selectedShiftId}`
      const secondOfPair = pendingPair && !isProjectJob && appliedRef === pendingPair.secondShiftRef ? pendingPair : null
      const shift = isProjectJob ? undefined : shifts.find((item) => item.id === selectedShiftId)
      if (shift && (canCheckJourney || secondOfPair)) {
        const group = isRecurringJob ? jobDetail.recurringShifts?.find((item) => item.id === selectedShiftId) : null
        const start = shift.startTime.slice(0, 5)
        setAfterApply({
          jobId: jobDetail.id,
          shiftRef: appliedRef,
          date: upcomingWorkDate({
            startTime: start,
            workDate: shift.workDate,
            recurring: group ? { startDate: group.startDate, endDate: group.endDate, daysOfWeek: group.daysOfWeek } : null,
          }),
          start,
          end: shift.endTime.slice(0, 5),
          pair: secondOfPair,
        })
      }
      if (secondOfPair) {
        await linkPair({ ...secondOfPair, secondaryApplicationId: createdId })
      }
      await Promise.all([loadSeekerContext(), loadJobDetail()])
    } catch (error) {
      if (!isCurrentRequest(scope) || applyRequestRef.current !== applyReqId) return
      setErr(getApplicationErrorMessage(error))
      void loadSeekerContext()
      void loadJobDetail()
    } finally {
      if (isCurrentRequest(scope) && applyRequestRef.current === applyReqId) {
        applyLockRef.current = false
        setSubmittingApply(false)
      }
    }
  }

  /** Lỗi ghép không làm hỏng kết quả ứng tuyển; giữ thông tin chờ để thử lại. */
  const linkPair = async (pair: PendingShiftPair) => {
    if (!pair.secondaryApplicationId) return
    const scope = requestScope.current
    setLinkingPair(true)
    try {
      await shiftPairsApi.create({
        primaryApplicationId: pair.primaryApplicationId,
        secondaryApplicationId: pair.secondaryApplicationId,
        restMinutes: pair.restMinutes,
        primaryLeaveAtLocal: pair.primaryLeaveAtLocal,
        secondaryLeaveAtLocal: pair.secondaryLeaveAtLocal,
      })
      clearPendingShiftPair()
      if (!isCurrentRequest(scope)) return
      setPendingPair(null)
      setPairResult({ linked: true })
    } catch (error) {
      savePendingShiftPair(pair)
      if (!isCurrentRequest(scope)) return
      setPendingPair(pair)
      setPairResult({ linked: false, detail: getApplicationErrorMessage(error) })
    } finally {
      if (isCurrentRequest(scope)) setLinkingPair(false)
    }
  }

  const dropPair = () => {
    clearPendingShiftPair()
    setPendingPair(null)
    setPairResult(null)
  }

  // Trong hộp ứng tuyển, chỉ ghép khi ca đang chọn đúng là ca đã gợi ý.
  const pairShiftMismatch = modal === "apply" && !isProjectJob && selectedShiftId !== null &&
    `${isRecurringJob ? "recurring" : "slot"}:${selectedShiftId}` !== pendingPair?.secondShiftRef

  const pairBanner = (pendingPair || pairResult?.linked) && (
    <div
      data-testid="pending-pair-banner"
      role="status"
      className="mt-3 rounded-2xl border border-brand/30 bg-sky p-3 text-xs font-semibold text-navy"
    >
      {!pendingPair ? (
        <p>Đã ghép hai ca. Lời nhắc và thông báo sẽ tính cả cặp.</p>
      ) : pendingPair.secondaryApplicationId ? (
        <>
          <p>Đã ứng tuyển, nhưng chưa ghép được hai ca. Thử lại.</p>
          {pairResult?.detail && <p className="mt-1 text-danger">{pairResult.detail}</p>}
          <div className="mt-2 flex gap-3">
            <button type="button" disabled={linkingPair} onClick={() => void linkPair(pendingPair)} className="cursor-pointer text-brand underline disabled:opacity-50">
              Thử ghép lại
            </button>
            <button type="button" onClick={dropPair} className="cursor-pointer text-ink-soft underline">
              Không ghép
            </button>
          </div>
        </>
      ) : (
        <div className="flex flex-wrap items-center justify-between gap-2">
          <p>
            {pairShiftMismatch
              ? "Ca đang chọn không phải ca đã gợi ý nên sẽ không được ghép."
              : `Ca 2, ghép với '${pendingPair.primaryTitle}'`}
          </p>
          <button type="button" onClick={dropPair} className="cursor-pointer text-ink-soft underline">
            Không ghép
          </button>
        </div>
      )}
    </div>
  )

  const submitReport = async () => {
    if (submittingReport) return
    if (!reason) return setErr("Vui lòng chọn lý do báo cáo.")
    if (reason === "Lý do khác" && !detail.trim()) {
      return setErr("Vui lòng nhập mô tả lý do cụ thể khi chọn 'Lý do khác'.")
    }
    if (isOwnJob) {
      return setErr("Bạn không thể báo cáo tin tuyển dụng của chính mình.")
    }
    const trimmedDetail = detail.trim()
    const combinedReason =
      reason === "Lý do khác"
        ? `Lý do khác: ${trimmedDetail}`
        : trimmedDetail
          ? `${reason}: ${trimmedDetail}`
          : reason
    if (combinedReason.length > 1000) {
      return setErr("Nội dung báo cáo không được vượt quá 1000 ký tự.")
    }
    if (uploadingReportEvidence) {
      return setErr("Vui lòng đợi ảnh bằng chứng tải lên hoàn tất.")
    }

    setErr("")
    setSubmittingReport(true)
    try {
      await recruitersApi.createReport({
        targetType: "JOB",
        targetId: String(jobDetail.id),
        reason: combinedReason,
        evidenceImageUrls: reportEvidenceUrls,
      })
      setModal(null)
      setReason("")
      setDetail("")
      setReportEvidenceUrls([])
      setDoneKind("report")
      setDone("Cảm ơn bạn, báo cáo vi phạm đã được gửi tới Quản trị viên để xem xét.")
    } catch (error) {
      setErr(getErrorMessage(error) || "Không thể gửi báo cáo vi phạm. Vui lòng thử lại.")
    } finally {
      setSubmittingReport(false)
    }
  }

  const jumpToShiftsTab = () => {
    const el = document.getElementById("section-shifts")
    if (el) {
      el.scrollIntoView({ behavior: "smooth", block: "start" })
    }
  }

  return (
    <div className="min-h-screen overflow-x-hidden bg-[#f4f7fc] pb-14 pt-4 text-ink">
      <div className="mx-auto max-w-7xl px-4 sm:px-6 lg:px-8">
        {/* 1. Breadcrumb navigation */}
        <nav className="flex flex-wrap items-center gap-2 min-w-0 text-xs sm:text-sm text-gray-500 py-2">
          <a
            href="/jobs"
            className="font-medium hover:text-brand transition"
          >
            Tìm việc
          </a>
          <span>&gt;</span>
          <a
            href={`/jobs?category=${jobDetail.categoryId}&cat=${encodeURIComponent(jobDetail.categoryName || "")}`}
            className="hover:text-brand font-medium transition cursor-pointer"
          >
            {jobDetail.categoryName}
          </a>
          <span>&gt;</span>
          <span className="font-semibold text-gray-800 truncate max-w-xs sm:max-w-md">
            {jobTitle}
          </span>
        </nav>

        {afterApply && (
          <AfterApplyCard
            applied={afterApply}
            jobTitle={jobTitle}
            pairNotice={afterApply.pair ? pairBanner : null}
            onDismiss={() => setAfterApply(null)}
          />
        )}

        {isSeeker && (loadingApplications || applicationsError) && (
          <div role={applicationsError ? "alert" : "status"} className={`mt-3 flex flex-wrap items-center justify-between gap-3 rounded-2xl px-4 py-3 text-sm ${applicationsError ? "bg-danger/10 text-danger" : "bg-sky text-navy"}`}>
            <span>{applicationsError || "Đang kiểm tra đầy đủ các đơn đã nộp cho tin này..."}</span>
            {applicationsError && (
              <button type="button" onClick={() => void loadMyApplications()} className="font-semibold underline cursor-pointer">
                Thử lại kiểm tra đơn đã nộp
              </button>
            )}
          </div>
        )}

        {jobLoadError && (
          <div
            role="alert"
            className="mt-3 flex flex-wrap items-center justify-between gap-3 rounded-2xl bg-danger/10 px-4 py-3 text-sm font-medium text-danger"
          >
            <span>{jobLoadError}</span>
            <button
              type="button"
              onClick={() => void loadJobDetail()}
              className="font-semibold underline cursor-pointer"
            >
              Thử lại tải dữ liệu
            </button>
          </div>
        )}

        {/* 2. Top Main Hero Card */}
        <div className="mt-3 rounded-3xl border border-[#e5edf8] bg-white p-6 sm:p-7 shadow-xs">
          <div className="flex flex-col sm:flex-row items-start justify-between gap-5">
            <div className="flex items-start gap-4 sm:gap-5 min-w-0 flex-1">
              {/* Company Logo / Avatar */}
              <a href={recruiterProfileHref} aria-label={`Xem hồ sơ ${companyName}`} className="shrink-0 rounded-2xl transition-shadow hover:ring-2 hover:ring-brand/25">
                {jobDetail.recruiter.avatarUrl ? (
                  <img
                    src={jobDetail.recruiter.avatarUrl}
                    alt=""
                    className="size-16 rounded-2xl border border-gray-100 object-cover shadow-xs sm:size-20"
                  />
                ) : (
                  <div aria-hidden="true" className="grid size-16 place-items-center rounded-2xl bg-gradient-to-br from-emerald-600 via-teal-600 to-green-700 font-display text-xl font-bold text-white shadow-xs sm:size-20 sm:text-2xl">
                    {companyInitials}
                  </div>
                )}
              </a>

              {/* Title & Metadata */}
              <div className="min-w-0 flex-1">
                <h1 className="font-display text-xl sm:text-2xl lg:text-[26px] font-bold leading-tight text-gray-900 tracking-tight">
                  {jobTitle}
                </h1>

                <div className="mt-1.5 flex items-center gap-1.5 text-sm text-gray-600">
                  <a href={recruiterProfileHref} className="font-semibold text-brand underline-offset-4 hover:underline [overflow-wrap:anywhere]">{companyName}</a>
                  {isRecruiterVerified && (
                    <span
                      className="inline-flex size-4 items-center justify-center rounded-full bg-blue-600 text-[10px] font-bold text-white shadow-2xs"
                      title={verificationBadgeLabel}
                    >
                      ✓
                    </span>
                  )}
                </div>

                {/* Badges row */}
                <div className="mt-3 flex flex-wrap items-center gap-2">
                  {isRecruiterVerified && (
                    <span
                      className="inline-flex items-center gap-1 rounded-full bg-emerald-50 border border-emerald-200 px-3 py-1 text-xs font-semibold text-emerald-700"
                      title="Thông tin định danh/pháp nhân và kênh liên hệ đã được Manager CampusJob thẩm định thủ công."
                    >
                      <span className="text-[11px] font-bold">✓</span>
                      <span>{verificationBadgeLabel}</span>
                    </span>
                  )}
                  {jobDetail.urgent && (
                    <span className="inline-flex items-center gap-1.5 rounded-full bg-[#fff1f2] border border-[#ffe4e6] px-3 py-1 text-xs font-bold text-[#e11d48]">
                      <span className="size-1.5 rounded-full bg-rose-500 animate-pulse" />
                      Tuyển gấp
                    </span>
                  )}
                  {isProjectJob ? (
                    <span className="inline-flex items-center rounded-full bg-indigo-50 border border-indigo-200 px-3 py-1 text-xs font-bold text-indigo-700">
                      Dự án / Freelance
                    </span>
                  ) : isRecurringJob ? (
                    <span className="inline-flex items-center rounded-full bg-purple-50 border border-purple-200 px-3 py-1 text-xs font-bold text-purple-700">
                      Part-time định kỳ
                    </span>
                  ) : (
                    <span className="inline-flex items-center rounded-full bg-sky-50 border border-sky-200 px-3 py-1 text-xs font-bold text-sky-700">
                      Theo ca cụ thể
                    </span>
                  )}
                  {isRemoteJob && (
                    <span className="inline-flex items-center rounded-full bg-emerald-50 border border-emerald-200 px-3 py-1 text-xs font-bold text-emerald-700">
                      Online / Từ xa
                    </span>
                  )}
                  <a
                    href={`/jobs?category=${jobDetail.categoryId}&cat=${encodeURIComponent(jobDetail.categoryName || "")}`}
                    className="inline-flex items-center rounded-full bg-[#eff6ff] border border-[#dbeafe] px-3 py-1 text-xs font-semibold text-[#2563eb] hover:bg-[#dbeafe] hover:border-[#bfdbfe] transition cursor-pointer"
                    title={`Lọc tất cả việc làm ngành ${jobDetail.categoryName}`}
                  >
                    {jobDetail.categoryName || "Part-time"}
                  </a>
                  <span className="inline-flex items-center rounded-full bg-[#f0fdf4] border border-[#dcfce7] px-3 py-1 text-xs font-semibold text-[#16a34a]">
                    Còn {totalRemainingSlots} vị trí
                  </span>
                </div>
              </div>
            </div>

            {/* Action buttons (Lưu tin & Chia sẻ) */}
            <div className="flex items-center gap-2 self-start shrink-0">
              {user ? (
                <button
                  type="button"
                  onClick={() => actions.toggleSave(jobDetail.id, isSaved)}
                  aria-pressed={isSaved}
                  className={`inline-flex items-center gap-1.5 rounded-full border px-4 py-2 text-xs font-semibold transition cursor-pointer ${
                    isSaved
                      ? "border-rose-300 bg-rose-50 text-rose-600"
                      : "border-gray-200 bg-white text-gray-700 hover:border-gray-300 hover:bg-gray-50"
                  }`}
                >
                  <svg className="size-3.5" fill={isSaved ? "currentColor" : "none"} stroke="currentColor" viewBox="0 0 24 24">
                    <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M4.318 6.318a4.5 4.5 0 000 6.364L12 20.364l7.682-7.682a4.5 4.5 0 00-6.364-6.364L12 7.636l-1.318-1.318a4.5 4.5 0 00-6.364 0z" />
                  </svg>
                  <span>{isSaved ? "Đã lưu" : "Lưu tin"}</span>
                </button>
              ) : (
                <a
                  href={gate}
                  className="inline-flex items-center gap-1.5 rounded-full border border-gray-200 bg-white px-4 py-2 text-xs font-semibold text-gray-700 hover:border-gray-300 hover:bg-gray-50 transition"
                >
                  <svg className="size-3.5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                    <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M4.318 6.318a4.5 4.5 0 000 6.364L12 20.364l7.682-7.682a4.5 4.5 0 00-6.364-6.364L12 7.636l-1.318-1.318a4.5 4.5 0 00-6.364 0z" />
                  </svg>
                  <span>Lưu tin</span>
                </a>
              )}

              <button
                type="button"
                onClick={share}
                className="inline-flex items-center gap-1.5 rounded-full border border-gray-200 bg-white px-4 py-2 text-xs font-semibold text-gray-700 hover:border-gray-300 hover:bg-gray-50 transition cursor-pointer"
              >
                <svg className="size-3.5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                  <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M8.684 13.342C8.886 12.938 9 12.482 9 12c0-.482-.114-.938-.316-1.342m0 2.684a3 3 0 110-2.684m0 2.684l6.632 3.316m-6.632-6l6.632-3.316m0 0a3 3 0 105.367-2.684 3 3 0 00-5.367 2.684zm0 9.316a3 3 0 105.368 2.684 3 3 0 00-5.368-2.684z" />
                </svg>
                <span>{copied ? "Đã sao chép" : "Chia sẻ"}</span>
              </button>
            </div>
          </div>

          {/* 4-column overview row inside top card */}
          <div className="mt-6 grid grid-cols-2 sm:grid-cols-4 gap-3 sm:gap-4 border-t border-gray-100 pt-5">
            {/* 1. Mức lương */}
            <div className="flex items-center gap-2.5 sm:gap-3 min-w-0">
              <div className="grid size-10 shrink-0 place-items-center rounded-xl bg-emerald-50 text-emerald-600">
                <svg className="size-5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                  <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.8} d="M12 8c-1.657 0-3 .895-3 2s1.343 2 3 2 3 .895 3 2-1.343 2-3 2m0-8c1.11 0 2.08.402 2.599 1M12 8V7m0 1v8m0 0v1m0-1c-1.11 0-2.08-.402-2.599-1M21 12a9 9 0 11-18 0 9 9 0 0118 0z" />
                </svg>
              </div>
              <div className="min-w-0">
                <p className="text-xs text-gray-500 font-medium">Mức lương</p>
                <p className="font-bold text-emerald-600 text-sm sm:text-base leading-tight mt-0.5 break-words">
                  {salaryLabel}
                </p>
              </div>
            </div>

            {/* 2. Địa điểm */}
            <div className="flex items-center gap-2.5 sm:gap-3 min-w-0">
              <div className="grid size-10 shrink-0 place-items-center rounded-xl bg-blue-50 text-blue-600">
                <svg className="size-5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                  <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.8} d="M17.657 16.657L13.414 20.9a1.998 1.998 0 01-2.827 0l-4.244-4.243a8 8 0 1111.314 0z" />
                  <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.8} d="M15 11a3 3 0 11-6 0 3 3 0 016 0z" />
                </svg>
              </div>
              <div className="min-w-0">
                <p className="text-xs text-gray-500 font-medium">
                  {isRemoteJob ? "Nơi làm việc" : "Địa điểm"}
                </p>
                <p className="font-bold text-gray-900 text-sm sm:text-base leading-tight mt-0.5 truncate">
                  {isRemoteJob ? "Online / Từ xa" : districtLabel}
                </p>
              </div>
            </div>

            {/* 3. Ca làm */}
            <div className="flex items-center gap-2.5 sm:gap-3 min-w-0">
              <div className="grid size-10 shrink-0 place-items-center rounded-xl bg-amber-50 text-amber-600">
                <svg className="size-5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                  <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.8} d="M8 7V3m8 4V3m-9 8h10M5 21h14a2 2 0 002-2V7a2 2 0 00-2-2H5a2 2 0 00-2 2v12a2 2 0 002 2z" />
                </svg>
              </div>
              <div className="min-w-0">
                <p className="text-xs text-gray-500 font-medium">Ca làm</p>
                <p className="font-bold text-gray-900 text-sm sm:text-base leading-tight mt-0.5 truncate">
                  {shiftDisplayText}
                </p>
                <p className="text-[11px] text-gray-400 font-medium truncate">
                  {shiftSubText}
                </p>
              </div>
            </div>

            {/* 4. Hạn ứng tuyển */}
            <div className="flex items-center gap-2.5 sm:gap-3 min-w-0">
              <div className="grid size-10 shrink-0 place-items-center rounded-xl bg-rose-50 text-rose-600">
                <svg className="size-5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                  <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.8} d="M12 8v4l3 3m6-3a9 9 0 11-18 0 9 9 0 0118 0z" />
                </svg>
              </div>
              <div className="min-w-0">
                <p className="text-xs text-gray-500 font-medium">Hạn ứng tuyển</p>
                <p className="font-bold text-gray-900 text-sm sm:text-base leading-tight mt-0.5 break-words">
                  {deadlineLabel}
                </p>
                {daysRemaining && (
                  <p className="text-[11px] text-gray-400 font-medium">({daysRemaining})</p>
                )}
              </div>
            </div>
          </div>
        </div>

        {/* 3. Main Grid layout: Left Content (2fr) + Right Sidebar (1fr) */}
        <div className="mt-6 grid gap-6 lg:grid-cols-[1fr_360px]">
          {/* LEFT COLUMN: Main Information Card */}
          <div className="space-y-6 min-w-0">
            <div className="overflow-hidden rounded-3xl border border-[#e5edf8] bg-white shadow-xs">
              {jobDetail.coverImageUrl && (
                <div className="border-b border-[#e5edf8] bg-slate-100">
                  <img
                    key={jobDetail.coverImageUrl}
                    src={jobDetail.coverImageUrl}
                    alt={`Ảnh bìa công việc ${jobDetail.title}`}
                    className="h-48 sm:h-56 md:h-60 w-full object-cover"
                    onError={(event) => {
                      const parent = event.currentTarget.parentElement
                      if (parent) parent.style.display = "none"
                    }}
                  />
                </div>
              )}
              <div className="p-6 sm:p-7">
              {/* Section 1: Mô tả công việc */}
              <section id="section-desc" className="scroll-mt-24">
                <h2 className="font-display text-lg font-bold text-gray-900 mb-4">
                  Mô tả công việc
                </h2>
                <ul className="space-y-3">
                  {descriptionItems.map((item, idx) => (
                    <li key={`desc-${idx}`} className="flex items-start gap-3 leading-relaxed text-gray-700 text-sm sm:text-base">
                      <span className="mt-2 size-2 shrink-0 rounded-full bg-brand" />
                      <span>{item}</span>
                    </li>
                  ))}
                </ul>
              </section>

              {/* Section 2: Yêu cầu ứng viên (Dữ liệu thật từ requirements) */}
              <section id="section-reqs" className="mt-8 pt-6 border-t border-gray-100 scroll-mt-24">
                <h2 className="font-display text-lg font-bold text-gray-900 mb-4">
                  Yêu cầu ứng viên
                </h2>
                {requirementItems.length > 0 ? (
                  <ul className="space-y-3">
                    {requirementItems.map((item, idx) => (
                      <li key={`req-${idx}`} className="flex items-start gap-3 leading-relaxed text-gray-700 text-sm sm:text-base">
                        <span className="mt-2 size-2 shrink-0 rounded-full bg-brand" />
                        <span>{item}</span>
                      </li>
                    ))}
                  </ul>
                ) : (
                  <div className="rounded-2xl border border-dashed border-gray-200 bg-snow p-4 text-xs sm:text-sm text-gray-500">
                    Nhà tuyển dụng không đặt yêu cầu ràng buộc nào cho vị trí này. Phù hợp cho mọi sinh viên đáp ứng được thời gian ca làm việc.
                  </div>
                )}
              </section>

              {/* Section 4: Lịch làm việc định kỳ / Danh sách ca làm việc thực tế / Chỉ tiêu dự án */}
              <section id="section-shifts" className="mt-8 pt-6 border-t border-gray-100 scroll-mt-24">
                <div className="flex items-center justify-between gap-2 mb-4">
                  <h2 className="font-display text-lg font-bold text-gray-900">
                    {isProjectJob
                      ? "Chỉ tiêu & Bàn giao dự án"
                      : isRecurringJob
                        ? "Lịch làm việc định kỳ"
                        : "Danh sách ca làm việc thực tế"}
                  </h2>
                  <span className="rounded-full bg-blue-50 border border-blue-200 px-3 py-1 text-xs font-semibold text-brand">
                    {isProjectJob
                      ? `Chỉ tiêu: ${totalSlots} · Còn trống ${totalRemainingSlots} chỗ`
                      : `${shifts.length} ca mở`}
                  </span>
                </div>

                {isProjectJob ? (
                  <div className="flex flex-wrap items-center justify-between gap-4 rounded-2xl border border-gray-100 bg-[#f8fafd] p-4 transition hover:bg-white hover:border-brand/40 hover:shadow-xs">
                    <div className="flex items-center gap-3">
                      <span className="grid size-10 place-items-center rounded-xl bg-indigo-50 font-bold text-indigo-600 text-xs shrink-0">
                        Dự án
                      </span>
                      <div>
                        <div className="flex items-center gap-2">
                          <p className="font-bold text-gray-900">
                            Bàn giao sản phẩm theo dự án
                          </p>
                          <span className="text-xs text-indigo-700 bg-indigo-50 border border-indigo-200 px-2 py-0.5 rounded-full font-medium">
                            Khoán việc
                          </span>
                        </div>
                        <p className="mt-1 text-xs text-gray-600">
                          {totalRemainingSlots <= 0 ? (
                            <span>
                              Chỉ tiêu: <strong className="text-gray-900 font-semibold">{totalSlots} người</strong> · Đã nhận đủ ({totalSlots}/{totalSlots})
                            </span>
                          ) : (
                            <span>
                              Chỉ tiêu: <strong className="text-gray-900 font-semibold">{totalSlots} người</strong> ·{" "}
                              <strong className="text-emerald-700 font-semibold">
                                Còn trống {totalRemainingSlots} chỗ
                              </strong>{" "}
                              <span className="text-gray-500">
                                (Đã tuyển {Math.max(0, totalSlots - totalRemainingSlots)}/{totalSlots})
                              </span>
                            </span>
                          )}
                          {" · "}
                          <span>
                            Hạn bàn giao:{" "}
                            <strong className="text-gray-900 font-medium">
                              {jobDetail.deadline ? formatWorkDateVi(jobDetail.deadline) : "—"}
                            </strong>
                          </span>
                        </p>
                      </div>
                    </div>

                    <div>
                      {myApps.some((a) => a.jobId === id) ? (
                        (() => {
                          const app = myApps.find((a) => a.jobId === id)!
                          return (
                            <a
                              href="/applications"
                              className={`inline-block rounded-full px-3.5 py-1.5 text-xs font-bold shadow-2xs ${APPLICATION_STATUS_META[app.status]?.badgeClass || "bg-blue-50 border border-blue-200 text-brand"}`}
                            >
                              Đã nộp · {APPLICATION_STATUS_META[app.status]?.shortLabel || "Đang xử lý"}
                            </a>
                          )
                        })()
                      ) : totalRemainingSlots <= 0 ? (
                        <span className="rounded-full bg-gray-100 px-3.5 py-1.5 text-xs font-bold text-gray-500">
                          Đã đủ suất
                        </span>
                      ) : user ? (
                        <Button
                          type="button"
                          variant="ghost"
                          disabled={loadingJob || Boolean(jobLoadError) || !seekerContextReady}
                          onClick={() => openApplyModal()}
                          className="!px-4 !py-2 text-xs font-bold border border-brand/30 text-brand hover:bg-sky cursor-pointer"
                        >
                          Ứng tuyển dự án này →
                        </Button>
                      ) : (
                        <a
                          href={gate}
                          className="inline-flex items-center gap-1 text-xs font-bold text-brand hover:underline"
                        >
                          Đăng nhập để ứng tuyển →
                        </a>
                      )}
                    </div>
                  </div>
                ) : shifts.length === 0 ? (
                  <div className="rounded-2xl border border-dashed border-gray-200 bg-snow px-5 py-6 text-center text-sm text-gray-500">
                    Hiện chưa có ca làm việc nào đang mở cho tin tuyển dụng này.
                  </div>
                ) : (
                  <div className="space-y-3">
                    {shifts.map((s) => {
                      const existingApp = appliedByShiftId.get(s.id)
                      const isFull = s.remainingVacancies <= 0
                      const rec = isRecurringJob
                        ? jobDetail.recurringShifts?.find((r) => r.id === s.id)
                        : undefined
                      const journeyDate = upcomingWorkDate({
                        startTime: s.startTime.slice(0, 5),
                        workDate: s.workDate,
                        recurring: rec ? { startDate: rec.startDate, endDate: rec.endDate, daysOfWeek: rec.daysOfWeek } : null,
                      })
                      // Ca đã đủ người chỉ người đang có đơn ở ca đó mới vẽ được đường.
                      const holdsShift = existingApp != null && ["PENDING", "OFFERED", "CONFIRMED"].includes(existingApp.status)
                      const timeRange = `${s.startTime.slice(0, 5)} – ${s.endTime.slice(0, 5)}`
                      const startDateVi = formatWorkDateVi(rec?.startDate || s.workDate)
                      const endDateVi = rec?.endDate ? formatWorkDateVi(rec.endDate) : ""
                      const daysText = rec ? formatDaysOfWeekVi(rec.daysOfWeek) : ""
                      const shiftTitle =
                        rec?.shiftName &&
                        rec.shiftName.trim() !== "" &&
                        !rec.shiftName.includes(s.startTime.slice(0, 5))
                          ? rec.shiftName.trim()
                          : null

                      return (
                        <div
                          key={s.id}
                          className="flex flex-col gap-3 rounded-2xl border border-rule/80 bg-snow/60 p-4 transition hover:border-brand/40 hover:bg-white hover:shadow-xs sm:flex-row sm:items-center sm:justify-between"
                        >
                          <div className="flex items-start gap-3.5 min-w-0">
                            <span className="grid size-11 shrink-0 place-items-center rounded-2xl bg-sky/75 text-brand">
                              <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                                {isRecurringJob ? (
                                  <>
                                    <path d="m17 2 4 4-4 4" />
                                    <path d="M3 11v-1a4 4 0 0 1 4-4h14" />
                                    <path d="m7 22-4-4 4-4" />
                                    <path d="M21 13v1a4 4 0 0 1-4 4H3" />
                                  </>
                                ) : (
                                  <>
                                    <rect x="3" y="4.5" width="18" height="16.5" rx="2.5" />
                                    <path d="M8 2.5v4M16 2.5v4M3 9.5h18" />
                                  </>
                                )}
                              </svg>
                            </span>

                            <div className="min-w-0 space-y-1.5">
                              {/* Hàng 1: Khung giờ nổi bật + Thứ trong tuần / Ngày làm */}
                              <div className="flex flex-wrap items-center gap-2">
                                <span className="font-display text-[15px] font-extrabold tabular-nums text-navy">
                                  {timeRange}
                                </span>
                                {isRecurringJob && daysText ? (
                                  <span className="inline-flex items-center rounded-full bg-sky px-2.5 py-0.5 text-xs font-bold text-brand">
                                    {daysText}
                                  </span>
                                ) : (
                                  <span className="inline-flex items-center rounded-full bg-sky px-2.5 py-0.5 text-xs font-bold text-brand">
                                    {startDateVi}
                                  </span>
                                )}
                                {shiftTitle && (
                                  <span className="truncate text-xs font-semibold text-ink-soft">
                                    · {shiftTitle}
                                  </span>
                                )}
                              </div>

                              {/* Hàng 2: Khoảng ngày áp dụng (nếu định kỳ) + Trạng thái chỉ tiêu gọn gàng */}
                              <div className="flex flex-wrap items-center gap-2 text-xs text-ink-soft">
                                {isRecurringJob && (
                                  <span className="inline-flex items-center gap-1.5 tabular-nums font-medium">
                                    <svg viewBox="0 0 24 24" className="size-3.5 text-ink-soft/75 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                                      <rect x="3" y="4" width="18" height="18" rx="2" />
                                      <path d="M16 2v4M8 2v4M3 10h18" />
                                    </svg>
                                    <span>
                                      {endDateVi ? `${startDateVi} – ${endDateVi}` : startDateVi}
                                    </span>
                                  </span>
                                )}
                                {isRecurringJob && <span className="text-rule">·</span>}
                                {isFull ? (
                                  <span className="inline-flex items-center rounded-full bg-slate-100 px-2.5 py-0.5 text-[11px] font-bold text-slate-500">
                                    Đã đủ {s.vacancies}/{s.vacancies} chỗ
                                  </span>
                                ) : (
                                  <span className="inline-flex items-center gap-1 rounded-full border border-emerald-200/80 bg-emerald-50 px-2.5 py-0.5 text-[11px] font-bold text-emerald-700">
                                    <span className="size-1.5 rounded-full bg-emerald-500" />
                                    Còn {s.remainingVacancies}/{s.vacancies} chỗ
                                  </span>
                                )}
                              </div>
                            </div>
                          </div>

                          <div className="flex shrink-0 flex-wrap items-center justify-end gap-2 self-end sm:self-center">
                            {canCheckJourney && (!isFull || (holdsShift && journeyDate)) && (
                              <button
                                type="button"
                                data-testid={`job-detail-shift-journey-${s.id}`}
                                onClick={() => navigate(buildJourneyLink(jobDetail.id, `${isRecurringJob ? "recurring" : "slot"}:${s.id}`, {
                                  date: journeyDate ?? undefined, start: s.startTime.slice(0, 5), end: s.endTime.slice(0, 5),
                                }))}
                                className="inline-flex cursor-pointer items-center gap-1.5 rounded-full bg-[#eef4ff] px-3.5 py-2 text-xs font-bold text-[#1847c6] transition hover:bg-[#dfeaff]"
                              >
                                <span aria-hidden="true">⏱</span>
                                <span>Đi có kịp không?</span>
                              </button>
                            )}
                            {existingApp ? (
                              <a
                                href="/applications"
                                className={`inline-block rounded-full px-3.5 py-1.5 text-xs font-bold shadow-2xs ${APPLICATION_STATUS_META[existingApp.status].badgeClass}`}
                              >
                                Đã nộp · {APPLICATION_STATUS_META[existingApp.status].shortLabel}
                              </a>
                            ) : isFull ? (
                              <span className="inline-block rounded-full bg-slate-100 px-3.5 py-1.5 text-xs font-bold text-slate-500">
                                Đã đủ suất
                              </span>
                            ) : user ? (
                              <button
                                type="button"
                                disabled={loadingJob || Boolean(jobLoadError) || !seekerContextReady}
                                onClick={() => openApplyModal(s.id)}
                                className="inline-flex items-center gap-1.5 rounded-full border border-brand/30 bg-white px-4 py-2 text-xs font-bold text-brand shadow-2xs transition hover:border-brand hover:bg-brand hover:text-white cursor-pointer disabled:opacity-50 disabled:cursor-not-allowed"
                              >
                                <span>Ứng tuyển ca này</span>
                                <span aria-hidden="true">→</span>
                              </button>
                            ) : (
                              <a
                                href={gate}
                                className="inline-flex items-center gap-1 rounded-full border border-brand/30 bg-white px-4 py-2 text-xs font-bold text-brand transition hover:border-brand hover:bg-brand hover:text-white"
                              >
                                <span>Đăng nhập để ứng tuyển</span>
                                <span aria-hidden="true">→</span>
                              </a>
                            )}
                          </div>
                        </div>
                      )
                    })}
                  </div>
                )}
              </section>
              </div>
            </div>
          </div>

          {/* RIGHT COLUMN: Sidebar Cards */}
          <aside className="space-y-5 min-w-0">
            {/* 1. Blue CTA Card với Minh họa cốc cà phê 3D và Nút Ứng tuyển vàng */}
            <div className="relative overflow-hidden rounded-3xl bg-gradient-to-br from-[#1966ff] via-[#165aeb] to-[#0f4bd8] p-6 text-white shadow-xl shadow-blue-500/20">
              <div className="flex items-start justify-between gap-3">
                <div>
                  <span className="text-[11px] font-bold uppercase tracking-wider text-blue-100">
                    Mức lương
                  </span>
                  <p className="mt-1 font-display text-2xl sm:text-3xl font-extrabold text-white">
                    {salaryLabel}
                  </p>
                </div>

                {/* 3D Coffee Cup Illustration & Golden Stars */}
                <div className="relative size-20 shrink-0">
                  <span className="absolute -top-1 right-2 text-amber-300 text-xs animate-pulse">✦</span>
                  <span className="absolute top-4 -left-1 text-amber-200 text-sm">✦</span>
                  <span className="absolute bottom-2 -right-1 text-amber-100 text-[10px]">✦</span>

                  <svg viewBox="0 0 100 120" className="size-full drop-shadow-md -rotate-6 transition-transform hover:rotate-0">
                    <defs>
                      <linearGradient id="cupGrad" x1="0" y1="0" x2="1" y2="1">
                        <stop offset="0%" stopColor="#ffffff" />
                        <stop offset="100%" stopColor="#e2e8f0" />
                      </linearGradient>
                      <linearGradient id="lidGrad" x1="0" y1="0" x2="0" y2="1">
                        <stop offset="0%" stopColor="#f8fafc" />
                        <stop offset="100%" stopColor="#cbd5e1" />
                      </linearGradient>
                      <linearGradient id="sleeveGrad" x1="0" y1="0" x2="1" y2="0">
                        <stop offset="0%" stopColor="#2563eb" />
                        <stop offset="100%" stopColor="#1d4ed8" />
                      </linearGradient>
                    </defs>
                    {/* Cup Lid */}
                    <path d="M22 22 L78 22 C80 22 82 24 81 26 L77 34 L23 34 L19 26 C18 24 20 22 22 22 Z" fill="url(#lidGrad)" />
                    <rect x="26" y="16" width="48" height="6" rx="3" fill="#94a3b8" />
                    {/* Cup Body */}
                    <path d="M24 34 L32 108 C32 112 36 116 40 116 L60 116 C64 116 68 112 68 108 L76 34 Z" fill="url(#cupGrad)" />
                    {/* Cup Sleeve with Logo */}
                    <path d="M27 54 L30 84 L70 84 L73 54 Z" fill="url(#sleeveGrad)" />
                    <circle cx="50" cy="69" r="10" fill="#ffffff" />
                    <circle cx="50" cy="69" r="8" fill="#1e3a8a" />
                    <text x="50" y="72" fontSize="7" fontWeight="bold" fill="#ffffff" textAnchor="middle">CJ</text>
                  </svg>
                </div>
              </div>

              {/* Nút Ứng tuyển màu vàng nổi bật */}
              <div className="mt-5">
                {allShiftsApplied ? (
                  <a
                    href="/applications"
                    className="block w-full rounded-full bg-amber-400 hover:bg-amber-300 text-gray-950 font-extrabold text-center py-3.5 px-6 shadow-md transition text-sm sm:text-base"
                  >
                    Đã nộp tất cả ca · Xem đơn
                  </a>
                ) : user ? (
                  <button
                    type="button"
                    disabled={loadingJob || Boolean(jobLoadError) || !seekerContextReady || (isProjectJob ? projectUnavailable : availableShiftsForApply.length === 0)}
                    onClick={() => openApplyModal()}
                    className="w-full rounded-full bg-[#ffd426] hover:bg-[#fed012] text-gray-950 font-extrabold text-center py-3.5 px-6 shadow-md transition text-sm sm:text-base cursor-pointer disabled:cursor-not-allowed disabled:opacity-60 flex items-center justify-center gap-2"
                  >
                    <span>
                      {loadingApplications && isSeeker
                        ? "Đang kiểm tra đơn đã nộp..."
                        : applicationsError
                          ? "Chưa kiểm tra được đơn đã nộp"
                          : loadingJob
                        ? "Đang tải ca làm..."
                        : (isProjectJob ? projectUnavailable : availableShiftsForApply.length === 0)
                          ? "Hiện chưa có ca trống"
                          : "Ứng tuyển ngay"}
                    </span>
                    <span className="text-base font-bold">→</span>
                  </button>
                ) : (
                  <a
                    href={gate}
                    className="w-full rounded-full bg-[#ffd426] hover:bg-[#fed012] text-gray-950 font-extrabold text-center py-3.5 px-6 shadow-md transition text-sm sm:text-base inline-flex items-center justify-center gap-2"
                  >
                    <span>Ứng tuyển ngay</span>
                    <span className="text-base font-bold">→</span>
                  </a>
                )}
              </div>

              {/* Secondary buttons below */}
              <div className="mt-3.5 grid grid-cols-2 gap-2 text-xs">
                <button
                  type="button"
                  onClick={jumpToShiftsTab}
                  className="rounded-full border border-white/30 bg-white/10 hover:bg-white/20 py-2 text-center font-medium text-white transition cursor-pointer"
                >
                  {isProjectJob ? "Xem dự án" : isRecurringJob ? "Xem lịch làm" : "Xem ca làm"}
                </button>
                {!isOwnJob &&
                  (user ? (
                    <button
                      type="button"
                      onClick={openReportModal}
                      className="rounded-full border border-white/30 bg-white/10 hover:bg-white/20 py-2 text-center font-medium text-white transition cursor-pointer"
                    >
                      Báo cáo tin
                    </button>
                  ) : (
                    <a
                      href={gate}
                      className="rounded-full border border-white/30 bg-white/10 hover:bg-white/20 py-2 text-center font-medium text-white transition"
                    >
                      Báo cáo tin
                    </a>
                  ))}
              </div>

              {!afterApply?.pair && pairBanner}

              {done && !(afterApply && doneKind === "apply") && (
                <div
                  role="status"
                  className="mt-4 rounded-2xl bg-white/20 p-3 text-center text-xs font-semibold backdrop-blur-xs"
                >
                  <p>{done}</p>
                  {doneKind === "apply" && (
                    <a href="/applications" className="mt-1 inline-block text-amber-300 underline font-bold">
                      Xem danh sách đơn ứng tuyển →
                    </a>
                  )}
                </div>
              )}
            </div>


            {/* 3. Địa điểm làm việc & Bản đồ */}
            <div className="rounded-3xl border border-[#e5edf8] bg-white p-5 shadow-xs">
              <div className="flex items-center gap-2.5 min-w-0">
                <span className="grid size-9 shrink-0 place-items-center rounded-xl bg-sky text-brand">
                  <svg className="size-[18px]" fill="none" stroke="currentColor" viewBox="0 0 24 24" aria-hidden="true">
                    <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M17.657 16.657L13.414 20.9a1.998 1.998 0 01-2.827 0l-4.244-4.243a8 8 0 1111.314 0z" />
                    <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M15 11a3 3 0 11-6 0 3 3 0 016 0z" />
                  </svg>
                </span>
                <h2 className="font-display text-[15px] font-bold text-navy truncate">
                  {isRemoteJob ? "Địa chỉ đơn vị tuyển dụng" : "Địa điểm làm việc"}
                </h2>
              </div>

              {isRemoteJob && (
                <span className="mt-3 inline-flex items-center rounded-full border border-emerald-200 bg-emerald-50 px-2.5 py-0.5 text-[11px] font-semibold text-emerald-700">
                  Làm việc Online / Từ xa · Không yêu cầu đến văn phòng
                </span>
              )}

              <p className="mt-3 text-[13px] leading-relaxed font-medium text-ink-soft">
                {isCoordinateAddress && jobDetail.latitude && jobDetail.longitude
                  ? `Tọa độ đã ghim: ${jobDetail.latitude.toFixed(5)}, ${jobDetail.longitude.toFixed(5)}`
                  : jobAddress}
              </p>

              {/* Map Widget gọn gàng (compact) */}
              {jobDetail.latitude && jobDetail.longitude ? (
                <>
                  <div className="mt-3">
                    <JobLocationMap
                      latitude={jobDetail.latitude}
                      longitude={jobDetail.longitude}
                      address={jobAddress}
                      companyName={companyName}
                      heightClass="h-52"
                      compact
                    />
                  </div>
                  {canCheckJourney && (
                    <button
                      type="button"
                      data-testid="job-detail-route"
                      onClick={() => navigate(buildJourneyLink(jobDetail.id))}
                      className="mt-3 flex w-full cursor-pointer items-center justify-center rounded-xl bg-brand px-4 py-2.5 text-xs font-bold text-white transition hover:opacity-90"
                    >
                      Xem đường đi
                    </button>
                  )}
                  <a
                    href={`https://www.google.com/maps/search/?api=1&query=${jobDetail.latitude},${jobDetail.longitude}`}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="mt-2 flex w-full items-center justify-center gap-1.5 text-[11px] font-semibold text-ink-soft underline-offset-2 transition hover:text-brand hover:underline"
                  >
                    <svg viewBox="0 0 24 24" className="size-3.5 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                      <path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6" />
                      <polyline points="15 3 21 3 21 9" />
                      <line x1="10" y1="14" x2="21" y2="3" />
                    </svg>
                    <span>Mở trên Google Maps</span>
                  </a>
                </>
              ) : (
                <div className="mt-3 rounded-2xl border border-dashed border-rule bg-snow p-4 text-center text-xs text-ink-soft">
                  Chưa có tọa độ GPS cho địa chỉ này.
                </div>
              )}
            </div>

            {/* 4. Lưu ý an toàn khi ứng tuyển */}
            <div className="rounded-3xl border border-amber-200/90 bg-gradient-to-br from-[#fffdf4] via-[#fffbeb] to-[#fef6d8] p-5 shadow-xs">
              <div className="flex items-center gap-3">
                <span className="grid size-9 shrink-0 place-items-center rounded-xl bg-amber-100 text-amber-700 ring-1 ring-amber-200/80">
                  <svg className="size-[18px]" fill="none" stroke="currentColor" viewBox="0 0 24 24" aria-hidden="true">
                    <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M12 3l7 4v5c0 4.5-3 8-7 9-4-1-7-4.5-7-9V7l7-4z" />
                    <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M12 8v4m0 3.5h.01" />
                  </svg>
                </span>
                <div>
                  <h3 className="font-display text-sm font-bold text-amber-950 leading-tight">
                    Lưu ý an toàn khi ứng tuyển
                  </h3>
                  <p className="mt-0.5 text-[11px] font-medium text-amber-800/80">
                    Bảo vệ quyền lợi sinh viên trên CampusJob
                  </p>
                </div>
              </div>

              <ul className="mt-3.5 space-y-2 text-xs leading-relaxed text-amber-900/90">
                <li className="flex items-start gap-2">
                  <span className="mt-1.5 size-1.5 shrink-0 rounded-full bg-amber-500" />
                  <span>
                    Tuyệt đối <strong className="font-bold text-amber-950">KHÔNG</strong> đóng phí trước (đặt cọc, giữ chỗ, đồng phục, phí đào tạo...).
                  </span>
                </li>
                <li className="flex items-start gap-2">
                  <span className="mt-1.5 size-1.5 shrink-0 rounded-full bg-amber-500" />
                  <span>
                    Kiểm tra rõ địa điểm, khung giờ làm việc và mức lương trước khi xác nhận nhận ca.
                  </span>
                </li>
              </ul>

              <div className="mt-3.5 border-t border-amber-200/70 pt-3 flex items-center justify-between gap-2 text-xs">
                <span className="text-amber-800/85">Thấy dấu hiệu bất thường?</span>
                {user ? (
                  <button
                    type="button"
                    onClick={openReportModal}
                    className="inline-flex items-center gap-1 font-bold text-amber-900 hover:text-danger transition cursor-pointer"
                  >
                    <span>Báo cáo ngay</span>
                    <span aria-hidden="true">→</span>
                  </button>
                ) : (
                  <a
                    href={gate}
                    className="inline-flex items-center gap-1 font-bold text-amber-900 hover:text-danger transition"
                  >
                    <span>Báo cáo ngay</span>
                    <span aria-hidden="true">→</span>
                  </a>
                )}
              </div>
            </div>
          </aside>
        </div>

        {/* Việc làm tương tự */}
        {similarJobs.length > 0 && (
          <section className="mt-14">
            <div className="mb-5 flex flex-wrap items-end justify-between gap-2">
              <h2 className="font-display text-2xl font-bold text-navy">Việc làm tương tự</h2>
              <a href="/jobs" className="text-sm font-semibold text-brand hover:underline">
                Xem thêm việc làm khác →
              </a>
            </div>
            <div className="grid gap-4 md:grid-cols-3">
              {similarJobs.map((job) => (
                <JobCard key={job.id} j={job} />
              ))}
            </div>
          </section>
        )}

        {/* Apply Modal */}
        {modal === "apply" && (
          <Modal title={isProjectJob ? "Ứng tuyển dự án" : isRecurringJob ? "Ứng tuyển lịch định kỳ" : "Ứng tuyển theo ca làm việc"} onClose={close}>
            <p className="text-sm text-ink-soft">
              <strong className="text-navy">{jobTitle}</strong> · {companyName}
            </p>
            {pairBanner}

            <fieldset className="mt-5">
              <legend className="text-sm font-semibold text-navy">
                {isProjectJob ? "1. Thông tin dự án ứng tuyển" : isRecurringJob ? "1. Chọn nhóm lịch làm việc" : "1. Chọn ca làm việc"}
              </legend>
              {isProjectJob ? (
                <div className="mt-2 rounded-2xl bg-sky/30 border border-brand/20 p-3.5 text-xs text-navy">
                  <p className="font-semibold">Ứng tuyển trực tiếp vào dự án (Khoán việc)</p>
                  <p className="mt-1 text-ink-soft">
                    Hạn bàn giao: <strong>{jobDetail.deadline ? formatWorkDateVi(jobDetail.deadline) : "—"}</strong> · Chỉ tiêu: <strong>{totalSlots} người</strong> · Còn trống: <strong className="text-emerald-700">{totalRemainingSlots} chỗ</strong> (Đã tuyển {Math.max(0, totalSlots - totalRemainingSlots)}/{totalSlots})
                  </p>
                </div>
              ) : shifts.length === 0 ? (
                <p className="mt-2 rounded-2xl bg-snow p-3.5 text-xs text-ink-soft">
                  Chưa có ca làm việc hợp lệ để ứng tuyển.
                </p>
              ) : (
                <div className="mt-2 space-y-2">
                  {shifts.map((s) => {
                    const existingApp = appliedByShiftId.get(s.id)
                    const isFull = s.remainingVacancies <= 0
                    const disabled = Boolean(existingApp) || isFull
                    const checked = selectedShiftId === s.id && !disabled
                    return (
                      <label
                        key={s.id}
                        className={`flex items-center justify-between gap-3 rounded-2xl border-2 px-4 py-3 text-sm transition-colors ${
                          disabled
                            ? "cursor-not-allowed border-rule bg-snow/60 opacity-65"
                            : checked
                              ? "cursor-pointer border-brand bg-sky"
                              : "cursor-pointer border-rule bg-white hover:border-brand/50"
                        }`}
                      >
                        <div className="flex items-center gap-3">
                          <input
                            type="radio"
                            name="jobTimeSlotId"
                            disabled={disabled}
                            checked={checked}
                            onChange={() => {
                              setSelectedShiftId(s.id)
                              setErr("")
                            }}
                            className="accent-[var(--color-brand)]"
                          />
                          <div>
                            {(() => {
                              const rec = isRecurringJob
                                ? jobDetail.recurringShifts?.find((r) => r.id === s.id)
                                : undefined
                              const timeRange = `${s.startTime.slice(0, 5)} – ${s.endTime.slice(0, 5)}`
                              const startDateVi = formatWorkDateVi(rec?.startDate || s.workDate)
                              const endDateVi = rec?.endDate ? formatWorkDateVi(rec.endDate) : ""
                              return (
                                <>
                                  <p className="font-semibold text-navy tabular-nums">
                                    {isRecurringJob
                                      ? `${timeRange} · ${formatDaysOfWeekVi(rec?.daysOfWeek)}`
                                      : `${timeRange} · ${startDateVi}`}
                                  </p>
                                  <p className="mt-0.5 text-xs text-ink-soft tabular-nums">
                                    {isRecurringJob && (
                                      <span>
                                        {endDateVi ? `${startDateVi} – ${endDateVi}` : startDateVi} ·{" "}
                                      </span>
                                    )}
                                    {isFull ? (
                                      <span>Đã đủ {s.vacancies}/{s.vacancies} chỗ</span>
                                    ) : (
                                      <span className="font-semibold text-emerald-700">
                                        Còn {s.remainingVacancies}/{s.vacancies} chỗ
                                      </span>
                                    )}
                                  </p>
                                </>
                              )
                            })()}
                          </div>
                        </div>
                        {existingApp ? (
                          <span
                            className={`rounded-full px-2.5 py-0.5 text-xs font-bold ${APPLICATION_STATUS_META[existingApp.status].badgeClass}`}
                          >
                            Đã nộp ({APPLICATION_STATUS_META[existingApp.status].shortLabel})
                          </span>
                        ) : isFull ? (
                          <span className="rounded-full bg-mist px-2.5 py-0.5 text-xs font-bold text-ink-soft">
                            Hết suất
                          </span>
                        ) : null}
                      </label>
                    )
                  })}
                </div>
              )}
            </fieldset>

            {/* Optional CV Snapshot Attachment */}
            <div className="mt-5">
              <span className="block text-sm font-semibold text-navy">
                2. Đính kèm CV hiện hành (không bắt buộc)
              </span>
              {loadingCv ? (
                <p className="mt-1.5 rounded-2xl bg-snow px-4 py-3 text-xs text-ink-soft">
                  Đang kiểm tra CV hiện tại trong hồ sơ của bạn...
                </p>
              ) : cvLoadError ? (
                <div
                  role="alert"
                  className="mt-2 space-y-2.5 rounded-2xl border border-danger/30 bg-danger/10 p-3.5 text-xs text-danger"
                >
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <p className="font-semibold">
                      Không thể tải thông tin CV hiện tại: {cvLoadError}
                    </p>
                    <button
                      type="button"
                      onClick={() => void loadCurrentCvOnly()}
                      className="rounded-full bg-white px-3 py-1 font-bold text-navy shadow-sm hover:bg-snow cursor-pointer"
                    >
                      Thử lại tải CV
                    </button>
                  </div>
                  <label className="flex cursor-pointer items-start gap-2 rounded-xl bg-white/90 p-2.5 font-medium text-navy">
                    <input
                      type="checkbox"
                      checked={confirmApplyWithoutCvOnError}
                      onChange={(e) => {
                        setConfirmApplyWithoutCvOnError(e.target.checked)
                        if (e.target.checked) setErr("")
                      }}
                      className="mt-0.5 size-4 shrink-0 accent-[var(--color-brand)]"
                    />
                    <span>
                      Tôi hiểu hiện không kiểm tra được CV và muốn tiếp tục gửi đơn ứng tuyển{" "}
                      <strong>không kèm CV</strong>.
                    </span>
                  </label>
                </div>
              ) : currentCv ? (
                <label className="mt-2 flex cursor-pointer items-start gap-3 rounded-2xl border-2 border-rule bg-snow p-3.5 text-sm has-[:checked]:border-brand has-[:checked]:bg-sky/60">
                  <input
                    type="checkbox"
                    checked={attachCv}
                    onChange={(e) => setAttachCv(e.target.checked)}
                    className="mt-1 size-4 accent-[var(--color-brand)]"
                  />
                  <div className="min-w-0 flex-1">
                    <p className="truncate font-semibold text-navy">
                      Đính kèm CV: {currentCv.originalFileName || `CV #${currentCv.id}`}
                    </p>
                    <p className="mt-0.5 text-xs text-ink-soft">
                      Tải lên lúc {formatUtcDateTimeVi(currentCv.uploadedAtUtc)} · Hệ thống sẽ lưu
                      bản chụp (snapshot) bất biến của CV này cùng đơn ứng tuyển.
                    </p>
                  </div>
                </label>
              ) : (
                <div className="mt-2 rounded-2xl border border-dashed border-rule bg-snow px-4 py-3 text-xs leading-relaxed text-ink-soft">
                  Bạn chưa tải CV lên hồ sơ. Bạn vẫn có thể gửi đơn ứng tuyển{" "}
                  <strong className="text-navy">không kèm CV</strong>, hoặc{" "}
                  <a href="/me" className="font-semibold text-brand underline">
                    mở Hồ sơ của tôi
                  </a>{" "}
                  để tải CV PDF trước khi nộp.
                </div>
              )}
            </div>

            {jobDetail.candidateCriteria.length > 0 && (
              <div className="mt-4 rounded-2xl border border-brand/20 bg-sky/40 p-3.5">
                <label className="flex cursor-pointer items-start gap-3 text-sm">
                  <input
                    type="checkbox"
                    data-testid="ai-screening-consent"
                    checked={aiConsent}
                    onChange={(e) => setAiConsent(e.target.checked)}
                    aria-describedby="ai-consent-detail"
                    className="mt-1 size-4 shrink-0 accent-[var(--color-brand)]"
                  />
                  <span className="min-w-0 font-semibold text-navy">Cho phép AI hỗ trợ đánh giá hồ sơ</span>
                </label>
                <p id="ai-consent-detail" className="mt-1 pl-7 text-xs leading-relaxed text-ink-soft">
                  CampusJob che họ tên, liên hệ, ngày sinh, giới tính, địa chỉ rồi mới gửi phần kỹ năng,
                  kinh nghiệm và CV đã che cho dịch vụ AI Gemini của Google (máy chủ ở nước ngoài). Không
                  chọn thì bạn vẫn nộp đơn bình thường. Xem{" "}
                  <a href="/info/privacy" target="_blank" rel="noreferrer" className="font-semibold text-brand underline">
                    Chính sách bảo mật
                  </a>
                  .
                </p>
              </div>
            )}

            {/* Cover Note */}
            <div className="mt-4">
              <div className="flex items-center justify-between text-sm font-semibold">
                <label htmlFor="apply-cover-note" className="text-navy">
                  3. Lời nhắn cho nhà tuyển dụng (không bắt buộc)
                </label>
                <span className="text-xs font-normal text-ink-soft">
                  {note.length}/{MAX_COVER_NOTE_LENGTH}
                </span>
              </div>
              <textarea
                id="apply-cover-note"
                value={note}
                onChange={(e) => setNote(e.target.value)}
                rows={4}
                maxLength={MAX_COVER_NOTE_LENGTH}
                className={`${areaCls} mt-1.5`}
                placeholder="Giới thiệu ngắn gọn kinh nghiệm, điểm mạnh và cam kết đúng giờ của bạn cho ca làm này..."
              />
            </div>

            {err && (
              <p
                role="alert"
                className="mt-3 rounded-2xl bg-danger/10 px-3.5 py-2.5 text-xs font-medium text-danger"
              >
                {err}
              </p>
            )}

            <div className="mt-6 flex justify-end gap-3">
              <Button type="button" variant="ghost" disabled={submittingApply} onClick={close}>
                Hủy
              </Button>
              <Button
                type="button"
                disabled={!canSubmitApply}
                onClick={() => void submitApply()}
              >
                {submittingApply ? "Đang gửi đơn..." : "Gửi đơn ứng tuyển"}
              </Button>
            </div>
          </Modal>
        )}

        {/* Report Modal */}
        {modal === "report" && (
          <div
            className="theme-pro fixed inset-0 z-50 flex items-center justify-center p-3 sm:p-4 bg-slate-900/50 backdrop-blur-[2px] transition-opacity"
            role="dialog"
            aria-modal="true"
            aria-labelledby="job-report-modal-title"
            onClick={(e) => {
              if (e.target === e.currentTarget && !submittingReport && !uploadingReportEvidence) close()
            }}
            onKeyDown={(e) => {
              if (e.key === "Escape" && !submittingReport && !uploadingReportEvidence) close()
            }}
          >
            <div className="relative my-auto flex max-h-[min(90vh,680px)] sm:max-h-[min(92vh,740px)] w-full max-w-[500px] sm:max-w-[520px] flex-col rounded-2xl border border-rule/80 bg-white shadow-2xl overflow-hidden animate-in fade-in zoom-in-95 duration-150">
              {/* Fixed Header */}
              <div className="flex shrink-0 items-center justify-between border-b border-rule/60 bg-white px-5 py-3.5 sm:px-6 sm:py-4">
                <div className="flex items-center gap-3">
                  <span className="grid size-9 place-items-center rounded-xl border border-rose-100 bg-rose-50 text-danger shrink-0">
                    <svg className="size-5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                      <path d="M4 15s1-1 4-1 5 2 8 2 4-1 4-1V3s-1 1-4 1-5-2-8-2-4 1-4 1z" />
                      <line x1="4" y1="22" x2="4" y2="15" />
                    </svg>
                  </span>
                  <div>
                    <h2 id="job-report-modal-title" className="font-display text-base sm:text-lg font-bold text-navy">
                      Báo cáo tin tuyển dụng
                    </h2>
                    <p className="text-xs text-[#64748B] mt-0.5">
                      Ban quản lý sẽ xem xét báo cáo của bạn.
                    </p>
                  </div>
                </div>
                <button
                  type="button"
                  onClick={close}
                  disabled={submittingReport || uploadingReportEvidence}
                  className="grid size-8 place-items-center rounded-full text-ink-soft hover:bg-slate-100 hover:text-navy cursor-pointer transition disabled:opacity-40"
                  title="Đóng"
                  aria-label="Đóng"
                >
                  <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round">
                    <path d="M18 6 6 18M6 6l12 12" />
                  </svg>
                </button>
              </div>

              {/* Scrollable Body */}
              <div className="flex-1 overflow-y-auto px-5 py-3.5 sm:px-6 space-y-3.5 min-h-0">
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-2">
                    Chọn lý do báo cáo:
                  </label>
                  <div className="rounded-xl border border-slate-200/90 bg-white divide-y divide-slate-100 overflow-hidden shadow-2xs">
                    {JOB_REPORT_OPTIONS.map((opt) => {
                      const isSelected = reason === opt.id
                      const isOther = opt.id === "Lý do khác"
                      return (
                        <div
                          key={opt.id}
                          onClick={() => {
                            if (reason !== opt.id) {
                              if (reason === "Lý do khác" || opt.id === "Lý do khác") {
                                setDetail("")
                              }
                              setReason(opt.id)
                              if (err) setErr("")
                            }
                            if (isOther) {
                              setTimeout(() => {
                                reportOtherInputRef.current?.scrollIntoView({ behavior: "smooth", block: "nearest" })
                                reportOtherInputRef.current?.focus()
                              }, 60)
                            }
                          }}
                          className={`transition cursor-pointer ${
                            isSelected ? "bg-[#EFF6FF]/70" : "bg-white hover:bg-slate-50/70"
                          }`}
                        >
                          <div className="flex w-full items-start gap-3 px-3.5 py-2.5">
                            <span
                              className={`size-4 rounded-full border-2 grid place-items-center mt-0.5 shrink-0 transition-colors ${
                                isSelected ? "border-brand bg-brand" : "border-slate-300 bg-white"
                              }`}
                            >
                              {isSelected && <span className="size-1.5 rounded-full bg-white" />}
                            </span>
                            <div className="flex-1 min-w-0">
                              <p className={`text-xs sm:text-sm font-semibold ${isSelected ? "text-brand" : "text-slate-800"}`}>
                                {opt.label}
                              </p>
                              <p className="text-[11px] sm:text-xs text-[#64748B] mt-0.5 leading-snug">
                                {opt.desc}
                              </p>
                            </div>
                          </div>

                          {isSelected && isOther && (
                            <div
                              className="px-3.5 pb-3.5 pt-1.5 pl-10 border-t border-blue-100/60 mt-1"
                              onClick={(e) => e.stopPropagation()}
                            >
                              <label htmlFor="job-custom-reason-input" className="block text-xs font-semibold text-slate-700 mb-1.5">
                                Mô tả lý do <span className="text-danger">*</span>
                              </label>
                              <textarea
                                ref={reportOtherInputRef}
                                id="job-custom-reason-input"
                                autoFocus
                                rows={2}
                                maxLength={900}
                                value={detail}
                                onChange={(e) => {
                                  setDetail(e.target.value)
                                  if (err) setErr("")
                                }}
                                disabled={submittingReport}
                                placeholder="Bạn thấy vấn đề gì trong tin tuyển dụng này?"
                                className="w-full rounded-lg border border-slate-300 bg-white p-2.5 text-xs text-navy outline-none transition focus:border-transparent focus:ring-2 focus:ring-brand focus:outline-none resize-none placeholder:text-slate-400"
                              />
                              {!detail.trim() && (
                                <p className="mt-1 text-[11px] text-amber-600 font-medium">
                                  * Vui lòng nhập mô tả trước khi gửi báo cáo
                                </p>
                              )}
                            </div>
                          )}
                        </div>
                      )
                    })}
                  </div>
                </div>

                <div className="pt-1">
                  <ReportEvidenceUploader
                    urls={reportEvidenceUrls}
                    onChange={(nextUrls) => {
                      setReportEvidenceUrls(nextUrls)
                      if (nextUrls.length > 0 && err) setErr("")
                    }}
                    onUploadingChange={setUploadingReportEvidence}
                    disabled={submittingReport}
                  />
                </div>

                {err && (
                  <p role="alert" className="rounded-xl border border-rose-200 bg-rose-50 px-3 py-2 text-xs font-medium text-rose-700">
                    {err}
                  </p>
                )}
              </div>

              {/* Sticky Footer */}
              <div className="flex shrink-0 items-center justify-end gap-2.5 border-t border-rule/50 bg-slate-50/70 px-5 py-3 sm:px-6">
                <Button
                  type="button"
                  variant="ghost"
                  disabled={submittingReport || uploadingReportEvidence}
                  onClick={close}
                  className="!rounded-xl !px-4 !py-2 text-xs"
                >
                  Hủy
                </Button>
                <Button
                  type="button"
                  disabled={
                    submittingReport ||
                    uploadingReportEvidence ||
                    !reason ||
                    (reason === "Lý do khác" && !detail.trim())
                  }
                  onClick={() => void submitReport()}
                  className="!rounded-xl !px-5 !py-2 text-xs !bg-brand hover:!bg-[#1741b8] text-white font-semibold disabled:opacity-40 shadow-xs transition"
                >
                  {submittingReport ? "Đang gửi..." : "Gửi báo cáo"}
                </Button>
              </div>
            </div>
          </div>
        )}
      </div>
    </div>
  )
}
