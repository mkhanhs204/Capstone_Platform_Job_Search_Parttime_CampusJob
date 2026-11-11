import { useEffect, useState } from "react"
import { Pill, RecruiterShell } from "../../components/recruiter"
import { Card, areaCls } from "../../components/seeker"
import { Button, linkBtn } from "../../components/ui"
import {
  formatDaysOfWeekVi,
  getAiModerationBadge,
  getErrorMessage,
  getJobStatusBadge,
  getJobTypeBadge,
  getManagerModerationBadge,
  getProficiencyLabel,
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
  return reason
}

function formatSalary(salary?: number | null, salaryType?: string | unknown, isProject?: boolean): string {
  if (!salary) return "Thỏa thuận"
  const st = String(salaryType ?? "").toUpperCase()
  const unit =
    st === "PROJECT" || st === "4" || (isProject && (st === "DAILY" || st === "2" || st === "SHIFT" || st === "1"))
      ? "VNĐ/dự án"
      : st === "SHIFT" || st === "1"
      ? "VNĐ/ca"
      : st === "DAILY" || st === "2"
      ? "VNĐ/ngày"
      : st === "MONTHLY" || st === "3"
      ? "VNĐ/tháng"
      : "VNĐ/giờ"
  return `${Number(salary).toLocaleString("vi-VN")} ${unit}`
}

