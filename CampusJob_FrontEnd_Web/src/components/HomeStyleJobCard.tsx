import { useCallback, useEffect, useRef, useState } from "react"
import { navigate } from "../routing"
import { buildJourneyLink } from "../utils/journeyLink"
import { createPortal } from "react-dom"
import { formatShiftSalaryVi } from "../api/applications"
import { extractNameInitials } from "../utils/nameInitials"
import { jobsApi, type JobDetailDto, type JobSummaryDto, type ScoreExplanationDto } from "../api/jobs"
import { normalizeJobType } from "../api/recruiters"
import { actions, useStore } from "../store"

export type HomeStyleJobItem = Pick<
  JobSummaryDto,
  "id" | "title" | "companyName" | "urgent"
> &
  Partial<
    Pick<
      JobSummaryDto,
      | "companyAvatarUrl"
      | "address"
      | "salaryPerHour"
      | "salaryType"
      | "nextStartTime"
      | "nextEndTime"
      | "availableShiftsCount"
      | "matchScore"
      | "isSaved"
      | "isCompanyVerified"
      | "verifiedEmployerType"
      | "verificationBadgeLabel"
      | "categoryName"
      | "distanceKm"
      | "jobType"
      | "isRemote"
      | "deadline"
    >
  > & {
    salary?: number | null
    salaryDisplay?: string | null
    highlights?: string[]
    explanation?: ScoreExplanationDto | null
  }

const logoTints = [
  "bg-[#ffe4ec] text-[#e0457b]",
  "bg-[#fff1e6] text-[#ee6c1f]",
  "bg-[#e6f0ff] text-[#2f6bff]",
  "bg-[#e6f8ec] text-[#1f9d55]",
  "bg-[#efe8ff] text-[#7a55e6]",
]

export function initialsOf(name?: string | null): string {
  return extractNameInitials(name, { position: "first", fallback: "CJ" })
}

export function formatDistanceVi(distanceKm: number): string {
  const safeKm = Number.isFinite(distanceKm) ? Math.max(0, distanceKm) : 0
  if (safeKm < 1) {
    if (safeKm <= 0) return "0 m"
    const meters = Math.round(safeKm * 100) * 10
    if (meters >= 1000) return "1.0 km"
    return `${Math.max(10, meters)} m`
  }
  return `${(Math.round(safeKm * 10) / 10).toFixed(1)} km`
}

export function formatJobLocation(address?: string | null): string {
  if (!address) return "Hà Nội"
  const parts = address.split(",").map((s) => s.trim()).filter(Boolean)
  const clean = (s: string) =>
    s
      .replace(/^(Thành phố|Tỉnh|TP\.?)\s+/i, "")
      .replace(/^Quận\s+(?!\d)/i, "")
      .replace(/^(Huyện|Phường|Xã|Thị xã)\s+/i, "")
  if (parts.length >= 2) return `${clean(parts[parts.length - 2])}, ${clean(parts[parts.length - 1])}`
  return clean(parts[0] || address)
}

export function formatJobShift(start?: string | null, end?: string | null): string | null {
  if (!start || !end) return null
  const s = String(start).slice(0, 5)
  const e = String(end).slice(0, 5)
  const hour = Number(s.slice(0, 2))
  const label = Number.isNaN(hour) ? "Ca làm" : hour < 11 ? "Ca sáng" : hour < 17 ? "Ca chiều" : "Ca tối"
  return `${label} (${s} – ${e})`
}

export function formatJobSalary(job: HomeStyleJobItem): string {
  if (job.salaryDisplay) return job.salaryDisplay
  const value = job.salary ?? job.salaryPerHour
  if (value == null) return "Thỏa thuận"
  return formatShiftSalaryVi(value, job.salaryType, job.title).replace(" đ/", "đ/")
}

function formatViDateShort(iso?: string | null): string | null {
  if (!iso) return null
  const d = new Date(iso)
  if (Number.isNaN(d.getTime())) return null
  return d.toLocaleDateString("vi-VN", { day: "2-digit", month: "2-digit", year: "numeric" })
}

