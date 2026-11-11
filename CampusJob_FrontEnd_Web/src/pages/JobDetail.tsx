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

function Block({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <section className="border-t border-rule py-8">
      <h2 className="mb-4 font-display text-2xl font-bold text-navy">{title}</h2>
      {children}
    </section>
  )
}

function Bullets({ items }: { items: string[] }) {
  return (
    <ul className="space-y-3">
      {items.map((t, idx) => (
        <li key={`${idx}-${t}`} className="flex gap-3 leading-relaxed">
          <span className="mt-2.5 h-px w-4 shrink-0 bg-brand" />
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
  const { user, saved, removedSavedIds = [] } = useStore()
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
    void jobsApi.getJobs({ categoryId: relatedCategoryId, page: 1, pageSize: 4 })
      .then(({ items }) => {
        if (active) setSimilarJobs(items.filter((job) => job.id !== id).slice(0, 3))
      })
      .catch(() => {
        if (active) setSimilarJobs([])
      })
    return () => { active = false }
  }, [id, relatedCategoryId])

  const [modal, setModal] = useState<null | "apply" | "report">(null)
  const [selectedShiftId, setSelectedShiftId] = useState<number | null>(null)
  const [myApps, setMyApps] = useState<ApplicationSummaryDto[]>([])

  // 09.03 — Optional CV attachment & Cover Note states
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

  // Map applications by jobTimeSlotId for 09.06 Per-shift Uniqueness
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
        <h1 className="font-display text-2xl font-bold text-navy">
          Đang tải thông tin tin tuyển dụng...
        </h1>
        <p className="mt-2 text-sm text-ink-soft">
          Hệ thống đang đồng bộ chi tiết công việc và danh sách ca làm việc khả dụng.
        </p>
      </div>
    )
  }

  if (jobNotFound) {
    return (
      <div className="mx-auto max-w-xl px-5 py-24 text-center">
        <h1 className="font-display text-3xl">Không tìm thấy tin tuyển dụng</h1>
        <p className="mt-3 text-ink-soft">Tin này có thể đã hết hạn hoặc bị gỡ.</p>
        <a href="#/jobs" className={`${linkBtn()} mt-6`}>
          Quay lại danh sách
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
  const jobAddress = jobDetail.address || jobDetail.recruiter.companyAddress || "Đang cập nhật địa điểm"
  const districtLabel = jobAddress.split(",")[0]?.trim() || "Khu vực làm việc"
  const salaryLabel = formatShiftSalaryVi(jobDetail.salaryPerHour)
  const deadlineLabel = jobDetail.expiredAtUtc
    ? formatWorkDateVi(jobDetail.expiredAtUtc)
    : "Đang tiếp nhận"
  const totalSlots = shifts.reduce((sum, s) => sum + Math.max(0, s.vacancies), 0)
  const shiftSummaryLabel =
    shifts.length > 0
      ? `${shifts.length} ca làm việc khả dụng`
      : "Chưa có ca làm việc đang mở"
  const shiftDaysLabel =
    shifts.length > 0
      ? formatShiftWindowVi(shifts[0].workDate, shifts[0].startTime, shifts[0].endTime)
      : "Theo lịch ca"

  const descriptionItems = splitLines(jobDetail.description, [
    "Thực hiện công việc theo phân công ca làm việc của quản lý.",
  ])

  const requirementItems = (() => {
    const lines = splitLines(jobDetail.requirements)
    if (lines.length > 0) return lines
    if (jobDetail.requiredSkills.length > 0) {
      return jobDetail.requiredSkills.map((s) =>
        s.minimumLevel ? `${s.skillName} (Mức tối thiểu: ${s.minimumLevel})` : s.skillName,
      )
    }
    if (jobDetail.candidateCriteria.length > 0) {
      return jobDetail.candidateCriteria.map(
        (c) => `${c.criterionName}: ${c.criterionValue}${c.isRequired ? " (Bắt buộc)" : ""}`,
      )
    }
    return ["Đúng giờ, có trách nhiệm với ca làm việc đã đăng ký."]
  })()

  const share = () => {
    navigator.clipboard?.writeText(window.location.href).catch(() => {})
    setCopied(true)
    setTimeout(() => setCopied(false), 1800)
  }

  const gate = `#/login?next=job/${jobDetail.id}`
  const isSaved = Boolean(
    user && (
      saved.includes(jobDetail.id) ||
      (Boolean(jobDetail.isSaved) && !removedSavedIds.includes(jobDetail.id))
    )
  )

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
    ["Địa điểm", jobAddress, "Địa chỉ làm việc của ca tuyển dụng"],
    ["Mức lương", salaryLabel, "Thanh toán minh bạch theo ca/giờ"],
    ["Thời gian làm việc", shiftSummaryLabel, shiftDaysLabel],
    ["Hạn nộp hồ sơ", deadlineLabel, "Đang mở nhận hồ sơ"],
  ]

  return (
    <div className="mx-auto max-w-6xl px-5 py-10">
      <div className="flex flex-wrap items-center justify-between gap-2 text-sm text-ink-soft">
        <nav>
          <a href="#/home" className="hover:text-ink">
            Trang chủ
          </a>{" "}
          /{" "}
          <a href="#/jobs" className="hover:text-ink">
            Việc làm
          </a>{" "}
          / {districtLabel} / <span className="text-ink">{jobTitle}</span>
        </nav>
        <a href="#/jobs" className="font-medium text-ink hover:text-brand">
          ← Quay lại danh sách việc làm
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
            className="font-semibold underline"
          >
            Thử lại tải dữ liệu
          </button>
        </div>
      )}

      <div className="mt-6 grid gap-6 lg:grid-cols-[1fr_320px]">
        <div className="rounded-3xl border border-rule bg-white p-7">
          <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
            <div className="flex items-center gap-2">
              <span className="rounded-full bg-sky px-3 py-1 font-semibold text-brand">
                {jobDetail.categoryName || "Part-time"}
              </span>
              {jobDetail.urgent && (
                <span className="rounded-full bg-peach px-3 py-1 font-semibold text-[#a24b00]">
                  Tuyển gấp
                </span>
              )}
              <span className="rounded-full bg-mint px-3 py-1 font-semibold text-[#12793a]">
                Đang tuyển
              </span>
              <span className="font-mono text-ink-soft">Mã tin: CJS-JOB-{jobDetail.id}</span>
            </div>
            <span className="text-xs font-medium text-emerald-700 bg-emerald-50 px-2.5 py-1 rounded-full border border-emerald-200">
              ✓ Đã xác thực nhà tuyển dụng
            </span>
          </div>
          <h1 className="mt-5 font-display text-3xl font-bold leading-tight tracking-tight sm:text-4xl">
            {jobTitle}
          </h1>
          <p className="mt-2 text-ink-soft">
            <span className="font-semibold text-ink">{companyName}</span> · {companyTagline}
          </p>

          <dl className="mt-6 grid gap-px overflow-hidden rounded-2xl bg-rule sm:grid-cols-2">
            {facts.map(([k, v, s]) => (
              <div key={k} className="bg-snow p-4">
                <dt className="text-[11px] font-semibold uppercase tracking-[0.14em] text-ink-soft">
                  {k}
                </dt>
                <dd className="mt-1 font-semibold">{v}</dd>
                <dd className="text-xs text-ink-soft">{s}</dd>
              </div>
            ))}
          </dl>
        </div>

        <aside className="h-fit rounded-[28px] bg-gradient-to-br from-brand to-[#2a63ff] p-6 text-white">
          {allShiftsApplied ? (
            <a href="#/applications" className={`${linkBtn("accent")} w-full`}>
              Đã ứng tuyển tất cả ca · Xem đơn
            </a>
          ) : user ? (
            <button
              type="button"
              disabled={loadingJob || Boolean(jobLoadError) || availableShiftsForApply.length === 0}
              onClick={() => openApplyModal()}
              className={`${linkBtn("accent")} w-full disabled:cursor-not-allowed disabled:opacity-60`}
            >
              {loadingJob
                ? "Đang tải ca làm..."
                : availableShiftsForApply.length === 0
                  ? "Hiện chưa có ca trống"
                  : "Ứng tuyển theo ca →"}
            </button>
          ) : (
            <a href={gate} className={`${linkBtn("accent")} w-full`}>
              Ứng tuyển ngay →
            </a>
          )}
          <p className="mt-3 text-center text-xs text-snow/80">
            {user
              ? appliedByShiftId.size > 0
                ? `Bạn đã nộp đơn cho ${appliedByShiftId.size}/${shifts.length} ca của tin này.`
                : "Chọn ca làm phù hợp; đính kèm CV là tùy chọn."
              : "Đăng nhập để chọn ca ứng tuyển và theo dõi trạng thái"}
          </p>
          {appliedByShiftId.size > 0 && (
            <a
              href="#/applications"
              className="mt-2 block text-center text-xs font-semibold text-sun underline underline-offset-4"
            >
              Mở lịch sử ứng tuyển của tôi →
            </a>
          )}
          <div className="mt-5 grid grid-cols-2 gap-2">
            {user ? (
              <button
                type="button"
                onClick={() => actions.toggleSave(jobDetail.id, isSaved)}
                aria-pressed={isSaved}
                className={`rounded-full px-3 py-2.5 text-sm font-medium transition-all ${
                  isSaved
                    ? "bg-white font-semibold text-navy shadow-sm"
                    : "border border-white/40 text-white hover:bg-white/15"
                }`}
              >
                {isSaved ? "✓ Đã lưu" : "Lưu tin"}
              </button>
            ) : (
              <a
                href={gate}
                className="rounded-full border border-white/40 px-3 py-2.5 text-center text-sm font-medium hover:bg-white/15"
              >
                Lưu tin
              </a>
            )}
            <button
              type="button"
              onClick={share}
              className="rounded-full border border-white/40 px-3 py-2.5 text-sm font-medium hover:bg-white/15"
            >
              {copied ? "Đã sao chép" : "Chia sẻ"}
            </button>
          </div>

          {user ? (
            <button
              type="button"
              onClick={() => setModal("report")}
              className="mt-4 block w-full text-center text-xs text-snow/70 underline underline-offset-4 hover:text-snow"
            >
              Báo cáo tin tuyển dụng này
            </button>
          ) : (
            <a
              href={gate}
              className="mt-4 block text-center text-xs text-snow/70 underline underline-offset-4 hover:text-snow"
            >
              Báo cáo tin tuyển dụng này
            </a>
          )}
          {done && (
            <div
              role="status"
              className="mt-4 rounded-2xl bg-white/15 px-3.5 py-2.5 text-center text-xs font-semibold"
            >
              <p>{done}</p>
              <a href="#/applications" className="mt-1 inline-block text-sun underline">
                Xem đơn ứng tuyển →
              </a>
            </div>
          )}
        </aside>
      </div>

      <div className="mt-6 grid gap-6 lg:grid-cols-[1fr_320px]">
        <div className="rounded-3xl border border-rule bg-white px-7">
          <Block title="Mô tả công việc">
            <Bullets items={descriptionItems} />
          </Block>
          <Block title="Yêu cầu công việc">
            <Bullets items={requirementItems} />
          </Block>
          {jobDetail.requiredSkills.length > 0 && (
            <Block title="Kỹ năng ưu tiên">
              <div className="flex flex-wrap gap-2">
                {jobDetail.requiredSkills.map((skill) => (
                  <span key={skill.skillId} className="rounded-full bg-sky px-3 py-1.5 text-xs font-semibold text-brand">
                    {skill.skillName}{skill.minimumLevel ? ` (${skill.minimumLevel})` : ""}
                  </span>
                ))}
              </div>
            </Block>
          )}
          <Block title="Quyền lợi & Đãi ngộ">
            <div className="grid gap-px overflow-hidden rounded-2xl bg-rule sm:grid-cols-2">
              {[
                [
                  "Lương thưởng minh bạch",
                  `${salaryLabel} căn cứ năng lực và kỹ năng; thưởng theo hiệu suất được phân chia minh bạch.`,
                ],
                [
                  "Xoay ca linh hoạt",
                  "Được ưu tiên đổi ca, hoán đổi ca giữa sinh viên khi trùng lịch thi cử, thực tập hoặc đồ án.",
                ],
                [
                  "Đào tạo & chứng nhận",
                  "Cấp chứng nhận kinh nghiệm làm việc sau 6 tháng, tạo lợi thế lớn cho CV sinh viên.",
                ],
                [
                  "Chính sách nội bộ",
                  "Hỗ trợ ăn ca, đồng phục và ưu đãi nội bộ hằng tháng.",
                ],
              ].map(([t, d]) => (
                <div key={t} className="bg-snow p-4">
                  <h3 className="font-semibold text-navy">{t}</h3>
                  <p className="mt-1 text-sm leading-relaxed text-ink-soft">{d}</p>
                </div>
              ))}
            </div>
          </Block>
          <Block title="Thời gian & Danh sách ca làm việc">
            <dl className="grid gap-4 sm:grid-cols-3">
              {[
                ["Số ca làm việc", shiftSummaryLabel],
                ["Khung giờ tiêu biểu", shiftDaysLabel],
                ["Hình thức thanh toán", "Theo tuần / Tháng"],
              ].map(([k, v]) => (
                <div key={k} className="border-l-2 border-sun pl-3">
                  <dt className="text-[11px] font-semibold uppercase tracking-[0.14em] text-ink-soft">
                    {k}
                  </dt>
                  <dd className="mt-1 font-semibold">{v}</dd>
                </div>
              ))}
            </dl>

            {/* Per-shift list (09.03 & 09.06) */}
            <div className="mt-5 space-y-2.5">
              <div className="flex items-center justify-between">
                <p className="text-xs font-semibold uppercase tracking-[0.12em] text-ink-soft">
                  Các ca làm việc đang mở ({shifts.length})
                </p>
                {loadingJob && (
                  <span className="text-xs text-ink-soft">Đang đồng bộ ca làm...</span>
                )}
              </div>

              {shifts.length === 0 ? (
                <div className="rounded-2xl border border-dashed border-rule bg-snow px-4 py-4 text-sm text-ink-soft">
                  Hiện chưa có ca làm việc nào khả dụng cho tin tuyển dụng này.
                </div>
              ) : (
                <ul className="space-y-2">
                  {shifts.map((s) => {
                    const existingApp = appliedByShiftId.get(s.id)
                    const isFull = s.remainingVacancies <= 0
                    return (
                      <li
                        key={s.id}
                        className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-rule bg-snow px-4 py-3 text-sm"
                      >
                        <div>
                          <p className="font-semibold text-navy">
                            Ca #{s.id} · {formatShiftWindowVi(s.workDate, s.startTime, s.endTime)}
                          </p>
                          <p className="text-xs text-ink-soft">
                            Chỉ tiêu: còn {s.remainingVacancies}/{s.vacancies} suất
                          </p>
                        </div>
                        {existingApp ? (
                          <a
                            href="#/applications"
                            className={`rounded-full px-3 py-1 text-xs font-bold ${APPLICATION_STATUS_META[existingApp.status].badgeClass}`}
                          >
                            Đã nộp · {APPLICATION_STATUS_META[existingApp.status].shortLabel}
                          </a>
                        ) : isFull ? (
                          <span className="rounded-full bg-mist px-3 py-1 text-xs font-bold text-ink-soft">
                            Đã đủ người
                          </span>
                        ) : user ? (
                          <Button
                            type="button"
                            variant="ghost"
                            disabled={loadingJob || Boolean(jobLoadError)}
                            onClick={() => openApplyModal(s.id)}
                            className="!px-4 !py-1.5 text-xs"
                          >
                            Ứng tuyển ca này
                          </Button>
                        ) : (
                          <a
                            href={gate}
                            className="text-xs font-semibold text-brand hover:underline"
                          >
                            Đăng nhập để ứng tuyển →
                          </a>
                        )}
                      </li>
                    )
                  })}
                </ul>
              )}
            </div>

            <p className="mt-5 rounded-2xl bg-sky px-4 py-3 text-sm text-ink-soft">
              Bạn có thể nộp đơn riêng cho từng ca làm việc phù hợp với lịch rảnh của mình (mỗi
              ca tối đa 1 đơn ứng tuyển).
            </p>
          </Block>
          <Block title="Địa điểm làm việc & Bản đồ">
            <p className="font-medium">
              {companyName} · {jobAddress}
            </p>
            <svg
              viewBox="0 0 600 220"
              className="mt-4 w-full rounded-2xl border border-rule bg-sky"
              role="img"
              aria-label="Sơ đồ khu vực làm việc"
            >
              <g fill="none" stroke="#fff" strokeWidth="10">
                <path d="M0 150 C150 120 250 190 600 90" />
                <path d="M120 0 L200 220" />
                <path d="M380 0 C400 80 360 140 420 220" />
              </g>
              <g fill="none" stroke="#c6d5ca" strokeWidth="3">
                <path d="M0 60 L600 40" />
                <path d="M0 200 L600 170" />
                <path d="M290 0 L270 220" />
              </g>
              <path d="M470 220 C500 170 560 160 600 120 L600 220Z" fill="#b9d0d8" />
              <circle cx="300" cy="105" r="22" fill="#e9a620" fillOpacity=".3" />
              <circle cx="300" cy="105" r="9" fill="#174c3c" stroke="#fff" strokeWidth="3" />
            </svg>
            <p className="mt-2 text-xs text-ink-soft">
              Sơ đồ minh họa khu vực làm việc tại {jobAddress}.
            </p>
          </Block>
        </div>

        <aside className="space-y-6">
          <div className="rounded-3xl border border-rule bg-white p-6">
            <h2 className="font-display text-lg font-bold text-navy">Tóm tắt công việc</h2>
            <dl className="mt-4 divide-y divide-rule text-sm">
              {[
                ["Mức lương", salaryLabel],
                ["Hình thức làm việc", "Part-time sinh viên"],
                ["Số ca mở", `${shifts.length} ca`],
                ["Tổng chỉ tiêu", `${String(totalSlots).padStart(2, "0")} nhân sự`],
                ["Hạn nộp hồ sơ", deadlineLabel],
                ["Tình trạng nhận", "Đang tiếp nhận hồ sơ"],
              ].map(([k, v]) => (
                <div key={k} className="flex justify-between gap-4 py-2.5">
                  <dt className="text-ink-soft">{k}</dt>
                  <dd className="text-right font-medium">{v}</dd>
                </div>
              ))}
            </dl>
          </div>

          <div className="rounded-3xl border border-rule bg-white p-6">
            <div className="flex items-center gap-3">
              <span className="grid size-11 place-items-center rounded-2xl bg-sky font-display text-sm font-bold text-brand">
                {companyName
                  .split(" ")
                  .filter(Boolean)
                  .map((w) => w[0])
                  .join("")
                  .slice(0, 3)
                  .toUpperCase()}
              </span>
              <div>
                <p className="font-semibold">{companyName}</p>
                <p className="text-xs text-ink-soft">{companyTagline}</p>
              </div>
            </div>
          </div>
          <p className="rounded-2xl border-l-2 border-sun bg-mist/70 p-4 text-sm leading-relaxed text-ink-soft">
            <strong className="text-ink">Lưu ý an toàn lao động CJS.</strong> Tuyệt đối KHÔNG nộp
            bất kỳ khoản phí đặt cọc, giữ chỗ hoặc phí đào tạo nào. Nếu phát hiện vi phạm, vui
            lòng nhấn Báo cáo tin ngay lập tức.
          </p>
        </aside>
      </div>

      {similarJobs.length > 0 && (
        <section className="mt-14">
          <div className="mb-5 flex flex-wrap items-end justify-between gap-2">
            <h2 className="font-display text-2xl font-bold text-navy">Việc làm tương tự</h2>
            <a href="#/jobs" className="text-sm font-semibold text-brand hover:underline">
              Xem thêm việc làm khác →
            </a>
          </div>
          <div className="grid gap-4 md:grid-cols-3">
            {similarJobs.map((job) => <JobCard key={job.id} j={job} />)}
          </div>
        </section>
      )}

      {/* 09.03 & 09.06 — Apply for Shift with Optional CV Modal */}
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

          {/* Optional CV Snapshot Attachment (UC-40, UC-42, BR-34) */}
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
                    className="rounded-full bg-white px-3 py-1 font-bold text-navy shadow-sm hover:bg-snow"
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
