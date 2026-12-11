import { useEffect, useState } from "react"
import { navigate } from "../../routing"
import { Pill, RecruiterShell } from "../../components/recruiter"
import { JobCloseConfirmModal, JobDeleteDraftConfirmModal, JobVisibilityConfirmModal } from "../../components/JobActionModals"
import { ConfirmDialog } from "../../components/ConfirmDialog"
import { JobLocationMap } from "../../components/JobLocationMap"
import { Card, areaCls } from "../../components/seeker"
import { Button, linkBtn } from "../../components/ui"
import { useBodyScrollLock } from "../../utils/useBodyScrollLock"
import {
  formatJobSalary as formatSalary,
  getJobActionPermissions,
  useAutoDismiss,
  validateCriterionInput,
} from "../../utils/recruiterHelpers"
import {
  formatDaysOfWeekVi,
  getAiModerationBadge,
  getErrorMessage,
  getJobStatusBadge,
  getJobTypeBadge,
  getManagerModerationBadge,
  JobType,
  normalizeJobStatus,
  normalizeJobType,
  recruitersApi,
  type JobCriteriaManagementDto,
  type JobCriterionInputDto,
  type RecruiterJobDetailDto,
} from "../../api"
import {
  formatWorkDateVi,
  getOvernightEndPeriodVi,
  isNightShift,
  isOvernightShift,
  toShortTime,
} from "../../utils/shiftTimeHelper"

function localizeLockReason(reason?: string | null): string {
  if (!reason) return "Bộ tiêu chí AI đã được khóa cố định vì tin tuyển dụng đã có ứng viên nộp hồ sơ."
  const lower = reason.toLowerCase()
  if (lower.includes("closed or expired")) {
    return "Tin tuyển dụng đã đóng hoặc đã hết hạn nên không thể chỉnh sửa tiêu chí sàng lọc AI."
  }
  if (lower.includes("already been submitted") || lower.includes("locked because candidate") || lower.includes("đã có ứng viên")) {
    return "Bộ tiêu chí AI đã được khóa cố định vì tin tuyển dụng đã có ứng viên nộp hồ sơ."
  }
  return /[a-zA-Z]{4,}/.test(reason) && !/[àáảãạăằắẳẵặâầấẩẫậđèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵ]/i.test(reason)
    ? "Bộ tiêu chí AI hiện đang bị khóa chỉnh sửa theo quy định hệ thống."
    : reason
}