export function VerifiedCompanyBadge({
  className = "size-4",
  label = "Đã xác thực",
}: {
  className?: string
  label?: string | null
}) {
  const title = label?.trim() || "Đã xác thực"
  return (
    <span className="inline-flex shrink-0 items-center" title={title}>
      <svg viewBox="0 0 24 24" className={`${className} shrink-0`} aria-label={title}>
        <path fill="#1d7bf2" d="M3.85 8.62a4 4 0 0 1 4.78-4.77 4 4 0 0 1 6.74 0 4 4 0 0 1 4.78 4.78 4 4 0 0 1 0 6.74 4 4 0 0 1-4.77 4.78 4 4 0 0 1-6.75 0 4 4 0 0 1-4.78-4.77 4 4 0 0 1 0-6.76Z" />
        <path d="m9 12 2 2 4-4" fill="none" stroke="#fff" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" />
      </svg>
    </span>
  )
}

function CompanyLogo({ job }: { job: HomeStyleJobItem }) {
  const [failed, setFailed] = useState(false)
  if (job.companyAvatarUrl && !failed) {
    return (
      <img
        src={job.companyAvatarUrl}
        alt={job.companyName}
        onError={() => setFailed(true)}
        className="size-14 shrink-0 rounded-2xl border border-[#edf1f8] bg-white object-cover"
      />
    )
  }
  const tint = logoTints[Math.abs(job.id ?? 0) % logoTints.length]
  return (
    <span className={`grid size-14 shrink-0 place-items-center rounded-2xl font-display text-lg font-bold ${tint}`}>
      {initialsOf(job.companyName)}
    </span>
  )
}

