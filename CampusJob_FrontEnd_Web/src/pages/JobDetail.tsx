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
  type ApplicationSummaryDto,
  type CurrentCvDto,
  type JobShiftOptionDto,
  type JobSummaryDto,
  type PublicJobDetailDto,
} from "../api"
import { Modal, areaCls } from "../components/seeker"
import { JobCard } from "../components/JobCard"
import { JobLocationMap } from "../components/JobLocationMap"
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

export default function JobDetail({ id }: { id: number }) {
  const [copied, setCopied] = useState(false)
  const { user, saved } = useStore()
  const userId = user?.id
  const isSeeker = user?.role === "seeker"

  const requestScope = useRef(0)
  const jobRequestRef = useRef(0)
  const cvRequestRef = useRef(0)
  const applyRequestRef = useRef(0)
  const applyLockRef = useRef(false)

  // Public Job Detail & Shifts state (loaded strictly from GET /api/jobs/{id})
  const [jobDetail, setJobDetail] = useState<PublicJobDetailDto | null>(null)
  const [loadingJob, setLoadingJob] = useState(true)
  const [jobNotFound, setJobNotFound] = useState(false)
  const [jobLoadError, setJobLoadError] = useState("")
  const [similarJobs, setSimilarJobs] = useState<JobSummaryDto[]>([])
  const relatedCategoryId = jobDetail?.id === id ? jobDetail.categoryId : undefined

  // Active tab state
  const [activeTab, setActiveTab] = useState<"desc" | "reqs" | "benefits" | "shifts">("desc")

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

  // Optional CV attachment & Cover Note states
  const [currentCv, setCurrentCv] = useState<CurrentCvDto | null>(null)
  const [loadingCv, setLoadingCv] = useState(false)
  const [cvLoadError, setCvLoadError] = useState("")
  const [confirmApplyWithoutCvOnError, setConfirmApplyWithoutCvOnError] = useState(false)
  const [attachCv, setAttachCv] = useState(false)
  const [note, setNote] = useState("")
  const [submittingApply, setSubmittingApply] = useState(false)

  const [reason, setReason] = useState("")
  const [detail, setDetail] = useState("")
  const [err, setErr] = useState("")
  const [done, setDone] = useState("")

  const shifts: JobShiftOptionDto[] = useMemo(() => jobDetail?.shifts ?? [], [jobDetail])

  const isCurrentRequest = useCallback(
    (scope: number) => requestScope.current === scope && actions.isCurrentUser(userId),
    [userId],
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

  const loadSeekerContext = useCallback(async () => {
    if (!userId || !isSeeker || !actions.isCurrentUser(userId)) {
      setMyApps([])
      setCurrentCv(null)
      setCvLoadError("")
      setConfirmApplyWithoutCvOnError(false)
      setAttachCv(false)
      return
    }
    const scope = requestScope.current

    const [appsOutcome] = await Promise.allSettled([
      applicationsApi.getMyApplications({ pageNumber: 1, pageSize: 50 }),
      loadCurrentCvOnly(),
    ])

    if (!isCurrentRequest(scope)) return

    if (appsOutcome.status === "fulfilled") {
      setMyApps(appsOutcome.value.items)
    }
  }, [isCurrentRequest, isSeeker, loadCurrentCvOnly, userId])

  useEffect(() => {
    requestScope.current += 1
    jobRequestRef.current += 1
    cvRequestRef.current += 1
    applyRequestRef.current += 1
    applyLockRef.current = false
    setSubmittingApply(false)
    setNote("")
    setConfirmApplyWithoutCvOnError(false)
    setReason("")
    setDetail("")
    setDone("")
    setErr("")
    setModal(null)
    setJobDetail(null)
    setSelectedShiftId(null)
    void loadJobDetail()
    void loadSeekerContext()
    return () => {
      requestScope.current += 1
    }
  }, [id, userId, loadJobDetail, loadSeekerContext])

  // Map applications by jobTimeSlotId for Per-shift Uniqueness
  const appliedByShiftId = useMemo(() => {
    const map = new Map<number, ApplicationSummaryDto>()
    const shiftIds = new Set(shifts.map((s) => s.id))
    for (const app of myApps) {
      if (app.jobId === id || shiftIds.has(app.jobTimeSlotId)) {
        map.set(app.jobTimeSlotId, app)
      }
    }
    return map
  }, [id, myApps, shifts])

  const availableShiftsForApply = useMemo(
    () => shifts.filter((s) => !appliedByShiftId.has(s.id) && s.remainingVacancies > 0),
    [appliedByShiftId, shifts],
  )

  const allShiftsApplied =
    shifts.length > 0 && shifts.every((s) => appliedByShiftId.has(s.id))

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
        <div className="grid size-16 place-items-center rounded-3xl bg-snow text-2xl">🔍</div>
        <h1 className="mt-4 font-display text-2xl font-bold text-navy">Không tìm thấy tin tuyển dụng</h1>
        <p className="mt-2 text-sm text-ink-soft">Tin này có thể đã hết hạn hoặc bị gỡ bỏ khỏi hệ thống.</p>
        <a href="#/jobs" className={`${linkBtn()} mt-6 inline-block`}>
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
          <a href="#/jobs" className={linkBtn("ghost")}>
            Quay lại danh sách
          </a>
        </div>
      </div>
    )
  }

  if (!jobDetail) return null

  const jobTitle = jobDetail.title || `Tin tuyển dụng #${jobDetail.id}`
  const companyName = jobDetail.recruiter.companyName || "Nhà tuyển dụng CampusJob"
  const companyTagline = jobDetail.categoryName || "Đối tác tuyển dụng trên CampusJob"
  const jobAddress =
    jobDetail.address || jobDetail.recruiter.companyAddress || "Chưa cập nhật địa chỉ cụ thể"
  const districtLabel = jobAddress.split(",")[0]?.trim() || "Khu vực làm việc"
  const salaryLabel = formatShiftSalaryVi(jobDetail.salaryPerHour)
  const deadlineLabel = jobDetail.expiredAtUtc
    ? formatWorkDateVi(jobDetail.expiredAtUtc)
    : "Đang mở nhận hồ sơ"

  const totalSlots = shifts.reduce((sum, s) => sum + Math.max(0, s.vacancies), 0)
  const totalRemainingSlots = shifts.reduce(
    (sum, s) => sum + Math.max(0, s.remainingVacancies),
    0,
  )

  const descriptionItems = splitLines(jobDetail.description, [
    "Thực hiện công việc theo phân công ca làm việc của quản lý.",
  ])

  const requirementItems = splitLines(jobDetail.requirements, [
    "Đúng giờ, có trách nhiệm với ca làm việc đã đăng ký.",
  ])

  const companyInitials = companyName
    ? companyName
        .split(" ")
        .filter(Boolean)
        .map((w) => w[0])
        .join("")
        .slice(0, 2)
        .toUpperCase()
    : "CJ"

  const share = () => {
    navigator.clipboard?.writeText(window.location.href).catch(() => {})
    setCopied(true)
    setTimeout(() => setCopied(false), 1800)
  }

  const gate = `#/login?next=job/${jobDetail.id}`
  const isSaved = saved.includes(jobDetail.id)

  const openApplyModal = (preferredShiftId?: number) => {
    setErr("")
    setDone("")
    if (
      preferredShiftId &&
      shifts.some((s) => s.id === preferredShiftId && s.remainingVacancies > 0) &&
      !appliedByShiftId.has(preferredShiftId)
    ) {
      setSelectedShiftId(preferredShiftId)
    } else if (availableShiftsForApply.length > 0) {
      setSelectedShiftId(availableShiftsForApply[0].id)
    } else {
      setSelectedShiftId(null)
    }
    setModal("apply")
  }

  const close = () => {
    if (submittingApply) return
    setModal(null)
    setErr("")
  }

  const canSubmitApply =
    !submittingApply &&
    !loadingJob &&
    !jobLoadError &&
    !loadingCv &&
    shifts.length > 0 &&
    availableShiftsForApply.length > 0 &&
    selectedShiftId !== null &&
    selectedShiftId > 0 &&
    shifts.some((s) => s.id === selectedShiftId && s.remainingVacancies > 0) &&
    !appliedByShiftId.has(selectedShiftId) &&
    (!cvLoadError || confirmApplyWithoutCvOnError)

  const submitApply = async () => {
    if (applyLockRef.current || submittingApply) return
    setErr("")

    if (loadingJob || jobLoadError || shifts.length === 0) {
      setErr("Chưa tải được danh sách ca làm việc hợp lệ. Vui lòng thử tải lại trước khi gửi đơn.")
      return
    }
    if (
      !selectedShiftId ||
      selectedShiftId <= 0 ||
      !shifts.some((s) => s.id === selectedShiftId)
    ) {
      setErr("Vui lòng chọn một ca làm việc hợp lệ.")
      return
    }
    if (appliedByShiftId.has(selectedShiftId)) {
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
        jobTimeSlotId: selectedShiftId,
        coverNote: note.trim() ? note.trim() : null,
        attachCurrentCv: Boolean(currentCv && attachCv && !cvLoadError),
      })
      if (!isCurrentRequest(scope) || applyRequestRef.current !== applyReqId) return

      setModal(null)
      setNote("")
      setDone(
        `Đã gửi đơn ứng tuyển #${createdId} cho ca #${selectedShiftId} ở trạng thái Đang chờ duyệt.`,
      )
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

  const submitReport = () => {
    if (!reason) return setErr("Vui lòng chọn lý do báo cáo.")
    actions.report(jobDetail.id, reason)
    close()
    setDone("Cảm ơn bạn, báo cáo đã được gửi tới quản trị viên.")
  }

  const scrollToSection = (id: string, tab: typeof activeTab) => {
    setActiveTab(tab)
    const el = document.getElementById(id)
    if (el) {
      el.scrollIntoView({ behavior: "smooth", block: "start" })
    }
  }

  return (
    <div className="min-h-screen bg-[#f4f7fc] pb-14 pt-4 text-ink">
      <div className="mx-auto max-w-6xl px-4 sm:px-6">
        {/* 1. Breadcrumb navigation */}
        <nav className="flex items-center gap-2 text-xs sm:text-sm text-gray-500 py-2">
          <a
            href="#/jobs"
            className="flex items-center gap-1.5 font-medium hover:text-brand transition"
          >
            <span>🏠</span>
            <span>Tìm việc</span>
          </a>
          <span>&gt;</span>
          <a
            href={`#/jobs?category=${jobDetail.categoryId}`}
            className="hover:text-brand font-medium transition"
          >
            {jobDetail.categoryName}
          </a>
          <span>&gt;</span>
          <span className="font-semibold text-gray-800 truncate max-w-xs sm:max-w-md">
            {jobTitle}
          </span>
        </nav>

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
              {jobDetail.recruiter.avatarUrl ? (
                <img
                  src={jobDetail.recruiter.avatarUrl}
                  alt={companyName}
                  className="size-16 sm:size-20 shrink-0 rounded-2xl object-cover border border-gray-100 shadow-xs"
                />
              ) : (
                <div className="grid size-16 sm:size-20 shrink-0 place-items-center rounded-2xl bg-gradient-to-br from-emerald-600 via-teal-600 to-green-700 font-display text-xl sm:text-2xl font-bold text-white shadow-xs">
                  {companyInitials}
                </div>
              )}

              {/* Title & Metadata */}
              <div className="min-w-0 flex-1">
                <h1 className="font-display text-xl sm:text-2xl lg:text-[26px] font-bold leading-tight text-gray-900 tracking-tight">
                  {jobTitle}
                </h1>

                <div className="mt-1.5 flex items-center gap-1.5 text-sm text-gray-600">
                  <span className="font-semibold text-gray-900">{companyName}</span>
                  <span
                    className="inline-flex size-4 items-center justify-center rounded-full bg-blue-600 text-[10px] font-bold text-white"
                    title="Nhà tuyển dụng đã xác thực"
                  >
                    ✓
                  </span>
                </div>

                {/* Badges row */}
                <div className="mt-3 flex flex-wrap items-center gap-2">
                  {jobDetail.urgent && (
                    <span className="inline-flex items-center gap-1 rounded-full bg-[#fff1f2] border border-[#ffe4e6] px-3 py-1 text-xs font-bold text-[#e11d48]">
                      <span>⚡</span> Tuyển gấp
                    </span>
                  )}
                  <span className="inline-flex items-center gap-1 rounded-full bg-[#eff6ff] border border-[#dbeafe] px-3 py-1 text-xs font-semibold text-[#2563eb]">
                    <span>💼</span> {jobDetail.categoryName || "Part-time"}
                  </span>
                  <span className="inline-flex items-center gap-1 rounded-full bg-[#f0fdf4] border border-[#dcfce7] px-3 py-1 text-xs font-semibold text-[#16a34a]">
                    <span>👥</span> Còn {totalRemainingSlots} vị trí
                  </span>
                </div>
              </div>
            </div>

            {/* Action buttons (Lưu tin & Chia sẻ) */}
            <div className="flex items-center gap-2 self-start shrink-0">
              {user ? (
                <button
                  type="button"
                  onClick={() => actions.toggleSave(jobDetail.id)}
                  aria-pressed={isSaved}
                  className={`inline-flex items-center gap-1.5 rounded-full border px-4 py-2 text-xs font-semibold transition cursor-pointer ${
                    isSaved
                      ? "border-rose-300 bg-rose-50 text-rose-600"
                      : "border-gray-200 bg-white text-gray-700 hover:border-gray-300 hover:bg-gray-50"
                  }`}
                >
                  <span>{isSaved ? "❤️" : "🤍"}</span>
                  <span>{isSaved ? "Đã lưu" : "Lưu tin"}</span>
                </button>
              ) : (
                <a
                  href={gate}
                  className="inline-flex items-center gap-1.5 rounded-full border border-gray-200 bg-white px-4 py-2 text-xs font-semibold text-gray-700 hover:border-gray-300 hover:bg-gray-50 transition"
                >
                  <span>🤍</span>
                  <span>Lưu tin</span>
                </a>
              )}

              <button
                type="button"
                onClick={share}
                className="inline-flex items-center gap-1.5 rounded-full border border-gray-200 bg-white px-4 py-2 text-xs font-semibold text-gray-700 hover:border-gray-300 hover:bg-gray-50 transition cursor-pointer"
              >
                <span>🔗</span>
                <span>{copied ? "Đã sao chép" : "Chia sẻ"}</span>
              </button>
            </div>
          </div>

          {/* 4-column overview row inside top card */}
          <div className="mt-6 grid grid-cols-2 sm:grid-cols-4 gap-4 border-t border-gray-100 pt-5">
            {/* 1. Mức lương */}
            <div className="flex items-center gap-3">
              <div className="grid size-11 place-items-center rounded-2xl bg-emerald-50 text-emerald-600 text-lg">
                💰
              </div>
              <div>
                <p className="text-xs text-gray-500 font-medium">Mức lương</p>
                <p className="font-bold text-emerald-600 text-sm sm:text-base leading-tight mt-0.5">
                  {salaryLabel}
                </p>
              </div>
            </div>

            {/* 2. Địa điểm */}
            <div className="flex items-center gap-3">
              <div className="grid size-11 place-items-center rounded-2xl bg-blue-50 text-blue-600 text-lg">
                📍
              </div>
              <div className="min-w-0">
                <p className="text-xs text-gray-500 font-medium">Địa điểm</p>
                <p className="font-bold text-gray-900 text-sm sm:text-base leading-tight mt-0.5 truncate">
                  {districtLabel}
                </p>
              </div>
            </div>

            {/* 3. Ca làm */}
            <div className="flex items-center gap-3">
              <div className="grid size-11 place-items-center rounded-2xl bg-amber-50 text-amber-600 text-lg">
                📅
              </div>
              <div>
                <p className="text-xs text-gray-500 font-medium">Ca làm</p>
                <p className="font-bold text-gray-900 text-sm sm:text-base leading-tight mt-0.5">
                  Linh hoạt
                </p>
              </div>
            </div>

            {/* 4. Hạn ứng tuyển */}
            <div className="flex items-center gap-3">
              <div className="grid size-11 place-items-center rounded-2xl bg-rose-50 text-rose-600 text-lg">
                ⏳
              </div>
              <div>
                <p className="text-xs text-gray-500 font-medium">Hạn ứng tuyển</p>
                <p className="font-bold text-gray-900 text-sm sm:text-base leading-tight mt-0.5">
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
          <div className="space-y-6">
            <div className="rounded-3xl border border-[#e5edf8] bg-white p-6 sm:p-7 shadow-xs">
              {/* Tab Navigation Bar */}
              <div className="flex items-center gap-2 border-b border-gray-100 pb-3 text-sm font-semibold overflow-x-auto no-scrollbar">
                <button
                  type="button"
                  onClick={() => scrollToSection("section-desc", "desc")}
                  className={`flex items-center gap-1.5 pb-2.5 px-3 border-b-2 font-bold transition cursor-pointer whitespace-nowrap ${
                    activeTab === "desc"
                      ? "border-brand text-brand"
                      : "border-transparent text-gray-500 hover:text-gray-900"
                  }`}
                >
                  <span>📄</span>
                  <span>Mô tả công việc</span>
                </button>
                <button
                  type="button"
                  onClick={() => scrollToSection("section-reqs", "reqs")}
                  className={`flex items-center gap-1.5 pb-2.5 px-3 border-b-2 font-bold transition cursor-pointer whitespace-nowrap ${
                    activeTab === "reqs"
                      ? "border-brand text-brand"
                      : "border-transparent text-gray-500 hover:text-gray-900"
                  }`}
                >
                  <span>👤</span>
                  <span>Yêu cầu ứng viên</span>
                </button>
                <button
                  type="button"
                  onClick={() => scrollToSection("section-benefits", "benefits")}
                  className={`flex items-center gap-1.5 pb-2.5 px-3 border-b-2 font-bold transition cursor-pointer whitespace-nowrap ${
                    activeTab === "benefits"
                      ? "border-brand text-brand"
                      : "border-transparent text-gray-500 hover:text-gray-900"
                  }`}
                >
                  <span>🎁</span>
                  <span>Quyền lợi</span>
                </button>
                <button
                  type="button"
                  onClick={() => scrollToSection("section-shifts", "shifts")}
                  className={`flex items-center gap-1.5 pb-2.5 px-3 border-b-2 font-bold transition cursor-pointer whitespace-nowrap ${
                    activeTab === "shifts"
                      ? "border-brand text-brand"
                      : "border-transparent text-gray-500 hover:text-gray-900"
                  }`}
                >
                  <span>⏰</span>
                  <span>Danh sách ca làm ({shifts.length})</span>
                </button>
              </div>

              {/* Section 1: Mô tả công việc */}
              <section id="section-desc" className="pt-6">
                <h2 className="flex items-center gap-2 font-display text-lg font-bold text-gray-900 mb-4">
                  <span className="text-brand">📄</span>
                  <span>Mô tả công việc</span>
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

              {/* Section 2: Yêu cầu ứng viên */}
              <section id="section-reqs" className="mt-8 pt-6 border-t border-gray-100">
                <h2 className="flex items-center gap-2 font-display text-lg font-bold text-gray-900 mb-4">
                  <span className="text-brand">👤</span>
                  <span>Yêu cầu ứng viên</span>
                </h2>
                <ul className="space-y-3">
                  {requirementItems.map((item, idx) => (
                    <li key={`req-${idx}`} className="flex items-start gap-3 leading-relaxed text-gray-700 text-sm sm:text-base">
                      <span className="mt-2 size-2 shrink-0 rounded-full bg-brand" />
                      <span>{item}</span>
                    </li>
                  ))}
                </ul>
              </section>

              {/* Section 3: Tiêu chí từ NTD & Kỹ năng yêu cầu (Dữ liệu thật) */}
              {(jobDetail.candidateCriteria.length > 0 || jobDetail.requiredSkills.length > 0) && (
                <section className="mt-8 pt-6 border-t border-gray-100">
                  <h2 className="flex items-center gap-2 font-display text-lg font-bold text-gray-900 mb-4">
                    <span className="text-brand">🎯</span>
                    <span>Tiêu chí tuyển dụng từ nhà tuyển dụng</span>
                  </h2>

                  {/* Candidate Criteria */}
                  {jobDetail.candidateCriteria.length > 0 && (
                    <div className="grid gap-3 sm:grid-cols-2">
                      {jobDetail.candidateCriteria.map((c) => (
                        <div
                          key={c.id}
                          className="flex flex-col justify-between rounded-2xl border border-[#e5edf8] bg-[#f8fafd] p-4 transition hover:bg-white hover:shadow-xs"
                        >
                          <div className="flex items-start justify-between gap-2">
                            <span className="font-semibold text-gray-900 text-sm flex items-center gap-1.5">
                              <span className="text-brand">✓</span> {c.criterionName}
                            </span>
                            {c.isRequired ? (
                              <span className="rounded-full bg-rose-50 border border-rose-200 px-2.5 py-0.5 text-[11px] font-bold text-rose-600">
                                Bắt buộc
                              </span>
                            ) : (
                              <span className="rounded-full bg-blue-50 border border-blue-200 px-2.5 py-0.5 text-[11px] font-medium text-brand">
                                Ưu tiên
                              </span>
                            )}
                          </div>
                          <p className="mt-2 text-xs text-gray-600">
                            Yêu cầu cụ thể:{" "}
                            <strong className="text-gray-900 font-medium">{c.criterionValue}</strong>
                          </p>
                        </div>
                      ))}
                    </div>
                  )}

                  {/* Skills tags */}
                  {jobDetail.requiredSkills.length > 0 && (
                    <div className="mt-4 flex flex-wrap gap-2">
                      {jobDetail.requiredSkills.map((s) => (
                        <span
                          key={s.skillId}
                          className="inline-flex items-center gap-1.5 rounded-full bg-sky/70 border border-sky px-3 py-1.5 text-xs font-semibold text-brand"
                        >
                          <span>•</span>
                          <span>{s.skillName}</span>
                          {s.minimumLevel && (
                            <span className="rounded-full bg-white px-2 py-0.2 text-[10px] font-bold text-gray-700">
                              {s.minimumLevel}
                            </span>
                          )}
                        </span>
                      ))}
                    </div>
                  )}
                </section>
              )}

              {/* Section 4: Quyền lợi (4 thẻ bo tròn đồng điệu với ảnh mẫu) */}
              <section id="section-benefits" className="mt-8 pt-6 border-t border-gray-100">
                <h2 className="flex items-center gap-2 font-display text-lg font-bold text-gray-900 mb-4">
                  <span className="text-brand">🎁</span>
                  <span>Quyền lợi</span>
                </h2>

                <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
                  {/* Card 1: Thu nhập */}
                  <div className="rounded-2xl bg-[#eff6ff] p-4 text-center transition hover:shadow-xs">
                    <div className="mx-auto grid size-10 place-items-center rounded-xl bg-white text-blue-600 text-lg shadow-2xs">
                      💰
                    </div>
                    <h3 className="mt-3 text-xs sm:text-sm font-bold text-gray-900">
                      Thu nhập ổn định
                    </h3>
                    <p className="mt-1 text-xs font-semibold text-brand">{salaryLabel}</p>
                  </div>

                  {/* Card 2: Đào tạo bài bản */}
                  <div className="rounded-2xl bg-[#eff6ff] p-4 text-center transition hover:shadow-xs">
                    <div className="mx-auto grid size-10 place-items-center rounded-xl bg-white text-blue-600 text-lg shadow-2xs">
                      🎓
                    </div>
                    <h3 className="mt-3 text-xs sm:text-sm font-bold text-gray-900">
                      Đào tạo bài bản
                    </h3>
                    <p className="mt-1 text-xs text-gray-500">Kỹ năng phục vụ, ca làm</p>
                  </div>

                  {/* Card 3: Ưu đãi & cam kết */}
                  <div className="rounded-2xl bg-[#eff6ff] p-4 text-center transition hover:shadow-xs">
                    <div className="mx-auto grid size-10 place-items-center rounded-xl bg-white text-blue-600 text-lg shadow-2xs">
                      🛡️
                    </div>
                    <h3 className="mt-3 text-xs sm:text-sm font-bold text-gray-900">
                      Bảo vệ quyền lợi
                    </h3>
                    <p className="mt-1 text-xs text-gray-500">Minh bạch giờ làm CJS</p>
                  </div>

                  {/* Card 4: Lịch làm linh hoạt */}
                  <div className="rounded-2xl bg-[#eff6ff] p-4 text-center transition hover:shadow-xs">
                    <div className="mx-auto grid size-10 place-items-center rounded-xl bg-white text-blue-600 text-lg shadow-2xs">
                      📅
                    </div>
                    <h3 className="mt-3 text-xs sm:text-sm font-bold text-gray-900">
                      Lịch làm linh hoạt
                    </h3>
                    <p className="mt-1 text-xs text-gray-500">Phù hợp lịch học</p>
                  </div>
                </div>
              </section>

              {/* Section 5: Danh sách ca làm việc thực tế */}
              <section id="section-shifts" className="mt-8 pt-6 border-t border-gray-100">
                <div className="flex items-center justify-between gap-2 mb-4">
                  <h2 className="flex items-center gap-2 font-display text-lg font-bold text-gray-900">
                    <span className="text-brand">⏰</span>
                    <span>Danh sách ca làm việc thực tế</span>
                  </h2>
                  <span className="rounded-full bg-blue-50 border border-blue-200 px-3 py-1 text-xs font-semibold text-brand">
                    {shifts.length} ca mở
                  </span>
                </div>

                {shifts.length === 0 ? (
                  <div className="rounded-2xl border border-dashed border-gray-200 bg-snow px-5 py-6 text-center text-sm text-gray-500">
                    Hiện chưa có ca làm việc nào đang mở cho tin tuyển dụng này.
                  </div>
                ) : (
                  <div className="space-y-3">
                    {shifts.map((s) => {
                      const existingApp = appliedByShiftId.get(s.id)
                      const isFull = s.remainingVacancies <= 0
                      return (
                        <div
                          key={s.id}
                          className="flex flex-wrap items-center justify-between gap-4 rounded-2xl border border-gray-100 bg-[#f8fafd] p-4 transition hover:bg-white hover:border-brand/40 hover:shadow-xs"
                        >
                          <div className="flex items-center gap-3">
                            <span className="grid size-10 place-items-center rounded-xl bg-sky font-bold text-brand text-xs">
                              #{s.id}
                            </span>
                            <div>
                              <div className="flex items-center gap-2">
                                <p className="font-bold text-gray-900">
                                  {formatShiftWindowVi(s.workDate, s.startTime, s.endTime)}
                                </p>
                                <span className="text-xs text-gray-500 font-normal">
                                  ({formatWorkDateVi(s.workDate)})
                                </span>
                              </div>
                              <p className="mt-1 text-xs text-gray-600">
                                Chỉ tiêu:{" "}
                                <strong className="text-gray-900 font-semibold">
                                  Còn {s.remainingVacancies}/{s.vacancies} suất
                                </strong>
                              </p>
                            </div>
                          </div>

                          <div>
                            {existingApp ? (
                              <a
                                href="#/applications"
                                className={`inline-block rounded-full px-3.5 py-1.5 text-xs font-bold shadow-2xs ${APPLICATION_STATUS_META[existingApp.status].badgeClass}`}
                              >
                                Đã nộp · {APPLICATION_STATUS_META[existingApp.status].shortLabel}
                              </a>
                            ) : isFull ? (
                              <span className="rounded-full bg-gray-100 px-3.5 py-1.5 text-xs font-bold text-gray-500">
                                Đã đủ suất
                              </span>
                            ) : user ? (
                              <Button
                                type="button"
                                variant="ghost"
                                disabled={loadingJob || Boolean(jobLoadError)}
                                onClick={() => openApplyModal(s.id)}
                                className="!px-4 !py-2 text-xs font-bold border border-brand/30 text-brand hover:bg-sky cursor-pointer"
                              >
                                Ứng tuyển ca này →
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
                      )
                    })}
                  </div>
                )}
              </section>
            </div>
          </div>

          {/* RIGHT COLUMN: Sidebar Cards */}
          <aside className="space-y-5">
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
                    href="#/applications"
                    className="block w-full rounded-full bg-amber-400 hover:bg-amber-300 text-gray-950 font-extrabold text-center py-3.5 px-6 shadow-md transition text-sm sm:text-base"
                  >
                    Đã nộp tất cả ca · Xem đơn
                  </a>
                ) : user ? (
                  <button
                    type="button"
                    disabled={loadingJob || Boolean(jobLoadError) || availableShiftsForApply.length === 0}
                    onClick={() => openApplyModal()}
                    className="w-full rounded-full bg-[#ffd426] hover:bg-[#fed012] text-gray-950 font-extrabold text-center py-3.5 px-6 shadow-md transition text-sm sm:text-base cursor-pointer disabled:cursor-not-allowed disabled:opacity-60 flex items-center justify-center gap-2"
                  >
                    <span>⚡</span>
                    <span>
                      {loadingJob
                        ? "Đang tải ca làm..."
                        : availableShiftsForApply.length === 0
                          ? "Hiện chưa có ca trống"
                          : "Ứng tuyển ngay"}
                    </span>
                  </button>
                ) : (
                  <a
                    href={gate}
                    className="w-full rounded-full bg-[#ffd426] hover:bg-[#fed012] text-gray-950 font-extrabold text-center py-3.5 px-6 shadow-md transition text-sm sm:text-base inline-flex items-center justify-center gap-2"
                  >
                    <span>⚡</span>
                    <span>Ứng tuyển ngay</span>
                  </a>
                )}
              </div>

              {/* Secondary buttons below */}
              <div className="mt-3.5 grid grid-cols-2 gap-2 text-xs">
                <button
                  type="button"
                  onClick={() => scrollToSection("section-shifts", "shifts")}
                  className="rounded-full border border-white/30 bg-white/10 hover:bg-white/20 py-2 text-center font-medium text-white transition cursor-pointer"
                >
                  📅 Xem ca làm
                </button>
                {user ? (
                  <button
                    type="button"
                    onClick={() => setModal("report")}
                    className="rounded-full border border-white/30 bg-white/10 hover:bg-white/20 py-2 text-center font-medium text-white transition cursor-pointer"
                  >
                    💬 Báo cáo tin
                  </button>
                ) : (
                  <a
                    href={gate}
                    className="rounded-full border border-white/30 bg-white/10 hover:bg-white/20 py-2 text-center font-medium text-white transition"
                  >
                    💬 Báo cáo tin
                  </a>
                )}
              </div>

              {done && (
                <div
                  role="status"
                  className="mt-4 rounded-2xl bg-white/20 p-3 text-center text-xs font-semibold backdrop-blur-xs"
                >
                  <p>{done}</p>
                  <a href="#/applications" className="mt-1 inline-block text-amber-300 underline font-bold">
                    Xem danh sách đơn ứng tuyển →
                  </a>
                </div>
              )}
            </div>

            {/* 2. Thông tin nhà tuyển dụng (White Card) */}
            <div className="rounded-3xl border border-[#e5edf8] bg-white p-5 sm:p-6 shadow-xs">
              <h2 className="flex items-center gap-2 font-display text-base font-bold text-gray-900 mb-4">
                <span>🏢</span>
                <span>Thông tin nhà tuyển dụng</span>
              </h2>

              <div className="flex items-center justify-between gap-3">
                <div className="flex items-center gap-3 min-w-0">
                  {jobDetail.recruiter.avatarUrl ? (
                    <img
                      src={jobDetail.recruiter.avatarUrl}
                      alt={companyName}
                      className="size-11 shrink-0 rounded-full object-cover border border-gray-100"
                    />
                  ) : (
                    <div className="grid size-11 shrink-0 place-items-center rounded-full bg-gradient-to-br from-emerald-600 to-teal-700 font-bold text-white text-sm">
                      {companyInitials}
                    </div>
                  )}
                  <div className="min-w-0">
                    <p className="font-bold text-gray-900 text-sm truncate flex items-center gap-1">
                      <span>{companyName}</span>
                      <span className="size-3.5 inline-flex items-center justify-center rounded-full bg-blue-600 text-[8px] font-bold text-white">
                        ✓
                      </span>
                    </p>
                    <p className="text-xs text-gray-500 truncate">{companyTagline}</p>
                  </div>
                </div>

                <button
                  type="button"
                  onClick={() => actions.toggleSave(jobDetail.id)}
                  className="rounded-full border border-gray-200 px-3 py-1 text-xs font-semibold text-gray-700 hover:border-gray-300 hover:bg-gray-50 transition cursor-pointer shrink-0"
                >
                  {isSaved ? "Đã theo dõi" : "Theo dõi"}
                </button>
              </div>

              {/* Chi tiết phụ */}
              <div className="mt-4 space-y-2 border-t border-gray-100 pt-3 text-xs text-gray-600">
                <div className="flex items-center justify-between py-1">
                  <span className="flex items-center gap-2">
                    <span>👥</span>
                    <span>Quy mô đối tác</span>
                  </span>
                  <span className="font-semibold text-gray-900">Doanh nghiệp CJS</span>
                </div>
                <div className="flex items-center justify-between py-1">
                  <span className="flex items-center gap-2">
                    <span>📍</span>
                    <span>Khu vực</span>
                  </span>
                  <span className="font-medium text-gray-900 truncate max-w-[170px]">
                    {jobDetail.recruiter.companyAddress || jobAddress}
                  </span>
                </div>
              </div>
            </div>

            {/* 3. Địa điểm làm việc & Bản đồ (Chuẩn MapLibre/TrackAsia từ lúc tạo việc) */}
            <div className="rounded-3xl border border-[#e5edf8] bg-white p-5 sm:p-6 shadow-xs">
              <div className="flex items-start justify-between gap-2 mb-3">
                <div>
                  <h2 className="flex items-center gap-1.5 font-display text-base font-bold text-gray-900">
                    <span>📍</span>
                    <span>Địa điểm làm việc</span>
                  </h2>
                  <p className="mt-1 font-bold text-sm text-gray-900">{districtLabel}</p>
                  <p className="text-xs text-gray-500 truncate max-w-[210px]">{jobAddress}</p>
                </div>
                {jobDetail.latitude && jobDetail.longitude && (
                  <a
                    href={`https://www.google.com/maps/search/?api=1&query=${jobDetail.latitude},${jobDetail.longitude}`}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="rounded-full border border-gray-200 px-3 py-1 text-xs font-semibold text-brand hover:border-brand hover:bg-sky/40 transition shrink-0 inline-flex items-center gap-1"
                  >
                    <span>Xem bản đồ</span>
                    <span>↗</span>
                  </a>
                )}
              </div>

              {/* Map Widget (Dùng chung công nghệ MapLibre & TrackAsia như lúc tạo việc) */}
              {jobDetail.latitude && jobDetail.longitude ? (
                <div className="mt-3">
                  <JobLocationMap
                    latitude={jobDetail.latitude}
                    longitude={jobDetail.longitude}
                    address={jobAddress}
                    companyName={companyName}
                    heightClass="h-48 sm:h-52"
                  />
                </div>
              ) : (
                <div className="mt-3 rounded-2xl border border-dashed border-gray-200 bg-snow p-4 text-center text-xs text-gray-500">
                  📍 Địa chỉ: {jobAddress} (Chưa có tọa độ GPS)
                </div>
              )}
            </div>

            {/* 4. Lưu ý an toàn khi ứng tuyển (Thẻ màu vàng kem) */}
            <div className="rounded-3xl border border-amber-200/80 bg-[#fffbeb] p-5 shadow-xs">
              <h3 className="flex items-center gap-1.5 font-display text-xs font-bold text-amber-900">
                <span>ⓘ</span>
                <span>Lưu ý an toàn khi ứng tuyển</span>
              </h3>
              <p className="mt-2 text-xs leading-relaxed text-amber-800">
                Tuyệt đối <strong>KHÔNG</strong> nộp bất kỳ khoản phí nào (đặt cọc, giữ chỗ, mua đồng
                phục, phí đào tạo...). Nếu phát hiện tin đăng có dấu hiệu bất thường, vui lòng báo
                cáo cho CampusJob.
              </p>
            </div>
          </aside>
        </div>

        {/* Việc làm tương tự */}
        {similarJobs.length > 0 && (
          <section className="mt-14">
            <div className="mb-5 flex flex-wrap items-end justify-between gap-2">
              <h2 className="font-display text-2xl font-bold text-navy">Việc làm tương tự</h2>
              <a href="#/jobs" className="text-sm font-semibold text-brand hover:underline">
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
          <Modal title="Ứng tuyển theo ca làm việc" onClose={close}>
            <p className="text-sm text-ink-soft">
              <strong className="text-navy">{jobTitle}</strong> · {companyName}
            </p>

            <fieldset className="mt-5">
              <legend className="text-sm font-semibold text-navy">
                1. Chọn ca làm việc muốn ứng tuyển
              </legend>
              {shifts.length === 0 ? (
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
                            <p className="font-semibold text-navy">
                              Ca #{s.id} · {formatShiftWindowVi(s.workDate, s.startTime, s.endTime)}
                            </p>
                            <p className="text-xs text-ink-soft">
                              Còn {s.remainingVacancies}/{s.vacancies} suất
                            </p>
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
                  <a href="#/me" className="font-semibold text-brand underline">
                    mở Hồ sơ của tôi
                  </a>{" "}
                  để tải CV PDF trước khi nộp.
                </div>
              )}
            </div>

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
          <Modal title="Báo cáo tin tuyển dụng" onClose={close}>
            <fieldset>
              <legend className="text-sm font-semibold">Lý do báo cáo</legend>
              <div className="mt-2 space-y-2">
                {[
                  "Yêu cầu đặt cọc hoặc thu phí",
                  "Thông tin sai lệch hoặc lừa đảo",
                  "Nội dung không phù hợp",
                  "Khác",
                ].map((r) => (
                  <label
                    key={r}
                    className="flex cursor-pointer items-center gap-3 rounded-2xl border-2 border-rule px-4 py-2.5 text-sm has-[:checked]:border-brand has-[:checked]:bg-sky"
                  >
                    <input
                      type="radio"
                      name="reason"
                      checked={reason === r}
                      onChange={() => setReason(r)}
                      className="accent-[var(--color-brand)]"
                    />
                    {r}
                  </label>
                ))}
              </div>
            </fieldset>
            <textarea
              value={detail}
              onChange={(e) => setDetail(e.target.value)}
              rows={3}
              className={`${areaCls} mt-4`}
              placeholder="Mô tả thêm (không bắt buộc)"
              aria-label="Mô tả thêm"
            />
            {err && (
              <p role="alert" className="mt-3 text-sm text-danger">
                {err}
              </p>
            )}
            <div className="mt-6 flex justify-end gap-3">
              <Button type="button" variant="ghost" onClick={close}>
                Hủy
              </Button>
              <Button type="button" onClick={submitReport}>
                Gửi báo cáo
              </Button>
            </div>
          </Modal>
        )}
      </div>
    </div>
  )
}
