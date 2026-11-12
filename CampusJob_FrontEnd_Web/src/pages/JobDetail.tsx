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
import { Button, linkBtn } from "../components/ui"
import { actions, useStore } from "../store"

function Block({
  title,
  children,
  badge,
}: {
  title: string
  children: React.ReactNode
  badge?: React.ReactNode
}) {
  return (
    <section className="border-t border-rule py-8">
      <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
        <h2 className="font-display text-2xl font-bold text-navy">{title}</h2>
        {badge}
      </div>
      {children}
    </section>
  )
}

function Bullets({ items }: { items: string[] }) {
  return (
    <ul className="space-y-3">
      {items.map((t, idx) => (
        <li key={`${idx}-${t}`} className="flex items-start gap-3 leading-relaxed">
          <span className="mt-2 size-2 shrink-0 rounded-full bg-brand" />
          <span className="text-ink">{t}</span>
        </li>
      ))}
    </ul>
  )
}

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

  if (loadingJob && !jobDetail) {
    return (
      <div className="mx-auto max-w-xl px-5 py-24 text-center" role="status">
        <div className="mx-auto size-10 animate-spin rounded-full border-3 border-brand border-t-transparent" />
        <h1 className="mt-4 font-display text-2xl font-bold text-navy">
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
      <div className="mx-auto max-w-xl px-5 py-24 text-center">
        <h1 className="font-display text-3xl font-bold text-navy">Không tìm thấy tin tuyển dụng</h1>
        <p className="mt-3 text-ink-soft">Tin này có thể đã hết hạn hoặc bị gỡ.</p>
        <a href="#/jobs" className={`${linkBtn()} mt-6 inline-block`}>
          Quay lại danh sách việc làm
        </a>
      </div>
    )
  }

  if (jobLoadError && !jobDetail) {
    return (
      <div className="mx-auto max-w-xl px-5 py-24 text-center" role="alert">
        <h1 className="font-display text-2xl font-bold text-navy">
          Không thể tải thông tin tin tuyển dụng
        </h1>
        <p className="mt-3 text-sm text-danger">{jobLoadError}</p>
        <div className="mt-6 flex flex-wrap justify-center gap-3">
          <Button type="button" onClick={() => void loadJobDetail()}>
            Thử lại
          </Button>
          <a href="#/jobs" className={linkBtn("ghost")}>
            Quay lại danh sách việc làm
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
  const createdDateLabel = formatWorkDateVi(jobDetail.createdAtUtc)

  const totalSlots = shifts.reduce((sum, s) => sum + Math.max(0, s.vacancies), 0)
  const totalRemainingSlots = shifts.reduce(
    (sum, s) => sum + Math.max(0, s.remainingVacancies),
    0,
  )
  const shiftSummaryLabel =
    shifts.length > 0
      ? `${shifts.length} ca làm việc khả dụng`
      : "Chưa có ca làm việc đang mở"
  const shiftDaysLabel =
    shifts.length > 0
      ? formatShiftWindowVi(shifts[0].workDate, shifts[0].startTime, shifts[0].endTime)
      : "Lịch ca theo lịch tuyển"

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

  const facts = [
    ["Địa điểm", jobAddress, "Địa chỉ khu vực làm việc thực tế"],
    ["Mức lương", salaryLabel, "Thanh toán theo giờ làm ca thực tế"],
    [
      "Thời gian làm việc",
      shiftSummaryLabel,
      shifts.length > 0 ? shiftDaysLabel : "Theo lịch phân ca",
    ],
    ["Hạn nộp hồ sơ", deadlineLabel, "Hạn chót tiếp nhận hồ sơ"],
  ]

  return (
    <div className="mx-auto max-w-6xl px-5 py-8">
      {/* Breadcrumb Navigation - consistent with site-wide header */}
      <div className="flex flex-wrap items-center justify-between gap-3 text-sm text-ink-soft">
        <nav className="flex items-center gap-1.5 flex-wrap">
          <a href="#/jobs" className="hover:text-brand font-medium">
            Việc làm
          </a>
          <span>/</span>
          <a
            href={`#/jobs?category=${jobDetail.categoryId}`}
            className="hover:text-brand font-medium"
          >
            {jobDetail.categoryName}
          </a>
          <span>/</span>
          <span className="text-navy font-semibold max-w-sm truncate">{jobTitle}</span>
        </nav>
        <a
          href="#/jobs"
          className="inline-flex items-center gap-1.5 font-medium text-ink hover:text-brand transition"
        >
          <span>←</span>
          <span>Quay lại danh sách việc làm</span>
        </a>
      </div>

      {jobLoadError && (
        <div
          role="alert"
          className="mt-4 flex flex-wrap items-center justify-between gap-3 rounded-2xl bg-danger/10 px-4 py-3 text-sm font-medium text-danger"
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

      {/* Hero Header Section */}
      <div className="mt-6 grid gap-6 lg:grid-cols-[1fr_320px]">
        <div className="rounded-3xl border border-rule bg-white p-7 shadow-xs">
          {/* Top Badges */}
          <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
            <div className="flex flex-wrap items-center gap-2">
              <span className="rounded-full bg-sky px-3 py-1 font-semibold text-brand">
                {jobDetail.categoryName || "Part-time"}
              </span>
              {jobDetail.urgent && (
                <span className="rounded-full bg-rose-50 border border-rose-200 px-3 py-1 font-bold text-rose-600 flex items-center gap-1">
                  <span>🔥</span> Tuyển gấp
                </span>
              )}
              {shifts.length > 0 && totalRemainingSlots > 0 ? (
                <span className="rounded-full bg-mint px-3 py-1 font-semibold text-[#12793a]">
                  ● Đang mở tuyển
                </span>
              ) : (
                <span className="rounded-full bg-mist px-3 py-1 font-semibold text-ink-soft">
                  ● Đã đủ suất
                </span>
              )}
              <span className="font-mono text-ink-soft">Mã tin: CJS-JOB-{jobDetail.id}</span>
            </div>
            <span className="text-xs font-medium text-emerald-700 bg-emerald-50 px-2.5 py-1 rounded-full border border-emerald-200">
              ✓ Đối tác xác thực CampusJob
            </span>
          </div>

          {/* Job Title */}
          <h1 className="mt-5 font-display text-2xl font-bold leading-tight tracking-tight text-navy sm:text-3xl lg:text-4xl">
            {jobTitle}
          </h1>

          {/* Company Profile Header */}
          <div className="mt-4 flex items-center gap-3.5 border-b border-rule pb-5">
            {jobDetail.recruiter.avatarUrl ? (
              <img
                src={jobDetail.recruiter.avatarUrl}
                alt={companyName}
                className="size-12 rounded-2xl object-cover border border-rule shadow-xs"
              />
            ) : (
              <div className="grid size-12 place-items-center rounded-2xl bg-gradient-to-br from-blue-600 to-indigo-700 font-display text-sm font-bold text-white shadow-xs">
                {companyInitials}
              </div>
            )}
            <div className="min-w-0 flex-1">
              <p className="font-bold text-navy truncate">{companyName}</p>
              <p className="text-xs text-ink-soft truncate">
                {companyTagline} · Đăng ngày {createdDateLabel}
              </p>
            </div>
          </div>

          {/* 4-Fact Metrics Grid */}
          <dl className="mt-5 grid gap-px overflow-hidden rounded-2xl bg-rule sm:grid-cols-2">
            {facts.map(([k, v, s]) => (
              <div key={k} className="bg-snow p-4 transition-colors hover:bg-white">
                <dt className="text-[11px] font-semibold uppercase tracking-[0.14em] text-ink-soft">
                  {k}
                </dt>
                <dd className="mt-1 font-bold text-navy text-base">{v}</dd>
                <dd className="mt-0.5 text-xs text-ink-soft">{s}</dd>
              </div>
            ))}
          </dl>
        </div>

        {/* Aside Action Card */}
        <aside className="h-fit rounded-3xl bg-gradient-to-br from-[#1b55e2] to-[#2563eb] p-6 text-white shadow-xl shadow-blue-500/10">
          <div className="mb-4">
            <span className="text-[11px] font-bold uppercase tracking-wider text-blue-200">
              Mức lương ứng tuyển
            </span>
            <p className="mt-1 font-display text-3xl font-extrabold text-white">
              {salaryLabel}
            </p>
          </div>

          {allShiftsApplied ? (
            <a
              href="#/applications"
              className={`${linkBtn("accent")} w-full text-center font-bold`}
            >
              Đã nộp tất cả ca · Xem đơn
            </a>
          ) : user ? (
            <button
              type="button"
              disabled={loadingJob || Boolean(jobLoadError) || availableShiftsForApply.length === 0}
              onClick={() => openApplyModal()}
              className={`${linkBtn("accent")} w-full font-bold shadow-md disabled:cursor-not-allowed disabled:opacity-60 cursor-pointer`}
            >
              {loadingJob
                ? "Đang tải ca làm..."
                : availableShiftsForApply.length === 0
                  ? "Hiện chưa có ca trống"
                  : "Ứng tuyển theo ca →"}
            </button>
          ) : (
            <a
              href={gate}
              className={`${linkBtn("accent")} w-full text-center font-bold shadow-md inline-block`}
            >
              Ứng tuyển ngay →
            </a>
          )}

          <p className="mt-3 text-center text-xs text-snow/85 leading-relaxed">
            {user
              ? appliedByShiftId.size > 0
                ? `Bạn đã nộp đơn cho ${appliedByShiftId.size}/${shifts.length} ca của tin này.`
                : "Chọn ca làm phù hợp với bạn; đính kèm CV là tùy chọn."
              : "Đăng nhập để chọn ca ứng tuyển và theo dõi kết quả"}
          </p>

          {appliedByShiftId.size > 0 && (
            <a
              href="#/applications"
              className="mt-2 block text-center text-xs font-bold text-sun underline underline-offset-4"
            >
              Mở lịch sử ứng tuyển của tôi →
            </a>
          )}

          <div className="mt-5 grid grid-cols-2 gap-2">
            {user ? (
              <button
                type="button"
                onClick={() => actions.toggleSave(jobDetail.id)}
                aria-pressed={isSaved}
                className={`rounded-full px-3 py-2.5 text-center text-xs font-bold transition-all cursor-pointer ${
                  isSaved
                    ? "bg-white text-navy shadow-sm"
                    : "border border-white/30 text-white hover:bg-white/15"
                }`}
              >
                {isSaved ? "❤️ Đã lưu tin" : "🤍 Lưu tin"}
              </button>
            ) : (
              <a
                href={gate}
                className="rounded-full border border-white/30 px-3 py-2.5 text-center text-xs font-bold hover:bg-white/15"
              >
                🤍 Lưu tin
              </a>
            )}
            <button
              type="button"
              onClick={share}
              className="rounded-full border border-white/30 px-3 py-2.5 text-center text-xs font-bold hover:bg-white/15 cursor-pointer"
            >
              {copied ? "✓ Đã sao chép" : "🔗 Chia sẻ"}
            </button>
          </div>

          {user ? (
            <button
              type="button"
              onClick={() => setModal("report")}
              className="mt-4 block w-full text-center text-xs text-white/70 underline underline-offset-4 hover:text-white cursor-pointer"
            >
              Báo cáo tin tuyển dụng này
            </button>
          ) : (
            <a
              href={gate}
              className="mt-4 block text-center text-xs text-white/70 underline underline-offset-4 hover:text-white"
            >
              Báo cáo tin tuyển dụng này
            </a>
          )}

          {done && (
            <div
              role="status"
              className="mt-4 rounded-2xl bg-white/20 p-3 text-center text-xs font-semibold backdrop-blur-xs"
            >
              <p>{done}</p>
              <a href="#/applications" className="mt-1 inline-block text-sun underline">
                Xem danh sách đơn ứng tuyển →
              </a>
            </div>
          )}
        </aside>
      </div>

      {/* Main Body Content Blocks */}
      <div className="mt-6 grid gap-6 lg:grid-cols-[1fr_320px]">
        <div className="rounded-3xl border border-rule bg-white px-7 shadow-xs">
          {/* Mô tả công việc - Real Description Data */}
          <Block title="Mô tả công việc">
            <Bullets items={descriptionItems} />
          </Block>

          {/* Yêu cầu công việc - Real Requirements Data */}
          <Block title="Yêu cầu công việc">
            <Bullets items={requirementItems} />
          </Block>

          {/* Tiêu chí ứng tuyển từ nhà tuyển dụng - Real Candidate Criteria Data */}
          {jobDetail.candidateCriteria.length > 0 && (
            <Block
              title="Tiêu chí ứng tuyển từ nhà tuyển dụng"
              badge={
                <span className="rounded-full bg-sky px-3 py-1 text-xs font-semibold text-brand">
                  {jobDetail.candidateCriteria.length} tiêu chí
                </span>
              }
            >
              <div className="grid gap-3 sm:grid-cols-2">
                {jobDetail.candidateCriteria.map((c) => (
                  <div
                    key={c.id}
                    className="flex flex-col justify-between rounded-2xl border border-rule bg-snow p-4 transition-all hover:border-brand/40 hover:bg-white"
                  >
                    <div className="flex items-start justify-between gap-2">
                      <div className="flex items-center gap-2">
                        <span className="grid size-6 place-items-center rounded-lg bg-sky text-brand text-xs font-bold">
                          ✓
                        </span>
                        <span className="font-semibold text-navy text-sm">
                          {c.criterionName}
                        </span>
                      </div>
                      {c.isRequired ? (
                        <span className="rounded-full bg-rose-50 border border-rose-200 px-2.5 py-0.5 text-[11px] font-bold text-rose-600">
                          Bắt buộc
                        </span>
                      ) : (
                        <span className="rounded-full bg-sky/70 border border-sky px-2.5 py-0.5 text-[11px] font-medium text-brand">
                          Ưu tiên
                        </span>
                      )}
                    </div>
                    <p className="mt-2.5 text-sm text-ink-soft">
                      Yêu cầu cụ thể:{" "}
                      <strong className="font-medium text-ink">{c.criterionValue}</strong>
                    </p>
                  </div>
                ))}
              </div>
            </Block>
          )}

          {/* Kỹ năng yêu cầu - Real Required Skills Data */}
          {jobDetail.requiredSkills.length > 0 && (
            <Block
              title="Kỹ năng ưu tiên"
              badge={
                <span className="rounded-full bg-sky px-3 py-1 text-xs font-semibold text-brand">
                  {jobDetail.requiredSkills.length} kỹ năng
                </span>
              }
            >
              <div className="flex flex-wrap gap-2.5">
                {jobDetail.requiredSkills.map((skill) => (
                  <div
                    key={skill.skillId}
                    className="flex items-center gap-2 rounded-2xl border border-rule bg-snow px-3.5 py-2 text-sm font-medium text-navy hover:border-brand/40 hover:bg-white transition"
                  >
                    <span className="size-2 rounded-full bg-brand" />
                    <span>{skill.skillName}</span>
                    {skill.minimumLevel && (
                      <span className="rounded-full bg-sky px-2 py-0.5 text-[11px] font-bold text-brand">
                        {skill.minimumLevel}
                      </span>
                    )}
                  </div>
                ))}
              </div>
            </Block>
          )}

          {/* Danh sách ca làm việc - Real Shifts Data */}
          <Block
            title="Thời gian & Danh sách ca làm việc"
            badge={
              <span className="rounded-full bg-sky px-3 py-1 text-xs font-semibold text-brand">
                {shifts.length} ca khả dụng
              </span>
            }
          >
            <div className="grid gap-3 sm:grid-cols-3">
              <div className="rounded-2xl border border-rule bg-snow p-3.5">
                <dt className="text-[11px] font-semibold uppercase tracking-[0.14em] text-ink-soft">
                  Tổng số ca mở
                </dt>
                <dd className="mt-1 font-display text-lg font-bold text-navy">
                  {shifts.length} ca làm
                </dd>
                <dd className="text-xs text-ink-soft">Phân ca linh hoạt cho sinh viên</dd>
              </div>
              <div className="rounded-2xl border border-rule bg-snow p-3.5">
                <dt className="text-[11px] font-semibold uppercase tracking-[0.14em] text-ink-soft">
                  Tổng chỉ tiêu tuyển
                </dt>
                <dd className="mt-1 font-display text-lg font-bold text-navy">
                  {totalSlots} nhân sự
                </dd>
                <dd className="text-xs text-ink-soft">Còn {totalRemainingSlots} suất trống</dd>
              </div>
              <div className="rounded-2xl border border-rule bg-snow p-3.5">
                <dt className="text-[11px] font-semibold uppercase tracking-[0.14em] text-ink-soft">
                  Thù lao ca làm
                </dt>
                <dd className="mt-1 font-display text-lg font-bold text-emerald-700">
                  {salaryLabel}
                </dd>
                <dd className="text-xs text-ink-soft">Thanh toán theo giờ làm ca thực tế</dd>
              </div>
            </div>

            <div className="mt-6 space-y-3">
              <div className="flex items-center justify-between">
                <h3 className="text-xs font-bold uppercase tracking-wider text-ink-soft">
                  Các ca làm việc đang mở ({shifts.length})
                </h3>
                {loadingJob && (
                  <span className="text-xs text-ink-soft">Đang đồng bộ ca...</span>
                )}
              </div>

              {shifts.length === 0 ? (
                <div className="rounded-2xl border border-dashed border-rule bg-snow px-5 py-6 text-center text-sm text-ink-soft">
                  Hiện chưa có ca làm việc nào đang mở cho tin tuyển dụng này.
                </div>
              ) : (
                <div className="space-y-2.5">
                  {shifts.map((s) => {
                    const existingApp = appliedByShiftId.get(s.id)
                    const isFull = s.remainingVacancies <= 0
                    return (
                      <div
                        key={s.id}
                        className="flex flex-wrap items-center justify-between gap-4 rounded-2xl border border-rule bg-white p-4 shadow-xs transition hover:border-brand/40 hover:shadow-sm"
                      >
                        <div className="flex items-center gap-3">
                          <span className="grid size-10 place-items-center rounded-xl bg-sky font-bold text-brand text-xs">
                            #{s.id}
                          </span>
                          <div>
                            <div className="flex items-center gap-2">
                              <p className="font-bold text-navy">
                                {formatShiftWindowVi(s.workDate, s.startTime, s.endTime)}
                              </p>
                              <span className="text-xs text-ink-soft font-normal">
                                ({formatWorkDateVi(s.workDate)})
                              </span>
                            </div>
                            <div className="mt-1 flex items-center gap-3 text-xs text-ink-soft">
                              <span>
                                Chỉ tiêu:{" "}
                                <strong className="text-navy font-semibold">
                                  Còn {s.remainingVacancies}/{s.vacancies} suất
                                </strong>
                              </span>
                              {jobDetail.salaryPerHour && (
                                <>
                                  <span>•</span>
                                  <span className="text-emerald-700 font-semibold">
                                    {salaryLabel}
                                  </span>
                                </>
                              )}
                            </div>
                          </div>
                        </div>

                        <div>
                          {existingApp ? (
                            <a
                              href="#/applications"
                              className={`inline-block rounded-full px-3.5 py-1.5 text-xs font-bold shadow-xs ${APPLICATION_STATUS_META[existingApp.status].badgeClass}`}
                            >
                              Đã nộp · {APPLICATION_STATUS_META[existingApp.status].shortLabel}
                            </a>
                          ) : isFull ? (
                            <span className="rounded-full bg-mist px-3.5 py-1.5 text-xs font-bold text-ink-soft">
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

              <p className="mt-4 rounded-2xl bg-sky/60 border border-sky px-4 py-3 text-xs leading-relaxed text-ink-soft">
                💡 <strong>Lịch ca linh hoạt:</strong> Sinh viên có thể nộp đơn riêng cho từng ca
                phù hợp với thời khóa biểu học tập. Mỗi ca được quản lý và duyệt độc lập.
              </p>
            </div>
          </Block>

          {/* Địa điểm làm việc & Bản đồ - Real Address & Real Geocoordinates */}
          <Block title="Địa điểm làm việc & Bản đồ">
            <div className="space-y-4">
              <div className="flex flex-wrap items-start justify-between gap-3 rounded-2xl border border-rule bg-snow p-4">
                <div>
                  <p className="text-xs font-semibold uppercase tracking-wider text-ink-soft">
                    Địa chỉ làm việc thực tế
                  </p>
                  <p className="mt-1 font-semibold text-navy text-base">{jobAddress}</p>
                  <p className="mt-0.5 text-xs text-ink-soft">
                    Đơn vị: {companyName}
                    {jobDetail.latitude && jobDetail.longitude && (
                      <span>
                        {" "}
                        · Tọa độ: {jobDetail.latitude.toFixed(5)}, {jobDetail.longitude.toFixed(5)}
                      </span>
                    )}
                  </p>
                </div>
                {jobDetail.latitude && jobDetail.longitude && (
                  <a
                    href={`https://www.google.com/maps/search/?api=1&query=${jobDetail.latitude},${jobDetail.longitude}`}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="inline-flex items-center gap-1.5 rounded-full bg-white px-4 py-2 text-xs font-bold text-brand border border-rule shadow-xs hover:bg-sky transition"
                  >
                    <span>Xem Google Maps</span>
                    <span>↗</span>
                  </a>
                )}
              </div>

              {jobDetail.latitude && jobDetail.longitude ? (
                <div className="overflow-hidden rounded-2xl border border-rule bg-snow shadow-xs">
                  <iframe
                    title={`Bản đồ vị trí làm việc tại ${jobAddress}`}
                    width="100%"
                    height="280"
                    frameBorder="0"
                    scrolling="no"
                    marginHeight={0}
                    marginWidth={0}
                    src={`https://www.openstreetmap.org/export/embed.html?bbox=${(
                      jobDetail.longitude - 0.015
                    ).toFixed(6)}%2C${(jobDetail.latitude - 0.01).toFixed(6)}%2C${(
                      jobDetail.longitude + 0.015
                    ).toFixed(6)}%2C${(jobDetail.latitude + 0.01).toFixed(6)}&layer=mapnik&marker=${jobDetail.latitude.toFixed(
                      6,
                    )}%2C${jobDetail.longitude.toFixed(6)}`}
                    className="w-full"
                  />
                  <div className="flex flex-wrap items-center justify-between gap-3 bg-white px-4 py-2.5 text-xs text-ink-soft border-t border-rule">
                    <span>Vị trí thực tế trên bản đồ ({jobAddress})</span>
                    <div className="flex items-center gap-3">
                      <a
                        href={`https://www.openstreetmap.org/?mlat=${jobDetail.latitude}&mlon=${jobDetail.longitude}#map=16/${jobDetail.latitude}/${jobDetail.longitude}`}
                        target="_blank"
                        rel="noopener noreferrer"
                        className="font-medium text-brand hover:underline"
                      >
                        Mở OpenStreetMap ↗
                      </a>
                      <span>•</span>
                      <a
                        href={`https://www.google.com/maps/search/?api=1&query=${jobDetail.latitude},${jobDetail.longitude}`}
                        target="_blank"
                        rel="noopener noreferrer"
                        className="font-semibold text-brand hover:underline"
                      >
                        Chỉ đường Google Maps ↗
                      </a>
                    </div>
                  </div>
                </div>
              ) : (
                <div className="rounded-2xl border border-dashed border-rule bg-snow p-6 text-center text-sm text-ink-soft">
                  Vị trí làm việc: {jobAddress} (Chưa có tọa độ số)
                </div>
              )}
            </div>
          </Block>
        </div>

        {/* Aside Sidebar details */}
        <aside className="space-y-6">
          {/* Tóm tắt công việc - Real Database Info */}
          <div className="rounded-3xl border border-rule bg-white p-6 shadow-xs">
            <h2 className="font-display text-lg font-bold text-navy">Tóm tắt công việc</h2>
            <dl className="mt-4 divide-y divide-rule text-sm">
              <div className="flex justify-between gap-4 py-2.5">
                <dt className="text-ink-soft">Mức lương</dt>
                <dd className="text-right font-bold text-emerald-700">{salaryLabel}</dd>
              </div>
              <div className="flex justify-between gap-4 py-2.5">
                <dt className="text-ink-soft">Cách tính lương</dt>
                <dd className="text-right font-medium text-navy">Theo giờ ca thực tế</dd>
              </div>
              <div className="flex justify-between gap-4 py-2.5">
                <dt className="text-ink-soft">Số ca đang mở</dt>
                <dd className="text-right font-medium text-navy">{shifts.length} ca</dd>
              </div>
              <div className="flex justify-between gap-4 py-2.5">
                <dt className="text-ink-soft">Tổng chỉ tiêu</dt>
                <dd className="text-right font-medium text-navy">{totalSlots} nhân sự</dd>
              </div>
              <div className="flex justify-between gap-4 py-2.5">
                <dt className="text-ink-soft">Suất còn nhận</dt>
                <dd className="text-right font-bold text-brand">{totalRemainingSlots} suất</dd>
              </div>
              <div className="flex justify-between gap-4 py-2.5">
                <dt className="text-ink-soft">Ngành nghề</dt>
                <dd className="text-right font-medium text-navy">{jobDetail.categoryName}</dd>
              </div>
              <div className="flex justify-between gap-4 py-2.5">
                <dt className="text-ink-soft">Hạn nộp hồ sơ</dt>
                <dd className="text-right font-medium text-navy">{deadlineLabel}</dd>
              </div>
              <div className="flex justify-between gap-4 py-2.5">
                <dt className="text-ink-soft">Ngày đăng</dt>
                <dd className="text-right font-medium text-navy">{createdDateLabel}</dd>
              </div>
            </dl>
          </div>

          {/* Thông tin nhà tuyển dụng - Real Recruiter Info */}
          <div className="rounded-3xl border border-rule bg-white p-6 shadow-xs">
            <h2 className="font-display text-xs font-bold uppercase tracking-wider text-ink-soft mb-3">
              Nhà tuyển dụng
            </h2>
            <div className="flex items-center gap-3">
              {jobDetail.recruiter.avatarUrl ? (
                <img
                  src={jobDetail.recruiter.avatarUrl}
                  alt={companyName}
                  className="size-12 rounded-2xl object-cover border border-rule"
                />
              ) : (
                <span className="grid size-12 place-items-center rounded-2xl bg-gradient-to-br from-blue-600 to-indigo-700 font-display text-sm font-bold text-white shadow-xs">
                  {companyInitials}
                </span>
              )}
              <div className="min-w-0 flex-1">
                <p className="font-bold text-navy truncate">{companyName}</p>
                <p className="text-xs text-ink-soft truncate">{companyTagline}</p>
              </div>
            </div>
            {jobDetail.recruiter.companyAddress && (
              <p className="mt-3 text-xs text-ink-soft border-t border-rule pt-3">
                📍 Trụ sở: {jobDetail.recruiter.companyAddress}
              </p>
            )}
            <div className="mt-3 flex items-center justify-between text-[11px] text-ink-soft border-t border-rule pt-2.5">
              <span>Mã đối tác</span>
              <span className="font-mono font-medium text-navy">
                CJS-REC-
                {jobDetail.recruiter.id
                  ? jobDetail.recruiter.id.slice(0, 8).toUpperCase()
                  : "PARTNER"}
              </span>
            </div>
          </div>

          {/* Lưu ý an toàn lao động */}
          <div className="rounded-2xl border-l-4 border-amber-400 bg-amber-50/70 p-4 text-xs leading-relaxed text-amber-950">
            <strong className="block font-bold text-amber-900 mb-1">
              🛡️ Lưu ý an toàn cho sinh viên
            </strong>
            Tuyệt đối <strong>KHÔNG</strong> nộp bất kỳ khoản phí đặt cọc, giữ chỗ, mua đồng phục
            hay phí đào tạo nào. Nếu phát hiện dấu hiệu bất thường, vui lòng bấm Báo cáo tin ngay.
          </div>
        </aside>
      </div>

      {/* Việc làm tương tự - Real category based jobs */}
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

      {/* Apply for Shift with Optional CV Modal */}
      {modal === "apply" && (
        <Modal title="Ứng tuyển theo ca làm việc" onClose={close}>
          <p className="text-sm text-ink-soft">
            <strong className="text-navy">{jobTitle}</strong> · {companyName}
          </p>

          {/* Shift Selector */}
          <fieldset className="mt-5">
            <legend className="text-sm font-semibold text-navy">
              1. Chọn ca làm việc muốn ứng tuyển
            </legend>
            {jobLoadError ? (
              <div
                role="alert"
                className="mt-2 rounded-2xl border border-danger/30 bg-danger/10 p-3.5 text-xs text-danger"
              >
                <p className="font-semibold">
                  Không thể tải danh sách ca làm việc: {jobLoadError}
                </p>
                <Button
                  type="button"
                  variant="ghost"
                  onClick={() => void loadJobDetail()}
                  className="mt-2 !px-3.5 !py-1 text-xs"
                >
                  Thử lại tải ca làm việc
                </Button>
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

          {/* Cover Note (max 1000 chars) */}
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

      {/* Modal Báo cáo */}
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
  )
}