export function HomeStyleJobCard({
  job,
  onHoverStart,
  onHoverEnd,
  isPreviewActive,
  onShowRoute,
}: {
  job: HomeStyleJobItem
  /** Trang đang có sẵn bản đồ thì mở ngay tại chỗ; nơi khác chuyển sang trang bản đồ. */
  onShowRoute?: (jobId: number) => void
  onHoverStart?: (job: HomeStyleJobItem, rect: DOMRect) => void
  onHoverEnd?: () => void
  isPreviewActive?: boolean
}) {
  const { saved, removedSavedIds = [], user } = useStore()
  const cardRef = useRef<HTMLAnchorElement | null>(null)
  const isSaved = Boolean(
    user && (saved.includes(job.id) || (Boolean(job.isSaved) && !removedSavedIds.includes(job.id)))
  )
  const shift = formatJobShift(job.nextStartTime, job.nextEndTime)
  const matchPercent =
    job.matchScore != null && Number(job.matchScore) > 0
      ? Math.round(Number(job.matchScore))
      : null

  const toggleSave = (e: React.MouseEvent) => {
    e.preventDefault()
    e.stopPropagation()
    if (!user) {
      navigate(`/login?next=job/${job.id}`)
      return
    }
    actions.toggleSave(job.id, isSaved)
  }

  // Dành cho ứng viên và khách; việc từ xa và việc dự án không có chuyện đi lại theo giờ ca.
  const canShowRoute = (!user?.role || user.role === "seeker") && !job.isRemote && normalizeJobType(job.jobType) !== 3
  const showRoute = (e: React.MouseEvent) => {
    e.preventDefault()
    e.stopPropagation()
    if (onShowRoute) onShowRoute(job.id)
    else navigate(buildJourneyLink(job.id))
  }

  return (
    <a
      ref={cardRef}
      href={`/job/${job.id}`}
      className={`group relative flex h-full gap-4 rounded-[20px] border bg-white p-4 shadow-[0_10px_30px_-22px_rgba(15,23,42,0.25)] transition-all duration-200 hover:-translate-y-0.5 hover:border-brand/35 hover:shadow-[0_18px_36px_-20px_rgba(29,78,216,0.3)] ${
        isPreviewActive ? "border-brand/45 ring-2 ring-brand/15" : "border-[#e3e9f6]"
      }`}
    >
      <CompanyLogo job={job} />

      <div className="flex min-w-0 flex-1 flex-col">
        {(job.urgent || matchPercent != null) && (
          <div className="mb-1 flex flex-wrap items-center gap-1">
            {job.urgent && (
              <span className="inline-flex shrink-0 items-center gap-0.5 rounded-full bg-[#fff0f0] px-2 py-0.5 text-[11px] font-bold text-[#e5484d]">
                <svg viewBox="0 0 24 24" className="size-3" fill="currentColor" aria-hidden="true">
                  <path d="M4 14a1 1 0 0 1-.78-1.63l9.9-10.2a.5.5 0 0 1 .86.46l-1.92 6.02A1 1 0 0 0 13 10h7a1 1 0 0 1 .78 1.63l-9.9 10.2a.5.5 0 0 1-.86-.46l1.92-6.02A1 1 0 0 0 11 14z" />
                </svg>
                Tuyển gấp
              </span>
            )}
            {matchPercent != null && (
              <span className="shrink-0 rounded-full bg-emerald-50 px-2 py-0.5 text-[11px] font-bold text-emerald-700">
                {matchPercent}% phù hợp
              </span>
            )}
          </div>
        )}

        <h3
          onMouseEnter={(e) =>
            onHoverStart?.(job, cardRef.current?.getBoundingClientRect() ?? e.currentTarget.getBoundingClientRect())
          }
          onMouseLeave={() => onHoverEnd?.()}
          className="line-clamp-2 font-display text-[15px] font-bold leading-snug text-navy transition-colors hover:text-brand"
          title={job.title}
        >
          {job.title}
        </h3>

        <p className="mt-0.5 flex min-w-0 items-center gap-1 text-[13px] text-ink-soft">
          <span className="truncate">{job.companyName || "Doanh nghiệp"}</span>
          {Boolean(job.isCompanyVerified) && (
            <VerifiedCompanyBadge className="size-3.5" label={job.verificationBadgeLabel} />
          )}
        </p>

        {job.highlights && job.highlights.length > 0 && (
          <div className="mt-2 flex flex-wrap gap-1.5">
            {job.highlights.slice(0, 2).map((h, idx) => (
              <span
                key={idx}
                className="inline-flex items-center gap-1 rounded-md border border-purple-100 bg-purple-50 px-2 py-0.5 text-[11px] font-medium text-purple-700"
              >
                <svg viewBox="0 0 24 24" className="size-3 shrink-0 text-purple-600" fill="none" stroke="currentColor" strokeWidth="2.5" aria-hidden="true">
                  <polyline points="20 6 9 17 4 12" />
                </svg>
                <span>{h}</span>
              </span>
            ))}
          </div>
        )}

        {job.explanation && (() => {
          const isProject = normalizeJobType(job.jobType) === 3
          const isDistApplicable = job.explanation.isDistanceApplicable !== false && !job.isRemote
          const isSchedApplicable = job.explanation.isScheduleApplicable !== false && !isProject
          const isSalApplicable = job.explanation.isSalaryApplicable !== false
          const isCatApplicable = job.explanation.isCategoryApplicable !== false
          const isSchedMissing = Boolean(job.explanation.isSeekerScheduleMissing) && !isProject
          const mutedCls = "rounded border border-dashed border-slate-200 bg-slate-50 px-1.5 py-0.5 text-[10px] font-medium text-slate-400"
          const activeCls = "rounded bg-slate-100 px-1.5 py-0.5 text-[10px] font-semibold text-slate-600"
          return (
            <div className="mt-2 flex flex-wrap gap-1" title="Phân tích điểm khớp 4 tiêu chí">
              {isDistApplicable ? (
                <span className={activeCls}>📍 {Math.round((job.explanation.distanceScore ?? 0) * 100)}%</span>
              ) : (
                <span className={mutedCls} title="Không tính khoảng cách vào trọng số điểm tổng">
                  📍 {job.isRemote ? "Online" : "—"}
                </span>
              )}
              {isSalApplicable ? (
                <span className={activeCls}>💰 {Math.round((job.explanation.salaryScore ?? 0) * 100)}%</span>
              ) : (
                <span className={mutedCls} title="Chưa đặt lương kỳ vọng — không tính vào trọng số điểm tổng">
                  💰 Linh hoạt
                </span>
              )}
              {isCatApplicable ? (
                <span className={activeCls}>🏷️ {Math.round((job.explanation.categoryScore ?? 0) * 100)}%</span>
              ) : (
                <span className={mutedCls} title="Chưa chọn ngành ưu tiên — không tính vào trọng số điểm tổng">
                  🏷️ Mọi ngành
                </span>
              )}
              {isSchedApplicable ? (
                <span className={activeCls}>⏰ {Math.round((job.explanation.scheduleScore ?? 0) * 100)}%</span>
              ) : (
                <span
                  className={mutedCls}
                  title={
                    isSchedMissing
                      ? "Chưa thiết lập lịch mong muốn nhận việc — không tính vào trọng số điểm tổng"
                      : "Dự án theo hạn chót — không tính lịch cố định vào trọng số"
                  }
                >
                  ⏰ {isSchedMissing ? "Chưa đặt lịch" : "Linh hoạt"}
                </span>
              )}
            </div>
          )
        })()}

        <div className="mt-auto pt-2">
          <p className="font-display text-lg font-extrabold leading-tight text-brand">{formatJobSalary(job)}</p>

          <p className="mt-2 flex items-center gap-1.5 text-[12.5px] text-ink-soft">
            <svg viewBox="0 0 24 24" className="size-3.5 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <path d="M20 10c0 4.993-5.539 10.193-7.399 11.799a1 1 0 0 1-1.202 0C9.539 20.193 4 14.993 4 10a8 8 0 0 1 16 0" />
              <circle cx="12" cy="10" r="3" />
            </svg>
            <span className="truncate">{formatJobLocation(job.address)}</span>
          </p>

          <div className="mt-1 flex items-center justify-between gap-2">
            <p className="flex min-w-0 items-center gap-1.5 text-[12.5px] text-ink-soft">
              <svg viewBox="0 0 24 24" className="size-3.5 shrink-0" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <rect x="3" y="4" width="18" height="18" rx="2" />
                <path d="M16 2v4M8 2v4M3 10h18" />
              </svg>
              <span className="truncate">
                {normalizeJobType(job.jobType) === 3
                  ? `${job.availableShiftsCount || 1} vị trí dự án`
                  : (shift ?? `${job.availableShiftsCount || 1} ca đang tuyển`)}
              </span>
            </p>
            {canShowRoute && (
              <button
                type="button"
                data-testid={`job-card-route-${job.id}`}
                onClick={showRoute}
                className="ml-auto shrink-0 cursor-pointer rounded-full border border-brand/25 px-2.5 py-1 text-[11.5px] font-bold text-brand transition-colors hover:bg-sky/60"
              >
                Xem đường đi
              </button>
            )}
            <button
              type="button"
              onClick={toggleSave}
              aria-label={isSaved ? "Bỏ lưu tin" : "Lưu tin"}
              title={isSaved ? "Bỏ lưu tin" : "Lưu tin"}
              className={`grid size-8 shrink-0 place-items-center rounded-full transition-colors ${
                isSaved ? "text-[#e5484d]" : "text-ink-soft hover:bg-[#fff0f0] hover:text-[#e5484d]"
              }`}
            >
              <svg
                viewBox="0 0 24 24"
                className="size-[18px]"
                fill={isSaved ? "currentColor" : "none"}
                stroke="currentColor"
                strokeWidth="2"
                strokeLinecap="round"
                strokeLinejoin="round"
                aria-hidden="true"
              >
                <path d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />
              </svg>
            </button>
          </div>
        </div>
      </div>
    </a>
  )
}