export default function RJobDetail({ id }: { id: number }) {
  const [job, setJob] = useState<RecruiterJobDetailDto | null>(null)
  const [criteriaMgmt, setCriteriaMgmt] = useState<JobCriteriaManagementDto | null>(null)
  const [loading, setLoading] = useState(true)
  const [errorMsg, setErrorMsg] = useState("")
  const [actionError, setActionError] = useState("")
  const [togglingHide, setTogglingHide] = useState(false)
  const [visibilitySuccessMsg, setVisibilitySuccessMsg] = useState("")
  const [confirmHideModal, setConfirmHideModal] = useState<boolean>(false)
  const [closingJob, setClosingJob] = useState(false)
  const [confirmCloseModal, setConfirmCloseModal] = useState<boolean>(false)
  const [deletingDraft, setDeletingDraft] = useState(false)
  const [confirmDeleteDraftModal, setConfirmDeleteDraftModal] = useState(false)
  const [openMenu, setOpenMenu] = useState(false)
  const [showMapModal, setShowMapModal] = useState(false)

  useBodyScrollLock(Boolean(showMapModal && job && !job.isRemote && job.latitude && job.longitude))

  useAutoDismiss(visibilitySuccessMsg, () => setVisibilitySuccessMsg(""))

  useEffect(() => {
    const handleClickOutside = () => setOpenMenu(false)
    if (openMenu) {
      window.addEventListener("click", handleClickOutside)
      return () => window.removeEventListener("click", handleClickOutside)
    }
  }, [openMenu])

  // Inline AI Criteria Editor state (Task 10.03)
  const [editingCriteria, setEditingCriteria] = useState(false)
  const [draftCriteria, setDraftCriteria] = useState<JobCriterionInputDto[]>([])
  const [newCritName, setNewCritName] = useState("")
  const [newCritValue, setNewCritValue] = useState("")
  const [newCritRequired, setNewCritRequired] = useState(true)
  const [critSaving, setCritSaving] = useState(false)
  const [confirmCriteriaModal, setConfirmCriteriaModal] = useState(false)
  const [critError, setCritError] = useState("")
  const [critSuccess, setCritSuccess] = useState("")

  useAutoDismiss(critSuccess, () => setCritSuccess(""))

  const loadJobData = async () => {
    setLoading(true)
    setErrorMsg("")
    try {
      const [detailData, criteriaData] = await Promise.all([
        recruitersApi.getJobManageDetail(id),
        recruitersApi.getJobCriteria(id).catch(() => null),
      ])
      setJob(detailData)
      if (criteriaData) {
        setCriteriaMgmt(criteriaData)
      }
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    void loadJobData()
  }, [id])

  const handleConfirmToggleVisibility = async () => {
    if (!job) return
    setTogglingHide(true)
    setActionError("")
    setVisibilitySuccessMsg("")
    try {
      const nextHidden = !job.isHidden
      const res = await recruitersApi.toggleJobVisibility(job.id, nextHidden)
      setJob((prev) => (prev ? { ...prev, isHidden: res.isHidden } : prev))
      setVisibilitySuccessMsg(
        res.isHidden
          ? "Đã tạm ẩn tin tuyển dụng thành công. Tin sẽ không hiển thị trên bảng tin tìm việc."
          : "Đã mở lại hiển thị tin tuyển dụng thành công."
      )
      setConfirmHideModal(false)
    } catch (e) {
      setActionError(getErrorMessage(e))
      setConfirmHideModal(false)
    } finally {
      setTogglingHide(false)
    }
  }

  const handleConfirmCloseJob = async () => {
    if (!job) return
    setClosingJob(true)
    setActionError("")
    setVisibilitySuccessMsg("")
    try {
      await recruitersApi.closeJob(job.id)
      setJob((prev) => (prev ? { ...prev, status: "Closed", isHidden: false } : prev))
      setCriteriaMgmt((prev) =>
        prev
          ? {
              ...prev,
              jobStatus: "CLOSED",
              isLocked: true,
              lockReason: "Tin tuyển dụng đã đóng nên không thể chỉnh sửa tiêu chí sàng lọc AI.",
            }
          : prev
      )
      setEditingCriteria(false)
      setVisibilitySuccessMsg("Đã đóng tin tuyển dụng thành công. Tin tuyển dụng đã dừng nhận hồ sơ ứng tuyển mới.")
      setConfirmCloseModal(false)
    } catch (e) {
      setActionError(getErrorMessage(e))
      setConfirmCloseModal(false)
    } finally {
      setClosingJob(false)
    }
  }

  const handleConfirmDeleteDraft = async () => {
    if (!job) return
    setDeletingDraft(true)
    setActionError("")
    try {
      await recruitersApi.deleteDraftJob(job.id)
      try {
        sessionStorage.setItem("recruiter_jobs_flash", `Đã xóa bản nháp "${job.title}" thành công.`)
      } catch {
        // ignore storage error
      }
      setConfirmDeleteDraftModal(false)
      navigate("/r/jobs")
    } catch (e) {
      setActionError(getErrorMessage(e))
      setConfirmDeleteDraftModal(false)
    } finally {
      setDeletingDraft(false)
    }
  }

  const startEditCriteria = () => {
    const source =
      criteriaMgmt?.criteria?.map((c) => ({
        id: c.id,
        criterionName: c.criterionName,
        criterionValue: c.criterionValue,
        isRequired: c.isRequired,
      })) ||
      job?.candidateCriteria?.map((c) => ({
        id: c.id,
        criterionName: c.criterionName,
        criterionValue: c.criterionValue,
        isRequired: c.isRequired,
      })) ||
      []
    setDraftCriteria(source)
    setCritError("")
    setCritSuccess("")
    setEditingCriteria(true)
  }

  const addDraftCriterion = () => {
    const validationError = validateCriterionInput({
      name: newCritName,
      value: newCritValue,
      existingNames: draftCriteria.map((c) => c.criterionName),
      maxCount: 5,
      editingIndex: null,
    })
    if (validationError) {
      setCritError(validationError)
      return
    }
    const name = newCritName.trim()
    const val = newCritValue.trim()
    setDraftCriteria((prev) => [
      ...prev,
      { criterionName: name, criterionValue: val, isRequired: newCritRequired },
    ])
    setNewCritName("")
    setNewCritValue("")
    setNewCritRequired(true)
    setCritError("")
  }

  const removeDraftCriterion = (idx: number) => {
    setDraftCriteria((prev) => prev.filter((_, i) => i !== idx))
  }

  const saveCriteria = async (skipConfirm = false) => {
    if (!job) return
    if (!skipConfirm) {
      setConfirmCriteriaModal(true)
      return
    }
    setConfirmCriteriaModal(false)
    setCritSaving(true)
    setCritError("")
    setCritSuccess("")
    try {
      const updated = await recruitersApi.updateJobCriteria(job.id, draftCriteria)
      setCriteriaMgmt(updated)
      try {
        const refreshedJob = await recruitersApi.getJobManageDetail(job.id)
        setJob(refreshedJob)
      } catch {
        setJob((prev) =>
          prev
            ? {
                ...prev,
                aiModerationStatus: updated.aiModerationStatus ?? prev.aiModerationStatus,
                managerModerationStatus: updated.managerModerationStatus ?? prev.managerModerationStatus,
                candidateCriteria: updated.criteria.map((c) => ({
                  id: c.id,
                  criterionName: c.criterionName,
                  criterionValue: c.criterionValue,
                  isRequired: c.isRequired,
                })),
              }
            : prev
        )
      }
      setEditingCriteria(false)
      setCritSuccess("Đã cập nhật bộ tiêu chí sàng lọc AI thành công.")
    } catch (e) {
      setCritError(getErrorMessage(e))
    } finally {
      setCritSaving(false)
    }
  }

  if (loading) {
    return (
      <RecruiterShell active="jobs" title="Đang tải tin tuyển dụng...">
        <div className="space-y-6 animate-pulse">
          <div className="grid grid-cols-2 gap-4 sm:grid-cols-4">
            {[1, 2, 3, 4].map((n) => (
              <div key={n} className="rounded-2xl border border-rule bg-white p-4 shadow-sm space-y-2.5">
                <div className="h-3 w-24 rounded bg-mist" />
                <div className="h-7 w-20 rounded-lg bg-mist/80" />
              </div>
            ))}
          </div>
          <div className="grid gap-6 lg:grid-cols-[1fr_320px] xl:grid-cols-[1fr_360px] items-start">
            <div className="space-y-6">
              <div className="h-52 rounded-3xl border border-rule bg-white p-6 shadow-sm space-y-4">
                <div className="h-4 w-44 rounded bg-mist" />
                <div className="h-24 rounded-2xl bg-snow" />
              </div>
              <div className="h-44 rounded-3xl border border-rule bg-white p-6 shadow-sm space-y-3">
                <div className="h-4 w-52 rounded bg-mist" />
                <div className="h-3 w-full rounded bg-mist/70" />
                <div className="h-3 w-4/5 rounded bg-mist/70" />
              </div>
            </div>
            <div className="h-80 rounded-3xl border border-rule bg-white p-6 shadow-sm space-y-4">
              <div className="h-4 w-40 rounded bg-mist" />
              <div className="h-48 rounded-2xl bg-snow" />
            </div>
          </div>
        </div>
      </RecruiterShell>
    )
  }

  if (errorMsg || !job) {
    return (
      <RecruiterShell active="jobs" title="Không tìm thấy tin">
        <div className="py-10 text-center">
          <p className="text-danger mb-4 font-semibold">
            {errorMsg || "Tin tuyển dụng không tồn tại hoặc đã bị xóa."}
          </p>
          <a href="/r/jobs" className="font-semibold text-brand hover:underline">
            ← Quay lại danh sách tin
          </a>
        </div>
      </RecruiterShell>
    )
  }

  const normStatus = normalizeJobStatus(job.status)
  const badge = getJobStatusBadge(job.status)
  const aiBadge = getAiModerationBadge(job.aiModerationStatus)
  const mgrBadge = getManagerModerationBadge(job.managerModerationStatus)
  const isChangesRequested = mgrBadge[0] === "Cần chỉnh sửa"
  const isMgrApproved = mgrBadge[0] === "Quản lý đã duyệt"
  const isMgrRejected = mgrBadge[0] === "Quản lý từ chối"
  const isMgrPending = mgrBadge[0] === "Chờ Quản lý duyệt"
  const isAiScanning = aiBadge[0] === "AI: Đang quét"
  const isAiFlagged = aiBadge[0] === "AI: Gắn cờ"
  const isResubmittedAfterChanges = Boolean(
    isMgrPending && job.isResubmittedAfterChangesRequested
  )
  const isAiFlaggedPending = isAiFlagged && !isMgrApproved && !isResubmittedAfterChanges
  const isAiRejected = aiBadge[0] === "AI: Từ chối"
  const moderationSource = (job.moderationReasonSource || "").toUpperCase()
  const effectiveAiReason =
    job.aiModerationReason?.trim() ||
    (moderationSource === "AI" ? job.moderationReason?.trim() : "") ||
    ""
  const effectiveManagerNote =
    job.managerModerationNote?.trim() ||
    (moderationSource !== "AI" ? job.moderationReason?.trim() : "") ||
    ""

  const jobType = normalizeJobType(job.jobType)
  const isRecurring = jobType === JobType.RecurringParttime
  const isProject = jobType === JobType.ProjectDeadline

  const effectiveExpiredAt = job.expiredAtUtc
    ? new Date(job.expiredAtUtc)
    : isProject && job.deadline
    ? new Date(job.deadline)
    : null
  const isExpired =
    normStatus !== "Draft" &&
    (normStatus === "Expired" || Boolean(effectiveExpiredAt && effectiveExpiredAt.getTime() < Date.now()))

  const isEditable =
    !isMgrRejected &&
    !isAiRejected &&
    (normStatus === "Draft" ||
      (normStatus === "Open" && !isExpired && ((job.totalApplications ?? 0) === 0 || isChangesRequested)))

  const { canToggleVisibility, canCloseJob } = getJobActionPermissions({
    normStatus,
    isExpired,
    isChangesRequested,
    isMgrPending,
    isMgrRejected,
    isAiScanning,
    isAiRejected,
  })

  const totalVacancies = isRecurring
    ? (job.recurringShifts?.reduce((acc, s) => acc + s.vacancies, 0) ?? 0)
    : isProject
    ? (job.vacancies ?? 1)
    : job.shifts.reduce((acc, s) => acc + s.vacancies, 0)

  const totalConfirmed =
    job.totalConfirmed !== undefined
      ? job.totalConfirmed
      : isRecurring
      ? (job.recurringShifts?.reduce((acc, s) => acc + s.confirmedCount, 0) ?? 0)
      : isProject
      ? 0
      : job.shifts.reduce((acc, s) => acc + s.confirmedCount, 0)

  const totalApplications =
    job.totalApplications !== undefined
      ? job.totalApplications
      : isRecurring
      ? (job.recurringShifts?.reduce((acc, s) => acc + (s.totalApplications ?? 0), 0) ?? 0)
      : isProject
      ? 0
      : job.shifts.reduce((acc, s) => acc + s.totalApplications, 0)

  const fillPct =
    totalVacancies > 0 ? Math.min(100, Math.round((totalConfirmed / totalVacancies) * 100)) : 0

  const totalOffered = isRecurring
    ? (job.recurringShifts?.reduce((acc, s) => acc + s.activeOfferedCount, 0) ?? 0)
    : isProject
    ? 0
    : job.shifts.reduce((acc, s) => acc + s.activeOfferedCount, 0)

  const totalRemaining = isRecurring
    ? (job.recurringShifts?.reduce((acc, s) => acc + s.availableVacancies, 0) ?? 0)
    : isProject
    ? Math.max(0, totalVacancies - totalConfirmed)
    : job.shifts.reduce((acc, s) => acc + Math.max(0, s.vacancies - s.confirmedCount - s.activeOfferedCount), 0)

  const effectiveStatusBadge: [string, string] =
    normStatus === "Draft"
      ? ["Bản nháp", "bg-mist text-ink-soft"]
      : normStatus === "Closed"
      ? ["Đã đóng", "bg-pink text-[#b4235a]"]
      : isMgrRejected || isAiRejected
      ? ["Bị từ chối", "bg-danger/10 text-danger"]
      : isExpired
      ? ["Đã hết hạn", "bg-danger/10 text-danger"]
      : isChangesRequested
      ? ["Cần chỉnh sửa", "bg-amber-100 text-amber-900"]
      : isMgrPending || isAiFlaggedPending || isAiScanning
      ? ["Chờ duyệt", "bg-butter text-[#8a6a00]"]
      : job.isHidden
      ? ["Đang tạm ẩn", "bg-mist text-ink-soft"]
      : badge

  const isPublicLive =
    normStatus === "Open" &&
    !job.isHidden &&
    !isExpired &&
    !isChangesRequested &&
    !isMgrRejected &&
    !isMgrPending &&
    !isAiFlaggedPending &&
    !isAiRejected &&
    !isAiScanning

  const criteriaLocked = criteriaMgmt ? criteriaMgmt.isLocked : totalApplications > 0 || !isEditable
  const criteriaList =
    criteriaMgmt?.criteria ||
    job.candidateCriteria.map((c) => ({
      ...c,
      matchedCount: 0,
      noMatchCount: 0,
      unknownCount: 0,
    }))

  return (
    <RecruiterShell
      active="jobs"
      title={job.title}
      titleClassName="text-navy"
      intro={
        <div className="flex flex-wrap items-center gap-2 text-[13px] tabular-nums text-ink-soft">
          <span className="inline-flex items-center gap-1.5 rounded-lg border border-rule bg-white px-2.5 py-1 font-medium text-navy whitespace-nowrap">
            <svg viewBox="0 0 24 24" className="size-3.5 shrink-0 text-slate-400" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <path d="M4 20h16a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.93a2 2 0 0 1-1.66-.9l-.82-1.2A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13c0 1.1.9 2 2 2Z" />
            </svg>
            <span>{job.categoryName}</span>
          </span>
          <span className="inline-flex items-center gap-1.5 rounded-lg border border-emerald-200/80 bg-emerald-50/70 px-2.5 py-1 font-semibold text-emerald-700 whitespace-nowrap">
            <svg viewBox="0 0 24 24" className="size-3.5 shrink-0 text-emerald-600" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <rect x="2" y="6" width="20" height="12" rx="2" />
              <circle cx="12" cy="12" r="2" />
            </svg>
            <span>{formatSalary(job.salary, job.salaryType, isProject)}</span>
          </span>
          <span className="inline-flex items-center rounded-lg border border-blue-200/70 bg-sky px-2.5 py-1 text-xs font-semibold text-brand whitespace-nowrap">
            {getJobTypeBadge(jobType)[0]}
          </span>
          {job.isRemote && (
            <span className="inline-flex items-center rounded-lg border border-emerald-200/80 bg-emerald-50 px-2.5 py-1 text-xs font-medium text-emerald-700 whitespace-nowrap">
              Online / Từ xa
            </span>
          )}
        </div>
      }
      action={
        <div className="flex flex-wrap items-center gap-2">
          <a
            href="/r/jobs"
            className="inline-flex h-9 items-center justify-center gap-1.5 rounded-full border border-rule bg-white px-4 text-xs font-semibold text-navy hover:border-brand hover:text-brand transition-colors shadow-2xs"
          >
            ← Danh sách tin
          </a>

          {isEditable && !isExpired ? (
            <a
              href={`/r/edit/${job.id}`}
              className={`inline-flex h-9 items-center justify-center rounded-full px-4 text-xs font-semibold transition-colors ${
                mgrBadge[0] === "Cần chỉnh sửa"
                  ? "bg-amber-500 hover:bg-amber-600 text-white font-bold shadow-sm"
                  : normStatus === "Draft"
                  ? "bg-brand hover:bg-navy text-white font-bold shadow-sm"
                  : "border border-rule bg-white text-navy hover:border-brand hover:text-brand shadow-2xs"
              }`}
            >
              {mgrBadge[0] === "Cần chỉnh sửa"
                ? "Sửa tin ngay"
                : normStatus === "Draft"
                ? "Hoàn thiện & Đăng tin →"
                : "Chỉnh sửa tin"}
            </a>
          ) : isExpired ? (
            <button
              type="button"
              disabled
              title="Tin đã quá hạn nhận hồ sơ, không thể chỉnh sửa."
              className="inline-flex h-9 items-center justify-center gap-1.5 rounded-full border border-slate-200 bg-slate-100 px-4 text-xs font-medium text-slate-500 cursor-not-allowed"
            >
              <svg viewBox="0 0 24 24" className="size-3.5 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <rect x="3" y="11" width="18" height="11" rx="2" />
                <path d="M7 11V7a5 5 0 0 1 10 0v4" />
              </svg>
              <span>Đã hết hạn nộp</span>
            </button>
          ) : normStatus === "Open" && totalApplications > 0 ? (
            <button
              type="button"
              disabled
              title="Tin đang mở đã có ứng viên nộp hồ sơ nên không thể chỉnh sửa nội dung."
              className="inline-flex h-9 items-center justify-center gap-1.5 rounded-full border border-amber-200 bg-amber-50/70 px-4 text-xs font-semibold text-amber-800/80 cursor-not-allowed"
            >
              <svg viewBox="0 0 24 24" className="size-3.5 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <rect x="3" y="11" width="18" height="11" rx="2" />
                <path d="M7 11V7a5 5 0 0 1 10 0v4" />
              </svg>
              <span>Đã có ứng viên (khóa sửa)</span>
            </button>
          ) : null}

          {normStatus === "Draft" ? (
            <button
              type="button"
              disabled={deletingDraft}
              onClick={() => setConfirmDeleteDraftModal(true)}
              className="inline-flex h-9 items-center justify-center rounded-full border border-danger/30 bg-white px-4 text-xs font-bold text-danger hover:bg-danger/10 transition-colors"
            >
              Xóa nháp
            </button>
          ) : (
            <a
              href={`/r/candidates?jobId=${job.id}`}
              className="inline-flex h-9 items-center justify-center rounded-full bg-sun hover:bg-sun-hover text-navy px-4 text-xs font-bold shadow-sm transition-colors"
            >
              Duyệt ứng viên ({totalApplications})
            </a>
          )}

          {/* Menu Dropdown ba chấm cho các thao tác quản trị trạng thái */}
          {(canToggleVisibility || canCloseJob) && (
            <div className="relative">
              <button
                type="button"
                title="Thao tác khác"
                aria-label="Thao tác khác"
                onClick={(e) => {
                  e.stopPropagation()
                  setOpenMenu(!openMenu)
                }}
                className={`flex size-9 items-center justify-center rounded-full border transition-colors ${
                  openMenu
                    ? "border-navy bg-navy text-white shadow-sm"
                    : "border-rule bg-white text-ink-soft hover:border-navy hover:text-navy hover:bg-snow/60 shadow-2xs"
                }`}
              >
                <span className="text-sm font-bold leading-none select-none tracking-tighter">•••</span>
              </button>

              {openMenu && (
                <div
                  onClick={(e) => e.stopPropagation()}
                  className="absolute right-0 top-full mt-2 z-30 w-48 rounded-2xl border border-rule bg-white p-1.5 shadow-xl animate-in fade-in zoom-in-95 duration-100"
                >
                  {canToggleVisibility && (
                    <button
                      type="button"
                      disabled={togglingHide}
                      onClick={() => {
                        setOpenMenu(false)
                        setConfirmHideModal(true)
                      }}
                      className="flex w-full items-center gap-2 rounded-xl px-3 py-2 text-left text-xs font-medium text-navy hover:bg-snow transition-colors"
                    >
                      <span>{job.isHidden ? "👁️" : "👁️‍🗨️"}</span>
                      <span>{job.isHidden ? "Mở hiển thị tin" : "Tạm ẩn tin"}</span>
                    </button>
                  )}

                  {canToggleVisibility && canCloseJob && (
                    <div className="my-1 border-t border-rule" />
                  )}

                  {canCloseJob && (
                    <button
                      type="button"
                      disabled={closingJob}
                      onClick={() => {
                        setOpenMenu(false)
                        setConfirmCloseModal(true)
                      }}
                      className="flex w-full items-center gap-2 rounded-xl px-3 py-2 text-left text-xs font-semibold text-danger hover:bg-danger/10 transition-colors"
                    >
                      <span>🛑</span>
                      <span>Đóng tin tuyển dụng</span>
                    </button>
                  )}
                </div>
              )}
            </div>
          )}
        </div>
      }
    >
      {visibilitySuccessMsg && (
        <div className="mb-6 flex items-center justify-between rounded-2xl border border-emerald-200 bg-mint/40 p-4 text-sm font-semibold text-[#12793a]">
          <div className="flex items-center gap-2">
            <span>✓</span>
            <span>{visibilitySuccessMsg}</span>
          </div>
          <button
            type="button"
            onClick={() => setVisibilitySuccessMsg("")}
            className="text-xs font-bold text-[#12793a]/70 hover:text-[#12793a]"
          >
            ✕
          </button>
        </div>
      )}

      {actionError && (
        <div className="mb-6 flex items-center justify-between gap-3 rounded-2xl border border-danger/30 bg-danger/10 p-4 text-sm font-medium text-danger">
          <span>⚠️ {actionError}</span>
          <button
            type="button"
            onClick={() => setActionError("")}
            className="shrink-0 text-xs font-bold text-danger/70 hover:text-danger cursor-pointer"
          >
            ✕
          </button>
        </div>
      )}

      {critSuccess && (
        <div className="mb-6 flex items-center justify-between rounded-2xl border border-emerald-200 bg-mint/40 p-4 text-sm font-bold text-[#12793a]">
          <span>✓ {critSuccess}</span>
          <button
            type="button"
            onClick={() => setCritSuccess("")}
            className="text-xs font-bold text-[#12793a]/70 hover:text-[#12793a] cursor-pointer"
          >
            ✕
          </button>
        </div>
      )}

      {isChangesRequested && (
        <div className="mb-6 rounded-2xl border border-amber-300 bg-amber-50 p-4 text-xs space-y-2">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <p className="font-bold text-amber-900 text-sm">
              ⚠️ Quản lý yêu cầu chỉnh sửa tin tuyển dụng
            </p>
            {isEditable && !isExpired && (
              <a
                href={`/r/edit/${job.id}`}
                className="inline-flex items-center rounded-full bg-amber-500 px-3.5 py-1 text-xs font-bold text-white shadow-2xs hover:bg-amber-600 transition-colors"
              >
                Sửa tin ngay →
              </a>
            )}
          </div>
          <p className="text-amber-900 leading-relaxed">
            Lượt đăng tin (quota) của bạn vẫn được giữ nguyên. Hãy chỉnh sửa theo ghi chú bên dưới và lưu lại để gửi Quản lý duyệt tiếp mà không tốn thêm quota.
          </p>
          {effectiveManagerNote && (
            <div className="rounded-xl border border-amber-300/80 bg-white/90 px-3 py-2 text-ink leading-relaxed">
              <span className="font-bold text-amber-900">Ghi chú từ Quản lý: </span>
              <span>{effectiveManagerNote}</span>
            </div>
          )}
        </div>
      )}

      {(isMgrRejected || isAiRejected) && (
        <div className="mb-6 rounded-2xl border border-danger/30 bg-danger/10 p-4 text-xs space-y-2">
          <p className="font-bold text-danger text-sm">
            ⛔ Tin tuyển dụng đã bị từ chối kiểm duyệt
          </p>
          {(isMgrRejected ? effectiveManagerNote : effectiveAiReason || job.moderationReason) && (
            <div className="rounded-xl border border-danger/25 bg-white/90 px-3 py-2 text-ink leading-relaxed">
              <span className="font-bold text-danger">
                {isMgrRejected ? "Lý do từ chối từ Quản lý: " : "Lý do từ hệ thống AI: "}
              </span>
              <span>{isMgrRejected ? effectiveManagerNote : effectiveAiReason || job.moderationReason}</span>
            </div>
          )}
          <p className="text-ink leading-relaxed">
            Tin tuyển dụng này đã bị từ chối thẳng và ẩn khỏi hệ thống. Lượt đăng tin đã được hoàn lại vào số dư của bạn (nếu bị từ chối khi đang chờ duyệt) và hệ thống đã ghi nhận cảnh cáo vi phạm (đủ 5 lần tài khoản sẽ tự động bị khóa).
          </p>
        </div>
      )}

      {/* 4 THẺ CHỈ SỐ NHANH (KEY METRICS BAR) */}
      <div className="mb-6 grid grid-cols-2 gap-4 sm:grid-cols-4">
        {/* Thẻ 1: Loại công việc / Số ca */}
        <div className="flex h-full flex-col justify-between rounded-2xl border border-rule bg-white p-4 shadow-xs">
          <div className="flex items-center justify-between gap-2">
            <span className="text-xs font-medium text-ink-soft">
              {isRecurring ? "Số nhóm ca" : isProject ? "Hình thức" : "Tổng số ca"}
            </span>
            <span className="grid size-7 shrink-0 place-items-center rounded-lg bg-sky text-brand" aria-hidden="true">
              <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round">
                {isRecurring ? (
                  <>
                    <path d="M21 12a9 9 0 0 0-9-9 9.75 9.75 0 0 0-6.74 2.74L3 8" />
                    <path d="M3 3v5h5" />
                    <path d="M3 12a9 9 0 0 0 9 9 9.75 9.75 0 0 0 6.74-2.74L21 16" />
                    <path d="M16 16h5v5" />
                  </>
                ) : isProject ? (
                  <>
                    <rect x="2" y="7" width="20" height="14" rx="2" />
                    <path d="M16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16" />
                  </>
                ) : (
                  <>
                    <rect x="3" y="4" width="18" height="18" rx="2" />
                    <path d="M16 2v4M8 2v4M3 10h18" />
                  </>
                )}
              </svg>
            </span>
          </div>
          <div className="mt-3 flex items-baseline gap-1.5">
            <span className="font-display text-xl sm:text-2xl font-bold tabular-nums text-navy">
              {isRecurring
                ? job.recurringShifts?.length ?? 0
                : isProject
                ? "Dự án"
                : job.shifts.length}
            </span>
            <span className="text-xs font-medium text-ink-soft">
              {isRecurring ? "nhóm" : isProject ? "· Khoán việc" : "ca"}
            </span>
          </div>
        </div>

        {/* Thẻ 2: Chỉ tiêu & Tiến độ tuyển (có progress bar động) */}
        <div className="flex h-full flex-col justify-between rounded-2xl border border-rule bg-white p-4 shadow-xs">
          <div className="flex items-center justify-between gap-2">
            <span className="text-xs font-medium text-ink-soft">Tiến độ tuyển</span>
            <span
              className={`rounded-md px-2 py-0.5 text-[11px] font-semibold tabular-nums ${
                fillPct >= 100 ? "bg-mint text-emerald-700" : "bg-sky text-brand"
              }`}
            >
              {fillPct}%
            </span>
          </div>
          <div className="mt-3">
            <div className="flex items-baseline gap-1.5">
              <span className="font-display text-2xl font-bold tabular-nums text-emerald-700">
                {totalConfirmed}
              </span>
              <span className="text-xs font-medium tabular-nums text-ink-soft">/ {totalVacancies} người</span>
            </div>
            <div className="mt-2 h-1.5 w-full overflow-hidden rounded-full bg-mist">
              <div
                className={`h-full rounded-full transition-all duration-700 ease-out ${
                  fillPct >= 100 ? "bg-emerald-600" : "bg-brand"
                }`}
                style={{ width: `${fillPct}%` }}
              />
            </div>
          </div>
        </div>

        {/* Thẻ 3: Còn trống & Đang chờ Offer */}
        <div className="flex h-full flex-col justify-between rounded-2xl border border-rule bg-white p-4 shadow-xs">
          <div className="flex items-center justify-between gap-2">
            <span className="text-xs font-medium text-ink-soft">Chỉ tiêu còn trống</span>
            <span className="grid size-7 shrink-0 place-items-center rounded-lg bg-amber-50 text-amber-600" aria-hidden="true">
              <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round">
                <circle cx="12" cy="12" r="9" />
                <circle cx="12" cy="12" r="5" />
                <circle cx="12" cy="12" r="1.5" fill="currentColor" />
              </svg>
            </span>
          </div>
          <div className="mt-3">
            <div className="flex items-baseline gap-1.5">
              <span className={`font-display text-2xl font-bold tabular-nums ${totalRemaining > 0 ? "text-navy" : "text-rose-700"}`}>
                {totalRemaining}
              </span>
              <span className="text-xs font-medium text-ink-soft">vị trí</span>
            </div>
            {totalOffered > 0 && (
              <span className="mt-1 block text-[11px] font-medium text-amber-700">
                +{totalOffered} đang chờ phản hồi lời mời
              </span>
            )}
          </div>
        </div>

        {/* Thẻ 4: Đơn ứng tuyển (bấm nhảy thẳng sang duyệt ứng viên) */}
        {normStatus !== "Draft" ? (
          <a
            href={`/r/candidates?jobId=${job.id}`}
            className="group flex h-full flex-col justify-between rounded-2xl border border-blue-200/70 bg-gradient-to-br from-white to-blue-50/40 p-4 shadow-xs hover:border-brand/60 hover:shadow-sm transition-all duration-150"
          >
            <div className="flex items-center justify-between gap-2">
              <span className="text-xs font-medium text-ink-soft">Đơn ứng tuyển</span>
              <span className="text-xs font-semibold text-brand opacity-85 group-hover:opacity-100 group-hover:translate-x-0.5 transition-all">
                Xem →
              </span>
            </div>
            <div className="mt-3 flex items-baseline gap-1.5">
              <span className="font-display text-2xl font-bold tabular-nums text-navy">
                {totalApplications}
              </span>
              <span className="text-xs font-medium text-ink-soft">đơn</span>
            </div>
          </a>
        ) : (
          <div className="flex h-full flex-col justify-between rounded-2xl border border-rule bg-white p-4 shadow-xs">
            <span className="block text-xs font-medium text-ink-soft">Đơn ứng tuyển</span>
            <div className="mt-3 flex items-baseline gap-1.5">
              <span className="font-display text-2xl font-bold tabular-nums text-ink-soft">0</span>
              <span className="text-xs font-medium text-ink-soft">chưa mở tuyển</span>
            </div>
          </div>
        )}
      </div>

      {/* BỐ CỤC 2 CỘT CÂN ĐỐI */}
      <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_320px] xl:grid-cols-[minmax(0,1fr)_360px] items-start">
        {/* CỘT TRÁI (2/3): Bảng Ca làm việc / Nhóm ca / Dự án, Tiêu chí AI, Nội dung chi tiết */}
        <div className="min-w-0 space-y-6">
          {job.coverImageUrl && (
            <div className="overflow-hidden rounded-3xl border border-rule bg-white shadow-xs">
              <img
                key={job.coverImageUrl}
                src={job.coverImageUrl}
                alt={`Ảnh bìa tin ${job.title}`}
                className="aspect-[16/9] max-h-80 w-full object-cover"
                onError={(event) => {
                  const parent = event.currentTarget.parentElement
                  if (parent) parent.style.display = "none"
                }}
              />
            </div>
          )}
          {/* 1. Bảng tiến độ ca làm việc / nhóm ca / thông tin dự án */}
          {isRecurring ? (
            <Card title="Lịch các nhóm ca làm việc cố định">
              {job.recurringShifts && job.recurringShifts.length > 0 ? (
                <div className="overflow-x-auto">
                  <table className="w-full text-left text-sm">
                    <thead>
                      <tr className="border-b border-rule text-xs font-bold uppercase text-ink-soft">
                        <th className="py-3 px-2">Nhóm ca</th>
                        <th className="py-3 px-2.5">Lịch trong tuần</th>
                        <th className="py-3 px-2.5">Giờ làm việc</th>
                        <th className="py-3 px-2.5">Giai đoạn</th>
                        <th className="py-3 px-2 text-center">Chỉ tiêu</th>
                        <th className="py-3 px-2 text-center">Đã tuyển</th>
                        <th className="py-3 px-2 text-center">Chờ phản hồi</th>
                        <th className="py-3 px-2.5 text-center">Còn trống</th>
                        <th className="py-3 px-2.5 text-right">Đơn ứng tuyển</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-rule font-medium">
                      {job.recurringShifts.map((rs, idx) => {
                        const available = rs.availableVacancies
                        return (
                          <tr key={rs.id} className="hover:bg-snow/60">
                            <td className="py-3.5 px-2">
                              <span className="font-bold text-xs text-brand block">{rs.shiftName || `Nhóm ca ${idx + 1}`}</span>
                            </td>
                            <td className="py-3.5 px-2.5 font-semibold text-navy text-xs">
                              {formatDaysOfWeekVi(rs.daysOfWeek)}
                            </td>
                            <td className="py-3.5 px-2.5 text-xs whitespace-nowrap" style={{ whiteSpace: "nowrap" }}>
                              <span className="font-mono font-semibold tabular-nums text-ink-soft">
                                {toShortTime(rs.startTime)} – {toShortTime(rs.endTime)}
                              </span>
                            </td>
                            <td className="py-3.5 px-2.5 text-xs text-ink-soft">
                              <span>{formatWorkDateVi(rs.startDate)} – {formatWorkDateVi(rs.endDate)}</span>
                            </td>
                            <td className="py-3.5 px-2 text-center font-bold text-navy">{rs.vacancies}</td>
                            <td className="py-3.5 px-2 text-center font-bold text-[#12793a]">{rs.confirmedCount}</td>
                            <td className="py-3.5 px-2 text-center font-bold text-[#8a6a00]">{rs.activeOfferedCount}</td>
                            <td className="py-3.5 px-2.5 text-center whitespace-nowrap" style={{ whiteSpace: "nowrap" }}>
                              <span
                                style={{ whiteSpace: "nowrap" }}
                                className={`inline-block whitespace-nowrap rounded-full px-2.5 py-0.5 text-xs font-bold ${
                                  available > 0 ? "bg-mint text-[#12793a]" : "bg-pink text-[#b4235a]"
                                }`}
                              >
                                {available > 0 ? `Còn ${available}` : "Đã đủ"}
                              </span>
                            </td>
                            <td className="py-3.5 px-2.5 text-right whitespace-nowrap" style={{ whiteSpace: "nowrap" }}>
                              <a
                                href={`/r/candidates?jobId=${job.id}&recurringShiftId=${rs.id}`}
                                style={{ whiteSpace: "nowrap" }}
                                className="inline-flex items-center gap-1 whitespace-nowrap rounded-full bg-sky px-3 py-1 text-xs font-bold text-brand hover:bg-brand hover:text-white transition-colors"
                              >
                                <span>{rs.totalApplications ?? 0} đơn</span>
                                <span aria-hidden="true">→</span>
                              </a>
                            </td>
                          </tr>
                        )
                      })}
                    </tbody>
                  </table>
                </div>
              ) : (
                <p className="text-sm text-ink-soft">Chưa có nhóm ca làm việc nào.</p>
              )}
            </Card>
          ) : isProject ? (
            <Card
              title="Tiến độ thực hiện & Bàn giao sản phẩm"
              aside={
                <a
                  href={`/r/candidates?jobId=${job.id}`}
                  className="inline-block rounded-full bg-sky px-3 py-1 text-xs font-bold text-brand hover:bg-brand hover:text-white transition-colors"
                >
                  {totalApplications} đơn ứng tuyển →
                </a>
              }
            >
              <div className="flex flex-wrap items-center justify-between gap-4 rounded-2xl border border-rule bg-snow px-4 py-3 text-sm">
                <div>
                  <span className="text-xs font-semibold text-ink-soft block">Hạn chót bàn giao sản phẩm</span>
                  {job.deadline ? (
                    <span className="font-bold text-navy">
                      {new Date(job.deadline).toLocaleTimeString("vi-VN", { hour: "2-digit", minute: "2-digit" })} ·{" "}
                      {new Date(job.deadline).toLocaleDateString("vi-VN", {
                        day: "2-digit",
                        month: "2-digit",
                        year: "numeric",
                      })}
                    </span>
                  ) : (
                    <span className="text-xs text-ink-soft">Không quy định</span>
                  )}
                </div>
                {job.deadline && (() => {
                  const diffDays = Math.ceil(
                    (new Date(job.deadline).getTime() - Date.now()) / (1000 * 60 * 60 * 24)
                  )
                  return (
                    <span
                      className={`rounded-full px-3 py-1 text-xs font-bold ${
                        diffDays <= 3
                          ? "bg-amber-100 text-amber-800 border border-amber-300"
                          : "bg-indigo-50 text-indigo-700 border border-indigo-200"
                      }`}
                    >
                      <span className="inline-flex items-center gap-1.5">
                        <svg viewBox="0 0 24 24" className="size-3.5 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                          <circle cx="12" cy="12" r="9" />
                          <path d="M12 7v5l3 2" />
                        </svg>
                        {diffDays > 0
                          ? `Còn ${diffDays} ngày`
                          : diffDays === 0
                          ? "Hạn chót hôm nay"
                          : `Đã quá hạn ${Math.abs(diffDays)} ngày`}
                      </span>
                    </span>
                  )
                })()}
              </div>
            </Card>
          ) : (
            <Card title="Lịch các ca làm việc">
              {job.shifts.length > 0 ? (
                <div className="overflow-x-auto">
                  <table className="w-full text-left text-sm">
                    <thead>
                      <tr className="border-b border-rule text-xs font-bold uppercase text-ink-soft">
                        <th className="py-3 px-2">Ca</th>
                        <th className="py-3 px-3">Ngày làm việc</th>
                        <th className="py-3 px-3">Giờ làm việc</th>
                        <th className="py-3 px-3 text-center">Chỉ tiêu</th>
                        <th className="py-3 px-3 text-center">Đã tuyển</th>
                        <th className="py-3 px-3 text-center">Chờ phản hồi</th>
                        <th className="py-3 px-3 text-center">Còn trống</th>
                        <th className="py-3 px-3 text-right">Đơn ứng tuyển</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-rule font-medium">
                      {job.shifts.map((s, idx) => {
                        const available = Math.max(0, s.vacancies - s.confirmedCount - s.activeOfferedCount)
                        const overnight = isOvernightShift(s.startTime, s.endTime)
                        const night = isNightShift(s.startTime, s.endTime)
                        return (
                          <tr key={s.id} className="hover:bg-snow/60">
                            <td className="py-3.5 px-2 font-bold text-xs text-brand whitespace-nowrap">Ca {idx + 1}</td>
                            <td className="py-3.5 px-3 font-semibold text-navy tabular-nums whitespace-nowrap">
                              {formatWorkDateVi(s.workDate)}
                            </td>
                            <td className="py-3.5 px-3 text-xs">
                              <div className="flex flex-wrap items-center gap-2">
                                <span className="text-ink-soft whitespace-nowrap">
                                  <span className="font-mono font-semibold tabular-nums">
                                    {toShortTime(s.startTime)} – {toShortTime(s.endTime)}
                                  </span>
                                  {overnight && (
                                    <span className="ml-1 font-sans font-medium text-indigo-700">
                                      ({getOvernightEndPeriodVi(s.endTime)})
                                    </span>
                                  )}
                                </span>
                                {night && (
                                  <span className="inline-flex items-center rounded-full bg-indigo-50 border border-indigo-200 px-2 py-0.5 font-sans text-[10px] font-semibold text-indigo-700">
                                    {overnight ? "Ca qua đêm" : "Ca đêm"}
                                  </span>
                                )}
                              </div>
                            </td>
                            <td className="py-3.5 px-3 text-center font-bold text-navy">{s.vacancies}</td>
                            <td className="py-3.5 px-3 text-center font-bold text-[#12793a]">{s.confirmedCount}</td>
                            <td className="py-3.5 px-3 text-center font-bold text-[#8a6a00]">{s.activeOfferedCount}</td>
                            <td className="py-3.5 px-3 text-center whitespace-nowrap">
                              <span
                                className={`inline-block whitespace-nowrap rounded-full px-2.5 py-0.5 text-xs font-bold ${
                                  available > 0 ? "bg-mint text-[#12793a]" : "bg-pink text-[#b4235a]"
                                }`}
                              >
                                {available > 0 ? `Còn ${available}` : "Đã đủ"}
                              </span>
                            </td>
                            <td className="py-3.5 px-2.5 text-right whitespace-nowrap">
                              <a
                                href={`/r/candidates?jobId=${job.id}&shiftId=${s.id}`}
                                className="inline-flex items-center gap-1 whitespace-nowrap rounded-full bg-sky px-3 py-1 text-xs font-bold text-brand hover:bg-brand hover:text-white transition-colors"
                              >
                                <span>{s.totalApplications} đơn</span>
                                <span aria-hidden="true">→</span>
                              </a>
                            </td>
                          </tr>
                        )
                      })}
                    </tbody>
                  </table>
                </div>
              ) : (
                <p className="text-sm text-ink-soft">Chưa có ca làm việc nào.</p>
              )}
            </Card>
          )}

          {/* 2. Tiêu chí sàng lọc AI */}
          <Card
            title={`Tiêu chí Sàng lọc AI (${criteriaList.length}/5)`}
            aside={
              !criteriaLocked && !editingCriteria ? (
                <button
                  type="button"
                  onClick={startEditCriteria}
                  className="rounded-full border border-rule bg-white px-3.5 py-1 text-xs font-bold text-brand hover:border-brand transition-colors"
                >
                  Chỉnh sửa tiêu chí
                </button>
              ) : undefined
            }
          >
            {criteriaLocked && criteriaList.length > 0 && (
              <div className="mb-4 rounded-xl border border-butter bg-butter/15 px-3.5 py-2.5 text-xs text-[#8a6a00]">
                {localizeLockReason(criteriaMgmt?.lockReason)}
              </div>
            )}

            {editingCriteria ? (
              <div className="space-y-4">
                <div className="rounded-2xl border border-rule bg-snow p-4 space-y-3">
                  <h4 className="text-sm font-bold text-navy">
                    Thêm tiêu chí mới ({draftCriteria.length}/5)
                  </h4>
                  <div className="grid gap-3 sm:grid-cols-3">
                    <div className="sm:col-span-2">
                      <input
                        type="text"
                        maxLength={150}
                        placeholder="Nhập tên tiêu chí..."
                        value={newCritName}
                        onChange={(e) => setNewCritName(e.target.value)}
                        className={`${areaCls} !py-2 text-xs`}
                      />
                    </div>
                    <label className="flex items-center gap-2 cursor-pointer text-xs font-semibold">
                      <input
                        type="checkbox"
                        checked={newCritRequired}
                        onChange={(e) => setNewCritRequired(e.target.checked)}
                        className="size-4 accent-[var(--color-brand)]"
                      />
                      <span className={newCritRequired ? "text-danger" : "text-ink-soft"}>
                        {newCritRequired ? "Tiêu chí bắt buộc" : "Tiêu chí ưu tiên"}
                      </span>
                    </label>
                  </div>
                  <textarea
                    rows={2}
                    maxLength={500}
                    placeholder="Mô tả chi tiết để AI đối chiếu với CV của ứng viên..."
                    value={newCritValue}
                    onChange={(e) => setNewCritValue(e.target.value)}
                    className={`${areaCls} !py-2 text-xs`}
                  />
                  <div className="flex justify-end">
                    <Button
                      type="button"
                      onClick={addDraftCriterion}
                      disabled={draftCriteria.length >= 5}
                      className="!py-1.5 !px-3.5 text-xs"
                    >
                      + Thêm tiêu chí
                    </Button>
                  </div>
                </div>

                {critError && <p className="text-xs font-semibold text-danger">⚠️ {critError}</p>}

                {draftCriteria.length > 0 ? (
                  <div className="divide-y divide-rule rounded-2xl border border-rule bg-white">
                    {draftCriteria.map((c, idx) => (
                      <div key={c.id ?? `draft-${idx}`} className="flex items-start justify-between p-3.5">
                        <div className="space-y-1">
                          <div className="flex items-center gap-2">
                            <span className="font-bold text-sm text-navy">{c.criterionName}</span>
                            <span
                              className={`rounded-md px-2 py-0.5 text-[11px] font-semibold ${
                                c.isRequired
                                  ? "bg-pink/40 text-[#b4235a]"
                                  : "bg-snow text-ink-soft border border-rule"
                              }`}
                            >
                              {c.isRequired ? "Bắt buộc" : "Ưu tiên"}
                            </span>
                          </div>
                          <p className="text-xs text-ink-soft">{c.criterionValue}</p>
                        </div>
                        <button
                          type="button"
                          onClick={() => removeDraftCriterion(idx)}
                          className="text-xs font-bold text-danger hover:underline ml-3"
                        >
                          Xóa
                        </button>
                      </div>
                    ))}
                  </div>
                ) : (
                  <p className="text-xs text-ink-soft">Chưa có tiêu chí nào trong danh sách.</p>
                )}

                <div className="flex justify-end gap-2 pt-2">
                  <Button
                    type="button"
                    variant="ghost"
                    onClick={() => setEditingCriteria(false)}
                    disabled={critSaving}
                    className="!py-1.5 text-xs"
                  >
                    Hủy
                  </Button>
                  <Button
                    type="button"
                    onClick={() => void saveCriteria()}
                    disabled={critSaving}
                    className="!py-1.5 text-xs"
                  >
                    {critSaving ? "Đang lưu..." : "Lưu thay đổi"}
                  </Button>
                </div>
              </div>
            ) : criteriaList.length > 0 ? (
              <div className="space-y-3">
                {criteriaList.map((c) => (
                  <div
                    key={c.id}
                    className="flex flex-wrap items-center justify-between gap-4 rounded-2xl border border-rule bg-snow/60 p-4"
                  >
                    <div className="min-w-0 flex-1 space-y-1">
                      <div className="flex flex-wrap items-center gap-2.5">
                        <span className="font-bold text-navy text-sm">{c.criterionName}</span>
                        <span
                          className={`rounded-md px-2 py-0.5 text-[11px] font-semibold ${
                            c.isRequired
                              ? "bg-pink/40 text-[#b4235a]"
                              : "bg-white text-ink-soft border border-rule"
                          }`}
                        >
                          {c.isRequired ? "Bắt buộc" : "Ưu tiên"}
                        </span>
                      </div>
                      <p className="text-xs text-ink-soft leading-relaxed">{c.criterionValue}</p>
                    </div>

                    {/* Chỉ hiển thị số liệu thống kê gọn khi tin đã có ứng viên nộp đơn */}
                    {totalApplications > 0 && (
                      <div className="flex flex-wrap items-center gap-2 text-xs font-semibold text-ink-soft">
                        <span className="text-[#12793a]">Đạt {c.matchedCount ?? 0}</span>
                        <span>·</span>
                        <span className="text-[#b4235a]">Chưa đạt {c.noMatchCount ?? 0}</span>
                        {(c.unknownCount ?? 0) > 0 && (
                          <>
                            <span>·</span>
                            <span className="text-[#8a6a00]">Chưa rõ {c.unknownCount}</span>
                          </>
                        )}
                      </div>
                    )}
                  </div>
                ))}
              </div>
            ) : (
              <div className="rounded-2xl border border-dashed border-rule bg-snow/50 px-4 py-3.5 text-xs text-ink-soft">
                Chưa thiết lập tiêu chí sàng lọc AI cho tin này.
              </div>
            )}
          </Card>

          {/* 3. Nội dung mô tả công việc */}
          <Card title="Mô tả & Yêu cầu công việc">
            <div className="space-y-5">
              <div>
                <span className="mb-1.5 block text-xs font-bold uppercase tracking-wider text-ink-soft">
                  Mô tả công việc
                </span>
                <p className="whitespace-pre-line text-sm leading-relaxed text-ink">
                  {job.description || "Chưa có mô tả."}
                </p>
              </div>

              {job.requirements && (
                <div className="border-t border-rule pt-4">
                  <span className="mb-1.5 block text-xs font-bold uppercase tracking-wider text-ink-soft">
                    Yêu cầu ứng viên
                  </span>
                  <p className="whitespace-pre-line text-sm leading-relaxed text-ink">
                    {job.requirements}
                  </p>
                </div>
              )}
            </div>
          </Card>
        </div>

        {/* CỘT PHẢI (1/3): Thông tin tổng quan */}
        <div className="space-y-6 lg:sticky lg:top-20">
          {/* Cảnh báo nổi bật duy nhất theo thứ tự ưu tiên (Single Notification Banner) */}
          {normStatus !== "Draft" && (() => {
            if (isMgrRejected) {
              return (
                <div className="rounded-2xl border border-danger/30 bg-danger/10 p-4 text-xs space-y-2">
                  <div className="flex items-center gap-2 font-bold text-danger">
                    <span>🛑</span>
                    <span>Quản lý đã từ chối tin tuyển dụng</span>
                  </div>
                  <p className="text-ink leading-relaxed">
                    Tin tuyển dụng đã bị Quản lý từ chối phê duyệt do vi phạm tiêu chuẩn hoặc chính sách cộng đồng.
                  </p>
                  {effectiveManagerNote && (
                    <div className="rounded-xl border border-danger/25 bg-white/80 px-3 py-2 text-ink leading-relaxed">
                      <span className="font-bold text-danger">Lý do từ Quản lý: </span>
                      <span>{effectiveManagerNote}</span>
                    </div>
                  )}
                </div>
              )
            }

            if (isChangesRequested) {
              return (
                <div className="rounded-2xl border border-amber-300 bg-amber-50 p-4 text-xs space-y-2">
                  <div className="flex items-center gap-2 font-bold text-amber-900">
                    <span>⚠️</span>
                    <span>Quản lý yêu cầu chỉnh sửa tin tuyển dụng</span>
                  </div>
                  <p className="text-ink leading-relaxed">
                    Tin đã xuất bản nhưng <b>đang tạm ngừng hiển thị trên Chợ việc làm</b> do Quản lý yêu cầu điều chỉnh lại nội dung.
                  </p>
                  {effectiveManagerNote && (
                    <div className="rounded-xl border border-amber-300/70 bg-white/85 px-3 py-2 text-ink leading-relaxed">
                      <span className="font-bold text-amber-900">Ghi chú từ Quản lý: </span>
                      <span>{effectiveManagerNote}</span>
                    </div>
                  )}
                  {isEditable && (
                    <a
                      href={`/r/edit/${job.id}`}
                      className="inline-block font-bold text-amber-800 underline hover:text-amber-900"
                    >
                      Chỉnh sửa tin ngay →
                    </a>
                  )}
                </div>
              )
            }

            if (isResubmittedAfterChanges) {
              return (
                <div className="rounded-2xl border border-sky-200 bg-sky-50/75 p-4 text-xs space-y-2">
                  <div className="flex items-center gap-2 font-semibold text-sky-900">
                    <svg viewBox="0 0 24 24" className="size-4 shrink-0 text-sky-600" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                      <circle cx="12" cy="12" r="9" />
                      <path d="M12 7v5l3 2" />
                    </svg>
                    <span>Tin đã chỉnh sửa, đang chờ Quản lý duyệt lại</span>
                  </div>
                  <p className="text-ink leading-relaxed">
                    Bạn đã cập nhật tin theo yêu cầu chỉnh sửa trước đó. Quản lý đang xem xét lại tin tuyển dụng này trước khi cho phép hiển thị công khai.
                  </p>
                  {effectiveManagerNote && (
                    <div className="rounded-xl border border-sky-200/80 bg-white/90 px-3 py-2 text-ink leading-relaxed">
                      <span className="font-bold text-sky-900">Yêu cầu chỉnh sửa trước đó từ Quản lý: </span>
                      <span>{effectiveManagerNote}</span>
                    </div>
                  )}
                  {isEditable && (
                    <a
                      href={`/r/edit/${job.id}`}
                      className="inline-block font-bold text-sky-700 underline hover:text-sky-900"
                    >
                      Chỉnh sửa tin trong khi chờ →
                    </a>
                  )}
                </div>
              )
            }

            if (isAiFlaggedPending) {
              return (
                <div className="rounded-2xl border border-amber-200 bg-butter/25 p-4 text-xs space-y-2">
                  <div className="flex items-center gap-2 font-semibold text-amber-800">
                    <svg viewBox="0 0 24 24" className="size-4 shrink-0 text-amber-600" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                      <circle cx="11" cy="11" r="7" />
                      <path d="m20 20-3.5-3.5" />
                    </svg>
                    <span>Tin đang chờ Quản lý kiểm duyệt</span>
                  </div>
                  <p className="text-ink leading-relaxed">
                    Hệ thống AI đã gắn cờ cảnh báo nội dung cần xem xét. Quản lý đang kiểm duyệt tin tuyển dụng này trước khi cho phép hiển thị công khai.
                  </p>
                  {effectiveAiReason && (
                    <div className="rounded-xl border border-amber-300/70 bg-white/85 px-3 py-2 text-ink leading-relaxed">
                      <span className="font-bold text-[#8a6a00]">Ghi chú kiểm duyệt AI: </span>
                      <span>{effectiveAiReason}</span>
                    </div>
                  )}
                  {isEditable && (
                    <a
                      href={`/r/edit/${job.id}`}
                      className="inline-block font-bold text-[#8a6a00] underline hover:text-[#705600]"
                    >
                      Chỉnh sửa tin trong khi chờ →
                    </a>
                  )}
                </div>
              )
            }

            if (isAiRejected) {
              return (
                <div className="rounded-2xl border border-danger/30 bg-danger/10 p-4 text-xs space-y-2">
                  <div className="flex items-center gap-2 font-bold text-danger">
                    <span>⚠️</span>
                    <span>Tin tuyển dụng bị hệ thống AI từ chối</span>
                  </div>
                  <p className="text-ink leading-relaxed">
                    Nội dung tin vi phạm chính sách đăng tin tự động của hệ thống. Tin đã bị từ chối không thể chỉnh sửa — vui lòng tạo tin mới tuân thủ quy định.
                  </p>
                  {(effectiveAiReason || job.moderationReason) && (
                    <div className="rounded-xl border border-danger/25 bg-white/80 px-3 py-2 text-ink leading-relaxed">
                      <span className="font-bold text-danger">Lý do từ hệ thống AI: </span>
                      <span>{effectiveAiReason || job.moderationReason}</span>
                    </div>
                  )}
                </div>
              )
            }

            if (isAiScanning) {
              return (
                <div className="rounded-2xl border border-blue-200 bg-blue-50/70 p-4 text-xs space-y-2">
                  <div className="flex items-center gap-2 font-semibold text-blue-900">
                    <svg viewBox="0 0 24 24" className="size-4 shrink-0 text-brand" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                      <circle cx="12" cy="12" r="9" />
                      <path d="M12 7v5l3 2" />
                    </svg>
                    <span>Hệ thống AI đang quét kiểm duyệt nội dung</span>
                  </div>
                  <p className="text-ink leading-relaxed">
                    Tin tuyển dụng đang được kiểm tra tự động theo tiêu chuẩn an toàn. Kết quả sẽ được cập nhật trong ít phút.
                  </p>
                </div>
              )
            }

            if (isMgrPending && normStatus === "Open") {
              return (
                <div className="mt-2 rounded-2xl border border-amber-200 bg-amber-50/80 p-4 text-xs leading-relaxed text-amber-800 space-y-2">
                  <div className="flex items-start gap-2.5">
                    <svg viewBox="0 0 24 24" className="mt-0.5 size-4 shrink-0 text-amber-600" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                      <circle cx="12" cy="12" r="9" />
                      <path d="M12 7v5l3 2" />
                    </svg>
                    <div>
                      <span>Tin đã xuất bản nhưng <b>đang chờ Quản lý phê duyệt</b> trước khi hiển thị công khai tới ứng viên.</span>
                    </div>
                  </div>
                  {effectiveAiReason && (
                    <div className="rounded-xl border border-amber-300/70 bg-white/85 px-3 py-2 text-ink leading-relaxed">
                      <span className="font-bold text-amber-900">Ghi chú kiểm duyệt AI: </span>
                      <span>{effectiveAiReason}</span>
                    </div>
                  )}
                </div>
              )
            }

            if (job.isHidden && normStatus === "Open") {
              return (
                <div className="flex items-center justify-between gap-3 rounded-2xl border border-slate-200 bg-slate-50 px-3.5 py-3 text-xs">
                  <div className="min-w-0">
                    <div className="font-bold text-navy">Đang tạm ẩn</div>
                    <div className="text-[11px] text-ink-soft">Ứng viên chưa thấy tin này</div>
                  </div>
                  {canToggleVisibility && (
                    <button
                      type="button"
                      disabled={togglingHide}
                      onClick={() => setConfirmHideModal(true)}
                      className="shrink-0 rounded-full bg-brand px-3 py-1.5 text-[11px] font-bold text-white hover:bg-navy transition-colors cursor-pointer"
                    >
                      Mở hiển thị
                    </button>
                  )}
                </div>
              )
            }

            return null
          })()}

          {/* 4. Thông tin tổng quan & Kiểm duyệt */}
          <Card
            title="Thông tin tuyển dụng"
            aside={
              <div className="flex items-center gap-2">
                {isPublicLive && (
                  <span className="relative flex size-2.5" title="Đang hiển thị công khai">
                    <span className="absolute inline-flex h-full w-full animate-ping rounded-full bg-emerald-400 opacity-75" />
                    <span className="relative inline-flex size-2.5 rounded-full bg-emerald-500" />
                  </span>
                )}
                <Pill t={effectiveStatusBadge} />
              </div>
            }
          >
            <div className="space-y-4 text-sm">
              {job.urgent && (
                <div className="flex flex-wrap gap-2">
                  <span className="rounded-full bg-sun px-3 py-1 text-xs font-bold text-navy">
                    Tin tuyển gấp
                  </span>
                </div>
              )}

              <div className="divide-y divide-rule/70 rounded-2xl border border-rule bg-snow px-4 py-1 text-[13px] tabular-nums">
                <div className="flex items-start justify-between gap-3 py-2.5">
                  <span className="shrink-0 text-ink-soft">Hình thức</span>
                  <div className="flex flex-col items-end gap-1 text-right">
                    <b className="font-semibold text-navy">{getJobTypeBadge(jobType)[0]}</b>
                    {job.isRemote && (
                      <span className="rounded-md bg-emerald-50 px-2 py-0.5 text-[11px] font-medium text-emerald-700 border border-emerald-200/80">
                        Online / Từ xa
                      </span>
                    )}
                  </div>
                </div>

                {isProject && job.deadline && (
                  <div className="flex items-center justify-between gap-3 py-2.5">
                    <span className="shrink-0 text-ink-soft">Hạn hoàn thành</span>
                    <b className="text-right font-semibold text-navy">
                      {new Date(job.deadline).toLocaleTimeString("vi-VN", { hour: "2-digit", minute: "2-digit" })} ·{" "}
                      {new Date(job.deadline).toLocaleDateString("vi-VN", {
                        day: "2-digit",
                        month: "2-digit",
                        year: "numeric",
                      })}
                    </b>
                  </div>
                )}

                <div className="flex items-center justify-between gap-3 py-2.5">
                  <span className="shrink-0 text-ink-soft">Mức lương</span>
                  <b className="text-right text-sm font-semibold text-emerald-700">
                    {formatSalary(job.salary, job.salaryType, isProject)}
                  </b>
                </div>

                <div className="flex items-center justify-between gap-3 py-2.5">
                  <span className="shrink-0 text-ink-soft">Ngày đăng tin</span>
                  <b className="text-right font-semibold text-navy">
                    {new Date(job.createdAtUtc).toLocaleDateString("vi-VN", {
                      day: "2-digit",
                      month: "2-digit",
                      year: "numeric",
                    })}
                  </b>
                </div>

                <div className="flex items-start justify-between gap-3 py-2.5">
                  <span className="shrink-0 text-ink-soft">Hạn nhận hồ sơ</span>
                  <div className="text-right">
                    <b className={`block font-semibold ${isExpired ? "text-danger" : "text-navy"}`}>
                      {effectiveExpiredAt ? (
                        <>
                          <span className={isExpired ? "text-danger" : ""}>
                            {effectiveExpiredAt.toLocaleTimeString("vi-VN", { hour: "2-digit", minute: "2-digit" })} ·{" "}
                            {effectiveExpiredAt.toLocaleDateString("vi-VN", {
                              day: "2-digit",
                              month: "2-digit",
                              year: "numeric",
                            })}
                          </span>
                        </>
                      ) : (
                        "Chưa thiết lập"
                      )}
                    </b>
                    {effectiveExpiredAt && (() => {
                      const diffMs = effectiveExpiredAt.getTime() - Date.now()
                      if (diffMs <= 0) {
                        return (
                          <span className="mt-0.5 inline-flex items-center gap-1 text-[11px] font-semibold text-danger">
                            <svg viewBox="0 0 24 24" className="size-3 shrink-0" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                              <rect x="3" y="11" width="18" height="11" rx="2" />
                              <path d="M7 11V7a5 5 0 0 1 10 0v4" />
                            </svg>
                            Đã quá hạn
                          </span>
                        )
                      }
                      const diffHours = Math.ceil(diffMs / (1000 * 60 * 60))
                      const diffDays = Math.ceil(diffMs / (1000 * 60 * 60 * 24))
                      const isUrgentDeadline = diffDays <= 3
                      return (
                        <span
                          className={`mt-1 inline-block rounded-full px-2 py-0.5 text-[10px] font-bold ${
                            isUrgentDeadline
                              ? "bg-amber-100 text-amber-800 border border-amber-300"
                              : "bg-sky text-brand"
                          }`}
                        >
                          {diffHours < 24 ? `Còn ${diffHours} giờ` : `Còn ${diffDays} ngày`}
                        </span>
                      )
                    })()}
                  </div>
                </div>

                <div className="border-t border-rule pt-2.5">
                  <div className="mb-1 flex items-center justify-between gap-2">
                    <span className="text-ink-soft">Địa điểm làm việc</span>
                    {!job.isRemote && Boolean(job.latitude && job.longitude) && (
                      <button
                        type="button"
                        onClick={() => setShowMapModal(true)}
                        className="inline-flex items-center gap-1 text-[11px] font-semibold text-brand hover:underline cursor-pointer"
                      >
                        <span>📍</span>
                        <span>Xem vị trí</span>
                      </button>
                    )}
                  </div>
                  <p className="font-semibold text-navy leading-relaxed">
                    {job.isRemote ? "Làm việc Online / Từ xa" : job.address}
                  </p>
                </div>
              </div>

              {normStatus !== "Draft" && (
                <div className="space-y-2.5 border-t border-rule pt-4 text-xs">
                  <div className="flex items-center justify-between">
                    <span className="text-ink-soft">Hiển thị bảng tin</span>
                    {normStatus === "Closed" ? (
                      <span className="rounded-full bg-pink px-2.5 py-0.5 text-xs font-bold text-[#b4235a]">
                        Đã đóng
                      </span>
                    ) : isMgrRejected || isAiRejected ? (
                      <span className="rounded-full bg-danger px-2.5 py-0.5 text-xs font-bold text-white">
                        Bị từ chối
                      </span>
                    ) : isExpired ? (
                      <span className="rounded-full bg-danger/10 px-2.5 py-0.5 text-xs font-bold text-danger">
                        Đã hết hạn
                      </span>
                    ) : isChangesRequested ? (
                      <span className="rounded-full bg-amber-100 px-2.5 py-0.5 text-xs font-bold text-amber-900 border border-amber-300">
                        Tạm giữ: Cần chỉnh sửa
                      </span>
                    ) : isMgrPending || isAiFlaggedPending ? (
                      <span className="rounded-full bg-butter px-2.5 py-0.5 text-xs font-bold text-[#8a6a00]">
                        Chờ Quản lý duyệt
                      </span>
                    ) : isAiScanning ? (
                      <span className="rounded-full bg-blue-100 px-2.5 py-0.5 text-xs font-bold text-blue-900">
                        Đang kiểm duyệt tự động
                      </span>
                    ) : job.isHidden ? (
                      <span className="rounded-full bg-mist px-2.5 py-0.5 text-xs font-bold text-ink-soft">
                        Đang tạm ẩn
                      </span>
                    ) : (
                      <span className="rounded-full bg-mint px-2.5 py-0.5 text-xs font-bold text-[#12793a]">
                        Công khai
                      </span>
                    )}
                  </div>
                </div>
              )}
            </div>
          </Card>

        </div>
      </div>

      <JobVisibilityConfirmModal
        open={confirmHideModal}
        jobTitle={job.title}
        nextHidden={!job.isHidden}
        loading={togglingHide}
        onClose={() => setConfirmHideModal(false)}
        onConfirm={() => void handleConfirmToggleVisibility()}
      />

      <JobCloseConfirmModal
        open={confirmCloseModal && Boolean(job)}
        jobTitle={job.title}
        loading={closingJob}
        onClose={() => setConfirmCloseModal(false)}
        onConfirm={() => void handleConfirmCloseJob()}
      />

      <JobDeleteDraftConfirmModal
        open={confirmDeleteDraftModal && Boolean(job)}
        jobTitle={job.title}
        loading={deletingDraft}
        onClose={() => setConfirmDeleteDraftModal(false)}
        onConfirm={() => void handleConfirmDeleteDraft()}
      />

      <ConfirmDialog
        open={confirmCriteriaModal && Boolean(job)}
        title="Xác nhận lưu tiêu chí sàng lọc AI?"
        description={
          <>
            Bạn sắp cập nhật bộ tiêu chí sàng lọc AI gồm <strong>{draftCriteria.length} tiêu chí</strong> cho tin{" "}
            <strong>"{job.title}"</strong>.
          </>
        }
        details={
          <ul className="list-disc pl-4 space-y-1">
            <li>Số tiêu chí bắt buộc: <strong>{draftCriteria.filter((c) => c.isRequired).length}</strong>.</li>
            <li>Lưu ý quy tắc công bằng (BR-29): Ngay khi có ứng viên đầu tiên nộp đơn, bộ tiêu chí này sẽ bị <strong>khóa cứng</strong> và không thể chỉnh sửa nữa.</li>
          </ul>
        }
        confirmLabel="Xác nhận lưu tiêu chí"
        cancelLabel="Xem lại"
        tone="primary"
        busy={critSaving}
        onClose={() => setConfirmCriteriaModal(false)}
        onConfirm={() => void saveCriteria(true)}
      />

      {showMapModal && !job.isRemote && Boolean(job.latitude && job.longitude) && (
        <div
          className="fixed inset-0 z-50 flex items-center justify-center bg-navy/50 p-4 backdrop-blur-xs"
          onClick={() => setShowMapModal(false)}
        >
          <div
            className="w-full max-w-2xl overflow-hidden rounded-3xl border border-rule bg-white shadow-2xl"
            onClick={(e) => e.stopPropagation()}
          >
            <div className="flex items-center justify-between gap-4 border-b border-rule px-5 py-3.5">
              <h3 className="font-display text-base font-bold text-navy">Vị trí làm việc trên bản đồ</h3>
              <button
                type="button"
                onClick={() => setShowMapModal(false)}
                aria-label="Đóng"
                className="flex size-8 shrink-0 items-center justify-center rounded-full border border-rule text-xs font-bold text-ink-soft hover:border-navy hover:text-navy cursor-pointer"
              >
                ✕
              </button>
            </div>
            <div className="p-4 space-y-3">
              <JobLocationMap
                latitude={job.latitude}
                longitude={job.longitude}
                address={job.address}
                heightClass="h-80 sm:h-96"
                hideFooterActions
              />
              <div className="flex justify-end">
                <Button type="button" variant="ghost" onClick={() => setShowMapModal(false)} className="!py-1.5 text-xs">
                  Đóng
                </Button>
              </div>
            </div>
          </div>
        </div>
      )}
    </RecruiterShell>
  )
}