export default function RJobDetail({ id }: { id: number }) {
  const [job, setJob] = useState<RecruiterJobDetailDto | null>(null)
  const [criteriaMgmt, setCriteriaMgmt] = useState<JobCriteriaManagementDto | null>(null)
  const [loading, setLoading] = useState(true)
  const [errorMsg, setErrorMsg] = useState("")
  const [togglingHide, setTogglingHide] = useState(false)
  const [visibilitySuccessMsg, setVisibilitySuccessMsg] = useState("")
  const [confirmHideModal, setConfirmHideModal] = useState<boolean>(false)
  const [closingJob, setClosingJob] = useState(false)
  const [confirmCloseModal, setConfirmCloseModal] = useState<boolean>(false)
  const [openMenu, setOpenMenu] = useState(false)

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
  const [critError, setCritError] = useState("")
  const [critSuccess, setCritSuccess] = useState("")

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
    setErrorMsg("")
    setVisibilitySuccessMsg("")
    try {
      const nextHidden = !job.isHidden
      const res = await recruitersApi.toggleJobVisibility(job.id, nextHidden)
      setJob((prev) => (prev ? { ...prev, isHidden: res.isHidden } : prev))
      setVisibilitySuccessMsg(
        res.isHidden
          ? "Đã tạm ẩn tin tuyển dụng thành công. Tin sẽ không hiển thị trên bảng tin sinh viên."
          : "Đã mở lại hiển thị tin tuyển dụng thành công."
      )
      setConfirmHideModal(false)
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
    } finally {
      setTogglingHide(false)
    }
  }

  const handleConfirmCloseJob = async () => {
    if (!job) return
    setClosingJob(true)
    setErrorMsg("")
    setVisibilitySuccessMsg("")
    try {
      await recruitersApi.closeJob(job.id)
      setJob((prev) => (prev ? { ...prev, status: "Closed" } : prev))
      setVisibilitySuccessMsg("Đã đóng tin tuyển dụng thành công. Tin tuyển dụng đã dừng nhận hồ sơ ứng tuyển mới.")
      setConfirmCloseModal(false)
    } catch (e) {
      setErrorMsg(getErrorMessage(e))
    } finally {
      setClosingJob(false)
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
    if (draftCriteria.length >= 5) {
      setCritError("Tối đa 5 tiêu chí sàng lọc AI cho mỗi tin tuyển dụng.")
      return
    }
    const name = newCritName.trim()
    const val = newCritValue.trim()
    if (!name) {
      setCritError("Vui lòng nhập tên tiêu chí.")
      return
    }
    if (name.length > 150) {
      setCritError("Tên tiêu chí tối đa 150 ký tự.")
      return
    }
    if (!val) {
      setCritError("Vui lòng nhập mô tả tiêu chí.")
      return
    }
    if (val.length > 500) {
      setCritError("Mô tả tiêu chí tối đa 500 ký tự.")
      return
    }
    if (draftCriteria.some((c) => c.criterionName.trim().toLowerCase() === name.toLowerCase())) {
      setCritError(`Tiêu chí "${name}" đã tồn tại.`)
      return
    }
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

  const saveCriteria = async () => {
    if (!job) return
    setCritSaving(true)
    setCritError("")
    setCritSuccess("")
    try {
      const updated = await recruitersApi.updateJobCriteria(job.id, draftCriteria)
      setCriteriaMgmt(updated)
      setJob((prev) =>
        prev
          ? {
              ...prev,
              candidateCriteria: updated.criteria.map((c) => ({
                id: c.id,
                criterionName: c.criterionName,
                criterionValue: c.criterionValue,
                isRequired: c.isRequired,
              })),
            }
          : prev
      )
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
      <RecruiterShell active="jobs" title="Chi tiết tin tuyển dụng">
        <div className="py-20 text-center text-ink-soft">Đang tải thông tin chi tiết tin tuyển dụng...</div>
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
          <a href="#/r/jobs" className="font-semibold text-brand hover:underline">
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
  const isEditable = normStatus === "Draft" || normStatus === "Open"

  const jobType = normalizeJobType(job.jobType)
  const isRecurring = jobType === JobType.RecurringParttime
  const isProject = jobType === JobType.ProjectDeadline

  const effectiveExpiredAt = job.expiredAtUtc
    ? new Date(job.expiredAtUtc)
    : isProject && job.deadline
    ? new Date(job.deadline)
    : null
  const isExpired = Boolean(effectiveExpiredAt && effectiveExpiredAt.getTime() < Date.now())

  const isChangesRequested = mgrBadge[0] === "Cần chỉnh sửa"
  const isMgrRejected = mgrBadge[0] === "Quản trị từ chối"
  const isMgrPending = mgrBadge[0] === "Chờ Quản trị duyệt"
  const isAiScanning = aiBadge[0] === "AI: Đang quét"
  const isAiFlagged = aiBadge[0] === "AI: Gắn cờ"
  const isAiRejected = aiBadge[0] === "AI: Từ chối"

  const canToggleVisibility =
    normStatus === "Open" &&
    !isExpired &&
    !isChangesRequested &&
    !isMgrRejected &&
    !isMgrPending &&
    !isAiScanning
  // Dieu kien dong tin tuyen dung (chi ap dung cho tin Open hop le, chua het han va khong bi tam giu kiem duyet)
  const canCloseJob =
    normStatus === "Open" &&
    !isExpired &&
    !isChangesRequested &&
    !isMgrRejected &&
    !isMgrPending &&
    !isAiScanning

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
      titleClassName={job.urgent ? "text-[#b42318]" : "text-navy"}
      intro={
        <span className="flex flex-wrap items-center gap-2 text-xs">
          <span>
            Ngành nghề: <b className="text-navy">{job.categoryName}</b>
          </span>
          <span>·</span>
          <span className="inline-flex items-center gap-1 rounded-md bg-emerald-50 px-2 py-0.5 font-bold text-[#12793a] border border-emerald-200">
            💰 {formatSalary(job.salary, job.salaryType, isProject)}
          </span>
          <span>·</span>
          <Pill t={getJobTypeBadge(jobType)} />
          {job.isRemote && (
            <span className="rounded-full bg-emerald-50 text-emerald-800 border border-emerald-200 px-2.5 py-0.5 text-xs font-bold">
              Online / Từ xa
            </span>
          )}
        </span>
      }
      action={
        <div className="flex flex-wrap items-center gap-2">
          <a
            href="#/r/jobs"
            className="inline-flex items-center gap-1.5 rounded-full border border-rule bg-white px-4 py-2 text-sm font-semibold text-navy hover:border-brand hover:text-brand transition-colors shadow-sm"
          >
            ← Danh sách tin
          </a>

          {isEditable && !isExpired ? (
            <a
              href={`#/r/edit/${job.id}`}
              className={`rounded-full px-3.5 py-1.5 text-xs font-semibold transition-colors ${
                mgrBadge[0] === "Cần chỉnh sửa"
                  ? "bg-amber-500 hover:bg-amber-600 text-white font-bold shadow-sm"
                  : "border border-rule bg-white text-navy hover:border-brand hover:text-brand"
              }`}
            >
              {mgrBadge[0] === "Cần chỉnh sửa" ? "Sửa tin ngay" : "Chỉnh sửa tin"}
            </a>
          ) : isExpired ? (
            <button
              type="button"
              disabled
              title="Tin đã quá hạn nhận hồ sơ, không thể chỉnh sửa."
              className="rounded-full border border-slate-200 bg-slate-100 px-3.5 py-1.5 text-xs font-semibold text-slate-400 cursor-not-allowed inline-flex items-center gap-1.5 opacity-80"
            >
              <span>🔒</span>
              <span>Đã hết hạn nộp</span>
            </button>
          ) : null}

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
                className={`flex size-7 items-center justify-center rounded-full border transition-colors ${
                  openMenu
                    ? "border-navy bg-navy text-white shadow-sm"
                    : "border-rule bg-white text-ink-soft hover:border-navy hover:text-navy hover:bg-snow/60"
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

          {normStatus !== "Draft" && (
            <a
              href={`#/r/candidates?jobId=${job.id}`}
              className="rounded-full bg-sun hover:bg-sun-hover text-navy px-4 py-1.5 text-xs font-bold shadow-sm transition-colors"
            >
              Duyệt đơn ứng tuyển ({totalApplications})
            </a>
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

      {critSuccess && (
        <div className="mb-6 rounded-2xl border border-emerald-200 bg-mint/40 p-4 text-sm font-bold text-[#12793a]">
          ✓ {critSuccess}
        </div>
      )}

      {/* 4 THẺ CHỈ SỐ NHANH (KEY METRICS BAR) */}
      <div className="mb-6 grid grid-cols-2 gap-4 sm:grid-cols-4">
        {/* Thẻ 1: Loại công việc / Số ca */}
        <div className="rounded-2xl border border-rule bg-white p-4 shadow-sm">
          <span className="block text-xs font-medium text-ink-soft">
            {isRecurring ? "Số nhóm ca" : isProject ? "Hình thức" : "Tổng số ca"}
          </span>
          <div className="mt-1.5 flex items-baseline gap-1.5">
            <span className="font-display text-xl sm:text-2xl font-extrabold text-navy">
              {isRecurring
                ? job.recurringShifts?.length ?? 0
                : isProject
                ? "Dự án"
                : job.shifts.length}
            </span>
            <span className="text-xs font-semibold text-ink-soft">
              {isRecurring ? "nhóm" : isProject ? "· Khoán việc" : "ca"}
            </span>
          </div>
        </div>

        {/* Thẻ 2: Tổng chỉ tiêu tuyển */}
        <div className="rounded-2xl border border-rule bg-white p-4 shadow-sm">
          <span className="block text-xs font-medium text-ink-soft">Tổng chỉ tiêu tuyển</span>
          <div className="mt-1.5 flex items-baseline gap-1.5">
            <span className="font-display text-2xl font-extrabold text-navy">
              {totalVacancies}
            </span>
            <span className="text-xs font-semibold text-ink-soft">người</span>
          </div>
        </div>

        {/* Thẻ 3: Tiến độ tuyển */}
        <div className="rounded-2xl border border-rule bg-white p-4 shadow-sm">
          <span className="block text-xs font-medium text-ink-soft">Tiến độ tuyển</span>
          <div className="mt-1.5 flex items-baseline justify-between">
            <div className="flex items-baseline gap-1.5">
              <span className="font-display text-2xl font-extrabold text-[#12793a]">
                {totalConfirmed}
              </span>
              <span className="text-xs font-semibold text-ink-soft">/ {totalVacancies} người</span>
            </div>
            <span className="rounded-md bg-mint/60 px-2 py-0.5 text-xs font-bold text-[#12793a]">
              {fillPct}%
            </span>
          </div>
        </div>

        {/* Thẻ 4: Đơn ứng tuyển */}
        <div className="rounded-2xl border border-rule bg-white p-4 shadow-sm">
          <span className="block text-xs font-medium text-ink-soft">Đơn ứng tuyển</span>
          <div className="mt-1.5 flex items-baseline gap-1.5">
            <span className="font-display text-2xl font-extrabold text-navy">
              {totalApplications}
            </span>
            <span className="text-xs font-semibold text-ink-soft">đơn</span>
          </div>
        </div>
      </div>

      {/* BỐ CỤC 2 CỘT CÂN ĐỐI */}
      <div className="grid gap-6 xl:grid-cols-[1fr_360px] items-start">
        {/* CỘT TRÁI (2/3): Bảng Ca làm việc / Nhóm ca / Dự án, Tiêu chí AI, Nội dung chi tiết */}
        <div className="space-y-6">
          {/* 1. Bảng tiến độ ca làm việc / nhóm ca / thông tin dự án */}
          {isRecurring ? (
            <Card title="Lịch các nhóm ca làm việc cố định">
              {job.recurringShifts && job.recurringShifts.length > 0 ? (
                <div className="overflow-x-auto">
                  <table className="w-full text-left text-sm">
                    <thead>
                      <tr className="border-b border-rule text-xs font-bold uppercase text-ink-soft">
                        <th className="py-3 px-2">Nhóm ca</th>
                        <th className="py-3 px-3">Lịch trong tuần</th>
                        <th className="py-3 px-3">Giờ làm việc</th>
                        <th className="py-3 px-3">Giai đoạn</th>
                        <th className="py-3 px-3 text-center">Chỉ tiêu</th>
                        <th className="py-3 px-3 text-center">Đã tuyển</th>
                        <th className="py-3 px-3 text-center">Chờ phản hồi</th>
                        <th className="py-3 px-3 text-center">Còn trống</th>
                        <th className="py-3 px-3 text-right">Đơn ứng tuyển</th>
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
                            <td className="py-3.5 px-3 font-semibold text-navy text-xs">
                              {formatDaysOfWeekVi(rs.daysOfWeek)}
                            </td>
                            <td className="py-3.5 px-3 text-xs">
                              <span className="font-mono font-semibold tabular-nums text-ink-soft">
                                {toShortTime(rs.startTime)} – {toShortTime(rs.endTime)}
                              </span>
                            </td>
                            <td className="py-3.5 px-3 text-xs text-ink-soft">
                              <span>{formatWorkDateVi(rs.startDate)} – {formatWorkDateVi(rs.endDate)}</span>
                            </td>
                            <td className="py-3.5 px-3 text-center font-bold text-navy">{rs.vacancies}</td>
                            <td className="py-3.5 px-3 text-center font-bold text-[#12793a]">{rs.confirmedCount}</td>
                            <td className="py-3.5 px-3 text-center font-bold text-[#8a6a00]">{rs.activeOfferedCount}</td>
                            <td className="py-3.5 px-3 text-center">
                              <span
                                className={`rounded-full px-2.5 py-0.5 text-xs font-bold ${
                                  available > 0 ? "bg-mint text-[#12793a]" : "bg-pink text-[#b4235a]"
                                }`}
                              >
                                {available > 0 ? `Còn ${available}` : "Đã đủ"}
                              </span>
                            </td>
                            <td className="py-3.5 px-3 text-right">
                              <a
                                href={`#/r/candidates?jobId=${job.id}&recurringShiftId=${rs.id}`}
                                className="inline-block rounded-full bg-sky px-3 py-1 text-xs font-bold text-brand hover:bg-brand hover:text-white transition-colors"
                              >
                                {rs.totalApplications ?? 0} đơn →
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
            <Card title="Tiến độ thực hiện & Bàn giao sản phẩm">
              <div className="overflow-x-auto">
                <table className="w-full text-left text-sm">
                  <thead>
                    <tr className="border-b border-rule text-xs font-bold uppercase text-ink-soft">
                      <th className="py-3 px-3">Hạng mục công việc</th>
                      <th className="py-3 px-3">Hạn chót bàn giao</th>
                      <th className="py-3 px-3 text-center">Chỉ tiêu</th>
                      <th className="py-3 px-3 text-center">Đã tuyển</th>
                      <th className="py-3 px-3 text-center">Còn trống</th>
                      <th className="py-3 px-3 text-right">Đơn ứng tuyển</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-rule font-medium">
                    <tr className="hover:bg-snow/60">
                      <td className="py-3.5 px-3">
                        <span className="font-bold text-xs text-brand block">
                          Bàn giao sản phẩm dự án
                        </span>
                        <span className="text-[11px] text-ink-soft block mt-0.5 max-w-xs truncate">
                          {job.title}
                        </span>
                      </td>
                      <td className="py-3.5 px-3">
                        {job.deadline ? (
                          <div>
                            <span className="font-semibold text-navy text-xs block">
                              {new Date(job.deadline).toLocaleTimeString("vi-VN", { hour: "2-digit", minute: "2-digit" })} ·{" "}
                              {new Date(job.deadline).toLocaleDateString("vi-VN", {
                                day: "2-digit",
                                month: "2-digit",
                                year: "numeric",
                              })}
                            </span>
                            {(() => {
                              const diffDays = Math.ceil(
                                (new Date(job.deadline).getTime() - Date.now()) / (1000 * 60 * 60 * 24)
                              )
                              return (
                                <span
                                  className={`inline-block mt-1 rounded-full px-2 py-0.5 text-[10px] font-bold ${
                                    diffDays <= 3
                                      ? "bg-amber-100 text-amber-800 border border-amber-300"
                                      : "bg-indigo-50 text-indigo-700 border border-indigo-200"
                                  }`}
                                >
                                  {diffDays > 0 ? `⏳ Còn ${diffDays} ngày` : "⛔ Đã đến hạn"}
                                </span>
                              )
                            })()}
                          </div>
                        ) : (
                          <span className="text-xs text-ink-soft">Không quy định</span>
                        )}
                      </td>
                      <td className="py-3.5 px-3 text-center font-bold text-navy">{totalVacancies}</td>
                      <td className="py-3.5 px-3 text-center font-bold text-[#12793a]">{totalConfirmed}</td>
                      <td className="py-3.5 px-3 text-center">
                        <span
                          className={`rounded-full px-2.5 py-0.5 text-xs font-bold ${
                            totalVacancies - totalConfirmed > 0 ? "bg-mint text-[#12793a]" : "bg-pink text-[#b4235a]"
                          }`}
                        >
                          {totalVacancies - totalConfirmed > 0 ? `Còn ${totalVacancies - totalConfirmed}` : "Đã đủ"}
                        </span>
                      </td>
                      <td className="py-3.5 px-3 text-right">
                        <a
                          href={`#/r/candidates?jobId=${job.id}`}
                          className="inline-block rounded-full bg-sky px-3 py-1 text-xs font-bold text-brand hover:bg-brand hover:text-white transition-colors"
                        >
                          {totalApplications} đơn →
                        </a>
                      </td>
                    </tr>
                  </tbody>
                </table>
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
                            <td className="py-3.5 px-2 font-bold text-xs text-brand">Ca {idx + 1}</td>
                            <td className="py-3.5 px-3 font-semibold text-navy tabular-nums">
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
                            <td className="py-3.5 px-3 text-center">
                              <span
                                className={`rounded-full px-2.5 py-0.5 text-xs font-bold ${
                                  available > 0 ? "bg-mint text-[#12793a]" : "bg-pink text-[#b4235a]"
                                }`}
                              >
                                {available > 0 ? `Còn ${available}` : "Đã đủ"}
                              </span>
                            </td>
                            <td className="py-3.5 px-3 text-right">
                              <a
                                href={`#/r/candidates?jobId=${job.id}&shiftId=${s.id}`}
                                className="inline-block rounded-full bg-sky px-3 py-1 text-xs font-bold text-brand hover:bg-brand hover:text-white transition-colors"
                              >
                                {s.totalApplications} đơn →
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
            {criteriaLocked && (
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

                    {/* Chỉ hiển thị số liệu thống kê khi tin đã có ứng viên nộp đơn */}
                    {totalApplications > 0 && (
                      <div className="flex flex-wrap items-center gap-2 text-xs font-semibold">
                        <span className="rounded-lg bg-mint/70 px-2.5 py-1 text-[#12793a]">
                          Đạt: {c.matchedCount ?? 0}
                        </span>
                        <span className="rounded-lg bg-pink/60 px-2.5 py-1 text-[#b4235a]">
                          Không đạt: {c.noMatchCount ?? 0}
                        </span>
                        {(c.unknownCount ?? 0) > 0 && (
                          <span className="rounded-lg bg-butter/60 px-2.5 py-1 text-[#8a6a00]">
                            Chưa rõ: {c.unknownCount}
                          </span>
                        )}
                      </div>
                    )}
                  </div>
                ))}
              </div>
            ) : (
              <p className="text-sm text-ink-soft">
                Tin tuyển dụng này chưa thiết lập tiêu chí sàng lọc AI.
              </p>
            )}
          </Card>

          {/* 3. Nội dung mô tả công việc */}
          <Card title="Mô tả & Yêu cầu công việc">
            <div className="space-y-5">
              <div>
                <span className="mb-1.5 block text-xs font-bold uppercase tracking-wider text-ink-soft">
                  Mô tả nhiệm vụ
                </span>
                <p className="whitespace-pre-line text-sm leading-relaxed text-ink">
                  {job.description || "Chưa có mô tả."}
                </p>
              </div>

              {job.requirements && (
                <div className="border-t border-rule pt-4">
                  <span className="mb-1.5 block text-xs font-bold uppercase tracking-wider text-ink-soft">
                    Yêu cầu đối với sinh viên
                  </span>
                  <p className="whitespace-pre-line text-sm leading-relaxed text-ink">
                    {job.requirements}
                  </p>
                </div>
              )}
            </div>
          </Card>
        </div>

        {/* CỘT PHẢI (1/3): Thông tin tổng quan & Kỹ năng yêu cầu */}
        <div className="space-y-6">
          {/* Cảnh báo nổi bật duy nhất theo thứ tự ưu tiên (Single Notification Banner) */}
          {normStatus !== "Draft" && (() => {
            if (isMgrRejected) {
              return (
                <div className="rounded-2xl border border-danger/30 bg-danger/10 p-4 text-xs space-y-2">
                  <div className="flex items-center gap-2 font-bold text-danger">
                    <span>🛑</span>
                    <span>Quản trị viên đã từ chối tin tuyển dụng</span>
                  </div>
                  <p className="text-ink leading-relaxed">
                    Tin tuyển dụng đã bị Quản trị viên từ chối phê duyệt do vi phạm tiêu chuẩn hoặc chính sách cộng đồng. Vui lòng kiểm tra và chỉnh sửa lại nội dung tin.
                  </p>
                  {isEditable && (
                    <a
                      href={`#/r/edit/${job.id}`}
                      className="inline-block font-bold text-danger underline hover:text-danger/80"
                    >
                      Chỉnh sửa lại nội dung →
                    </a>
                  )}
                </div>
              )
            }

            if (isChangesRequested) {
              return (
                <div className="rounded-2xl border border-amber-300 bg-amber-50 p-4 text-xs space-y-2">
                  <div className="flex items-center gap-2 font-bold text-amber-900">
                    <span>⚠️</span>
                    <span>Quản trị viên yêu cầu chỉnh sửa lại tin tuyển dụng</span>
                  </div>
                  <p className="text-ink leading-relaxed">
                    Tin đã xuất bản nhưng <b>đang tạm ngừng hiển thị trên Chợ việc làm</b> do Quản trị viên yêu cầu điều chỉnh lại nội dung. 
                  </p>
                  {isEditable && (
                    <a
                      href={`#/r/edit/${job.id}`}
                      className="inline-block font-bold text-amber-800 underline hover:text-amber-900"
                    >
                      Chỉnh sửa tin ngay →
                    </a>
                  )}
                </div>
              )
            }

            if (isAiFlagged) {
              return (
                <div className="rounded-2xl border border-amber-200 bg-butter/25 p-4 text-xs space-y-2">
                  <div className="flex items-center gap-2 font-bold text-[#8a6a00]">
                    <span>🔍</span>
                    <span>Tin đang chờ Quản trị viên kiểm duyệt</span>
                  </div>
                  <p className="text-ink leading-relaxed">
                    Hệ thống AI đã gắn cờ cảnh báo nội dung nghi vấn. Quản trị viên đang xem xét tin tuyển dụng này trước khi cho phép hiển thị công khai.
                  </p>
                  {isEditable && (
                    <a
                      href={`#/r/edit/${job.id}`}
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
                    Nội dung tin vi phạm chính sách đăng tin tự động của hệ thống. Vui lòng kiểm tra và chỉnh sửa lại nội dung tin.
                  </p>
                  {isEditable && (
                    <a
                      href={`#/r/edit/${job.id}`}
                      className="inline-block font-bold text-danger underline hover:text-danger/80"
                    >
                      Chỉnh sửa tin ngay →
                    </a>
                  )}
                </div>
              )
            }

            if (isAiScanning) {
              return (
                <div className="rounded-2xl border border-blue-200 bg-blue-50/70 p-4 text-xs space-y-2">
                  <div className="flex items-center gap-2 font-bold text-blue-900">
                    <span>⏳</span>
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
                <div className="mt-2 flex items-start gap-2 rounded-2xl border border-amber-200 bg-amber-50 p-4 text-xs text-amber-800">
                  <span className="text-sm">⏳</span>
                  <div>
                    <span>Tin đã xuất bản nhưng <b>đang chờ Quản trị viên phê duyệt</b> trước khi hiển thị công khai tới sinh viên.</span>
                  </div>
                </div>
              )
            }

            return null
          })()}

          {/* 4. Thông tin tổng quan & Kiểm duyệt */}
          <Card
            title="Thông tin tuyển dụng"
            aside={
              <div className="flex items-center gap-1.5">
                <Pill t={getJobTypeBadge(jobType)} />
                <Pill t={badge} />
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

              <div className="space-y-3 rounded-2xl border border-rule bg-snow p-4 text-xs">
                <div className="flex items-center justify-between">
                  <span className="text-ink-soft">Hình thức công việc</span>
                  <div className="flex items-center gap-1.5">
                    <b className="text-navy">{getJobTypeBadge(jobType)[0]}</b>
                    {job.isRemote && (
                      <span className="rounded-md bg-blue-50 px-2 py-0.5 text-[11px] font-semibold text-blue-700 border border-blue-200">
                        Online / Từ xa
                      </span>
                    )}
                  </div>
                </div>

                {isProject && job.deadline && (
                  <div className="flex items-center justify-between">
                    <span className="text-ink-soft">Hạn hoàn thành</span>
                    <b className="text-navy">
                      {new Date(job.deadline).toLocaleTimeString("vi-VN", { hour: "2-digit", minute: "2-digit" })} ·{" "}
                      {new Date(job.deadline).toLocaleDateString("vi-VN", {
                        day: "2-digit",
                        month: "2-digit",
                        year: "numeric",
                      })}
                    </b>
                  </div>
                )}

                <div className="flex items-center justify-between">
                  <span className="text-ink-soft">Mức lương</span>
                  <b className="text-sm text-[#12793a]">
                    {formatSalary(job.salary, job.salaryType, isProject)}
                  </b>
                </div>

                <div className="flex items-center justify-between">
                  <span className="text-ink-soft">Ngày đăng tin</span>
                  <b className="text-navy">
                    {new Date(job.createdAtUtc).toLocaleDateString("vi-VN", {
                      day: "2-digit",
                      month: "2-digit",
                      year: "numeric",
                    })}
                  </b>
                </div>

                <div className="flex items-center justify-between">
                  <span className="text-ink-soft">Hạn nhận hồ sơ</span>
                  <b className={`text-right ${isExpired ? "text-danger font-bold" : "text-navy font-bold"}`}>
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
                        {isExpired && (
                          <span className="block text-[10px] font-extrabold text-danger mt-0.5">
                            🔒 Đã quá hạn
                          </span>
                        )}
                      </>
                    ) : (
                      "Chưa thiết lập"
                    )}
                  </b>
                </div>

                <div className="border-t border-rule pt-2.5">
                  <span className="block text-ink-soft mb-1">Địa điểm làm việc</span>
                  <p className="font-semibold text-navy leading-relaxed">
                    {job.isRemote
                      ? "🌐 Làm việc Online / Từ xa (Không yêu cầu có mặt tại văn phòng)"
                      : job.address}
                  </p>
                </div>
              </div>

              {normStatus !== "Draft" && (
                <div className="space-y-2.5 border-t border-rule pt-4 text-xs">
                  <div className="flex items-center justify-between">
                    <span className="text-ink-soft">Hiển thị Chợ việc làm</span>
                    {job.isHidden ? (
                      <span className="rounded-full bg-mist px-2.5 py-0.5 text-xs font-bold text-ink-soft">
                        Đang tạm ẩn
                      </span>
                    ) : isChangesRequested ? (
                      <span className="rounded-full bg-amber-100 px-2.5 py-0.5 text-xs font-bold text-amber-900 border border-amber-300">
                        Tạm giữ: Cần chỉnh sửa
                      </span>
                    ) : isMgrRejected ? (
                      <span className="rounded-full bg-danger px-2.5 py-0.5 text-xs font-bold text-white">
                        Bị từ chối
                      </span>
                    ) : isMgrPending || isAiFlagged ? (
                      <span className="rounded-full bg-butter px-2.5 py-0.5 text-xs font-bold text-[#8a6a00]">
                        Chờ Quản trị duyệt
                      </span>
                    ) : isAiScanning ? (
                      <span className="rounded-full bg-blue-100 px-2.5 py-0.5 text-xs font-bold text-blue-900">
                        Đang kiểm duyệt tự động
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

          {/* 5. Kỹ năng yêu cầu */}
          <Card title={`Kỹ năng yêu cầu (${job.requiredSkills?.length || 0})`}>
            {job.requiredSkills && job.requiredSkills.length > 0 ? (
              <div className="space-y-2.5">
                {job.requiredSkills.map((sk) => (
                  <div
                    key={sk.skillId}
                    className="flex items-center justify-between rounded-xl border border-rule bg-snow px-3.5 py-2.5 text-xs"
                  >
                    <span className="font-bold text-navy">
                      {sk.skillName || `Kỹ năng #${sk.skillId}`}
                    </span>
                    <span className="rounded-md bg-sky px-2.5 py-1 font-bold text-brand">
                      {getProficiencyLabel(sk.minimumLevel)}
                    </span>
                  </div>
                ))}
              </div>
            ) : (
              <p className="text-xs text-ink-soft">
                Không bắt buộc kỹ năng chuyên môn cụ thể.
              </p>
            )}
          </Card>
        </div>
      </div>

      {/* Hộp thoại xác nhận Ẩn / Hiện tin */}
      {confirmHideModal && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-navy/40 p-4 backdrop-blur-sm">
          <div className="w-full max-w-md rounded-3xl bg-white p-6 shadow-2xl">
            <div className="flex items-center gap-3">
              <span className="flex size-10 items-center justify-center rounded-2xl bg-amber-100 text-xl text-amber-800">
                {!job.isHidden ? "👁️‍🗨️" : "✨"}
              </span>
              <div>
                <h3 className="font-display text-base font-bold text-navy">
                  {!job.isHidden ? "Xác nhận tạm ẩn tin" : "Xác nhận mở hiển thị tin"}
                </h3>
                <p className="text-xs text-ink-soft">
                  {job.title}
                </p>
              </div>
            </div>

            <p className="mt-4 text-xs leading-relaxed text-ink">
              {!job.isHidden
                ? "Tin tuyển dụng sẽ tạm thời không xuất hiện trên bảng tin tìm việc và ngừng tiếp nhận thêm hồ sơ ứng tuyển mới. Bạn có thể mở lại hiển thị bất cứ lúc nào."
                : "Tin tuyển dụng sẽ được hiển thị công khai trở lại trên bảng tin để các ứng viên sinh viên tiếp tục nộp hồ sơ."}
            </p>

            <div className="mt-6 flex justify-end gap-3">
              <Button
                variant="ghost"
                disabled={togglingHide}
                onClick={() => setConfirmHideModal(false)}
                className="!text-xs"
              >
                Hủy bỏ
              </Button>
              <Button
                variant={!job.isHidden ? "primary" : "accent"}
                disabled={togglingHide}
                onClick={() => void handleConfirmToggleVisibility()}
                className="!text-xs font-bold"
              >
                {togglingHide
                  ? "Đang xử lý..."
                  : !job.isHidden
                  ? "Tạm ẩn tin"
                  : "Mở hiển thị"}
              </Button>
            </div>
          </div>
        </div>
      )}

      {/* Hộp thoại xác nhận Đóng tin */}
      {confirmCloseModal && job && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-navy/40 p-4 backdrop-blur-sm">
          <div className="w-full max-w-md rounded-3xl bg-white p-6 shadow-2xl">
            <div className="flex items-center gap-3">
              <span className="flex size-10 items-center justify-center rounded-2xl bg-danger/10 text-xl text-danger">
                🛑
              </span>
              <div>
                <h3 className="font-display text-base font-bold text-navy">
                  Xác nhận đóng tin tuyển dụng
                </h3>
                <p className="text-xs text-ink-soft">
                  {job.title}
                </p>
              </div>
            </div>

            <p className="mt-4 text-xs leading-relaxed text-ink">
              Khi đóng tin, tin tuyển dụng sẽ ngừng nhận thêm hồ sơ mới từ ứng viên sinh viên. Toàn bộ danh sách ứng viên và ca làm việc hiện tại vẫn được bảo toàn nguyên vẹn để bạn tiếp tục duyệt hồ sơ. Thao tác này không thể hoàn tác trực tiếp.
            </p>

            <div className="mt-6 flex justify-end gap-3">
              <Button
                variant="ghost"
                disabled={closingJob}
                onClick={() => setConfirmCloseModal(false)}
                className="!text-xs"
              >
                Hủy bỏ
              </Button>
              <Button
                variant="primary"
                disabled={closingJob}
                onClick={() => void handleConfirmCloseJob()}
                className="!bg-danger !text-white hover:!bg-danger/90 !text-xs font-bold"
              >
                {closingJob ? "Đang xử lý..." : "Đóng tin tuyển dụng"}
              </Button>
            </div>
          </div>
        </div>
      )}
    </RecruiterShell>
  )
}