export function JobQuickPreviewPopover({
  job,
  detail,
  loading,
  position,
  onMouseEnter,
  onMouseLeave,
}: {
  job: HomeStyleJobItem
  detail: JobDetailDto | null
  loading: boolean
  position: { top: number; left: number; width: number }
  onMouseEnter: () => void
  onMouseLeave: () => void
}) {
  const { saved, removedSavedIds = [], user } = useStore()
  const isSaved = Boolean(
    user && (saved.includes(job.id) || (Boolean(detail?.isSaved ?? job.isSaved) && !removedSavedIds.includes(job.id)))
  )
  const expiredLabel = formatViDateShort(detail?.expiredAtUtc)
  const shifts = detail?.shifts ?? []
  const criteria = detail?.candidateCriteria ?? []

  const toggleSave = () => {
    if (!user) {
      navigate(`/login?next=job/${job.id}`)
      return
    }
    actions.toggleSave(job.id, isSaved)
  }

  return createPortal(
    <div
      role="dialog"
      aria-label={`Xem nhanh ${job.title}`}
      onMouseEnter={onMouseEnter}
      onMouseLeave={onMouseLeave}
      style={{ top: position.top, left: position.left, width: position.width }}
      className="fixed z-50 flex max-h-[470px] flex-col overflow-hidden rounded-2xl border border-[#d6e2f8] bg-white shadow-[0_24px_56px_-12px_rgba(10,26,74,0.3)] transition-opacity duration-150"
    >
      {/* Header */}
      <div className="border-b border-[#edf1f8] px-5 pb-3.5 pt-4">
        <div className="flex items-start gap-3.5">
          <CompanyLogo job={job} />
          <div className="min-w-0 flex-1">
            <h4 className="font-display text-[15.5px] font-bold leading-snug text-navy">{job.title}</h4>
            <p className="mt-0.5 flex items-center gap-1 text-[13px] text-ink-soft">
              <span className="truncate">{detail?.recruiter?.companyName || job.companyName}</span>
              {(detail ? Boolean(detail.recruiter?.isVerified) : Boolean(job.isCompanyVerified)) && (
                <VerifiedCompanyBadge
                  className="size-3.5"
                  label={detail?.recruiter?.verificationBadgeLabel ?? job.verificationBadgeLabel}
                />
              )}
            </p>
            <p className="mt-1.5 font-display text-[16px] font-extrabold text-brand">{formatJobSalary(job)}</p>
          </div>
        </div>

        <div className="mt-3 flex flex-wrap items-center gap-1.5 text-[12px] font-medium">
          <span className="inline-flex items-center gap-1 rounded-md bg-[#f2f6fd] px-2.5 py-1 text-navy">
            <svg viewBox="0 0 24 24" className="size-3.5 text-brand" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <path d="M20 10c0 4.993-5.539 10.193-7.399 11.799a1 1 0 0 1-1.202 0C9.539 20.193 4 14.993 4 10a8 8 0 0 1 16 0" />
              <circle cx="12" cy="10" r="3" />
            </svg>
            {formatJobLocation(detail?.address || job.address)}
          </span>
          {(detail?.categoryName || job.categoryName) && (
            <span className="inline-flex items-center gap-1 rounded-md bg-[#f2f6fd] px-2.5 py-1 text-navy">
              <svg viewBox="0 0 24 24" className="size-3.5 text-brand" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <rect x="2" y="7" width="20" height="14" rx="2" />
                <path d="M16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16" />
              </svg>
              {detail?.categoryName || job.categoryName}
            </span>
          )}
          {job.urgent && (
            <span className="inline-flex items-center gap-0.5 rounded-md bg-[#fff0f0] px-2 py-1 font-bold text-[#e5484d]">
              <svg viewBox="0 0 24 24" className="size-3" fill="currentColor" aria-hidden="true">
                <path d="M4 14a1 1 0 0 1-.78-1.63l9.9-10.2a.5.5 0 0 1 .86.46l-1.92 6.02A1 1 0 0 0 13 10h7a1 1 0 0 1 .78 1.63l-9.9 10.2a.5.5 0 0 1-.86-.46l1.92-6.02A1 1 0 0 0 11 14z" />
              </svg>
              Tuyển gấp
            </span>
          )}
          {expiredLabel && (
            <span className="inline-flex items-center gap-1 rounded-md bg-[#f2f6fd] px-2.5 py-1 text-ink-soft">
              <svg viewBox="0 0 24 24" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <circle cx="12" cy="12" r="10" />
                <path d="M12 6v6l4 2" />
              </svg>
              Hạn: {expiredLabel}
            </span>
          )}
        </div>
      </div>

      {/* Scrollable Body */}
      <div className="flex-1 space-y-3.5 overflow-y-auto px-5 py-3.5 text-[13px] leading-relaxed text-ink">
        {loading && !detail ? (
          <div className="space-y-2.5 py-1">
            <div className="h-3.5 w-36 animate-pulse rounded bg-[#edf1f8]" />
            <div className="h-3 w-full animate-pulse rounded bg-[#f4f7fc]" />
            <div className="h-3 w-5/6 animate-pulse rounded bg-[#f4f7fc]" />
            <div className="h-3 w-4/6 animate-pulse rounded bg-[#f4f7fc]" />
          </div>
        ) : (
          <>
            <div>
              <h5 className="mb-1 flex items-center gap-2 font-display text-[13.5px] font-bold text-navy">
                <span className="h-3.5 w-1 rounded-full bg-brand" aria-hidden="true" />
                Mô tả công việc
              </h5>
              <p className="whitespace-pre-line text-ink-soft">
                {detail?.description?.trim() || "Nhấn Xem chi tiết để xem đầy đủ mô tả công việc và ca làm đang tuyển."}
              </p>
            </div>

            {(detail?.requirements?.trim() || criteria.length > 0) && (
              <div>
                <h5 className="mb-1 flex items-center gap-2 font-display text-[13.5px] font-bold text-navy">
                  <span className="h-3.5 w-1 rounded-full bg-brand" aria-hidden="true" />
                  Yêu cầu ứng viên
                </h5>
                {detail?.requirements?.trim() && (
                  <p className="whitespace-pre-line text-ink-soft">{detail.requirements.trim()}</p>
                )}
                {criteria.length > 0 && (
                  <div className="mt-1.5 flex flex-wrap gap-1.5">
                    {criteria.slice(0, 6).map((c) => (
                      <span key={c.id} className="rounded-md bg-[#f4f7fc] px-2 py-0.5 text-[12px] text-navy">
                        {c.criterionName}: {c.criterionValue}
                      </span>
                    ))}
                  </div>
                )}
              </div>
            )}

            <div>
              <h5 className="mb-1.5 flex items-center gap-2 font-display text-[13.5px] font-bold text-navy">
                <span className="h-3.5 w-1 rounded-full bg-brand" aria-hidden="true" />
                Ca làm &amp; Địa điểm làm việc
              </h5>
              <p className="text-[12.5px] text-ink-soft">{detail?.address || job.address || "Theo thông tin tuyển dụng"}</p>
              {shifts.length > 0 && (
                <div className="mt-2 flex flex-wrap gap-1.5">
                  {shifts.slice(0, 4).map((s) => {
                    const dStr = formatViDateShort(s.workDate)
                    return (
                      <span
                        key={s.id}
                        className="inline-flex items-center gap-1 rounded-lg border border-[#e3ebfb] bg-[#f8faff] px-2.5 py-1 text-[11.5px] font-medium text-navy"
                      >
                        <svg viewBox="0 0 24 24" className="size-3 text-brand" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                          <rect x="3" y="4" width="18" height="18" rx="2" />
                          <path d="M16 2v4M8 2v4M3 10h18" />
                        </svg>
                        {dStr ? `${dStr} · ` : ""}
                        {String(s.startTime).slice(0, 5)}–{String(s.endTime).slice(0, 5)}
                        {s.remainingVacancies > 0 ? ` (còn ${s.remainingVacancies})` : ""}
                      </span>
                    )
                  })}
                </div>
              )}
            </div>
          </>
        )}
      </div>

      {/* Footer CTAs */}
      <div className="flex items-center gap-2.5 border-t border-[#edf1f8] bg-[#f9fbff] px-5 py-3">
        <a
          href={`/job/${job.id}`}
          className="inline-flex flex-1 items-center justify-center rounded-xl bg-brand px-4 py-2 text-[13px] font-bold text-white transition hover:bg-[#1741b8]"
        >
          {detail?.hasApplied ? "Đã ứng tuyển" : "Ứng tuyển ngay"}
        </a>
        <a
          href={`/job/${job.id}`}
          className="inline-flex items-center justify-center rounded-xl border border-brand/35 bg-white px-4 py-2 text-[13px] font-bold text-brand transition hover:bg-[#eef4ff]"
        >
          Xem chi tiết
        </a>
        <button
          type="button"
          onClick={toggleSave}
          aria-label={isSaved ? "Bỏ lưu tin" : "Lưu tin"}
          className={`grid size-9 shrink-0 place-items-center rounded-xl border transition ${
            isSaved
              ? "border-[#ffd5d5] bg-[#fff0f0] text-[#e5484d]"
              : "border-[#e3e9f6] bg-white text-ink-soft hover:border-[#ffd5d5] hover:bg-[#fff0f0] hover:text-[#e5484d]"
          }`}
        >
          <svg
            viewBox="0 0 24 24"
            className="size-[18px]"
            fill={isSaved ? "currentColor" : "none"}
            stroke="currentColor"
            strokeWidth="2"
            strokeLinecap="round"
            strokeLinejoin="round"
            aria-hidden="true"
          >
            <path d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />
          </svg>
        </button>
      </div>
    </div>,
    document.body,
  )
}

export function useJobQuickPreview() {
  const [previewState, setPreviewState] = useState<{
    job: HomeStyleJobItem
    position: { top: number; left: number; width: number }
  } | null>(null)
  const [previewDetail, setPreviewDetail] = useState<JobDetailDto | null>(null)
  const [previewLoading, setPreviewLoading] = useState(false)
  const jobDetailCacheRef = useRef<Map<number, JobDetailDto>>(new Map())
  const openTimerRef = useRef<number | null>(null)
  const closeTimerRef = useRef<number | null>(null)

  const clearPreviewTimers = useCallback(() => {
    if (openTimerRef.current != null) {
      window.clearTimeout(openTimerRef.current)
      openTimerRef.current = null
    }
    if (closeTimerRef.current != null) {
      window.clearTimeout(closeTimerRef.current)
      closeTimerRef.current = null
    }
  }, [])

  const closePreviewImmediately = useCallback(() => {
    clearPreviewTimers()
    setPreviewState(null)
  }, [clearPreviewTimers])

  const scheduleClosePreview = useCallback(() => {
    if (openTimerRef.current != null) {
      window.clearTimeout(openTimerRef.current)
      openTimerRef.current = null
    }
    if (closeTimerRef.current != null) window.clearTimeout(closeTimerRef.current)
    closeTimerRef.current = window.setTimeout(() => {
      setPreviewState(null)
      closeTimerRef.current = null
    }, 260)
  }, [])

  const keepPreviewOpen = useCallback(() => {
    if (closeTimerRef.current != null) {
      window.clearTimeout(closeTimerRef.current)
      closeTimerRef.current = null
    }
  }, [])

  const handleCardHoverStart = useCallback(
    (job: HomeStyleJobItem, rect: DOMRect) => {
      if (typeof window === "undefined" || window.innerWidth < 768) return
      clearPreviewTimers()

      const width = Math.min(430, window.innerWidth - 24)
      const estHeight = 470
      let left = rect.right + 12
      if (left + width > window.innerWidth - 12) {
        const leftSide = rect.left - width - 12
        left = leftSide >= 12 ? leftSide : Math.max(12, window.innerWidth - width - 12)
      }
      const top = Math.max(12, Math.min(rect.top - 10, window.innerHeight - estHeight - 12))

      const applyPreview = () => setPreviewState({ job, position: { top, left, width } })
      if (previewState) {
        applyPreview()
      } else {
        openTimerRef.current = window.setTimeout(() => {
          applyPreview()
          openTimerRef.current = null
        }, 140)
      }
    },
    [clearPreviewTimers, previewState],
  )

  useEffect(() => {
    if (!previewState) return
    const targetId = previewState.job.id
    const cached = jobDetailCacheRef.current.get(targetId)
    if (cached) {
      setPreviewDetail(cached)
      setPreviewLoading(false)
      return
    }
    if (targetId <= 0) {
      setPreviewDetail(null)
      setPreviewLoading(false)
      return
    }
    let alive = true
    setPreviewDetail(null)
    setPreviewLoading(true)
    jobsApi
      .getJobDetail(targetId)
      .then((detail) => {
        if (!alive) return
        jobDetailCacheRef.current.set(targetId, detail)
        setPreviewDetail(detail)
      })
      .catch(() => {
        if (alive) setPreviewDetail(null)
      })
      .finally(() => {
        if (alive) setPreviewLoading(false)
      })
    return () => {
      alive = false
    }
  }, [previewState])

  useEffect(() => {
    if (!previewState) return
    const onScrollOrResize = () => closePreviewImmediately()
    window.addEventListener("scroll", onScrollOrResize, { passive: true })
    window.addEventListener("resize", onScrollOrResize, { passive: true })
    return () => {
      window.removeEventListener("scroll", onScrollOrResize)
      window.removeEventListener("resize", onScrollOrResize)
    }
  }, [previewState, closePreviewImmediately])

  useEffect(() => () => clearPreviewTimers(), [clearPreviewTimers])

  return {
    previewState,
    previewDetail,
    previewLoading,
    closePreviewImmediately,
    scheduleClosePreview,
    keepPreviewOpen,
    handleCardHoverStart,
  }
}
