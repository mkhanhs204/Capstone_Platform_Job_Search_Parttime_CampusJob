import { normalizeJobType, getJobTypeBadge } from "../api/recruiters"
import { navigate } from "../routing"
import { payText, type Job } from "../data"
import type { JobSummaryDto, MatchingJobDto, ScoreExplanationDto } from "../api/jobs"
import type { SavedJobDto } from "../api/savedJobs"
import { formatShiftSalaryVi } from "../api/applications"
import { formatDistanceVi } from "./HomeStyleJobCard"
import { actions, useStore } from "../store"

const logoTint: Record<string, string> = {
  "Phục vụ": "bg-pink text-[#b4235a]",
  "Bán hàng": "bg-butter text-[#8a6a00]",
  "Gia sư": "bg-lilac text-[#5b34c9]",
  "Giao hàng": "bg-mint text-[#12793a]",
  "Sự kiện": "bg-ice text-brand",
  "Văn phòng": "bg-peach text-[#b4531a]",
}

function formatPosted(dateStr: string): string {
  try {
    const d = new Date(dateStr)
    const diffMs = Date.now() - d.getTime()
    const diffHours = Math.floor(diffMs / (1000 * 60 * 60))
    if (diffHours < 1) return "Vừa đăng"
    if (diffHours < 24) return `Đăng ${diffHours} giờ trước`
    const diffDays = Math.floor(diffHours / 24)
    if (diffDays < 7) return `Đăng ${diffDays} ngày trước`
    return d.toLocaleDateString("vi-VN")
  } catch {
    return "Mới đăng"
  }
}

export type JobCardInput =
  | Job
  | (JobSummaryDto & { highlights?: string[]; explanation?: ScoreExplanationDto | null })
  | SavedJobDto
  | MatchingJobDto

export function JobCard({ j }: { j: JobCardInput }) {
  const { saved, removedSavedIds = [], user } = useStore()
  const isMatchingDto = "jobId" in j && "matchScore" in j && !("savedAtUtc" in j)
  const savedDto = "jobId" in j && "savedAtUtc" in j
  const dto = "companyName" in j && !isMatchingDto && !savedDto

  const id = isMatchingDto || savedDto ? Number(j.jobId) : j.id
  const title = j.title
  const company = isMatchingDto || dto || savedDto ? j.companyName : j.company
  const avatar = isMatchingDto || dto || savedDto ? j.companyAvatarUrl : undefined
  const category = isMatchingDto
    ? j.category || "Việc làm"
    : dto
      ? j.categoryName || "Việc làm"
      : savedDto
        ? j.categoryName || "Việc làm"
        : j.cat
  const location = isMatchingDto
    ? j.address || category
    : dto
      ? j.address
      : savedDto
        ? j.address || "Toàn quốc"
        : j.district
          ? `${j.district}`
          : "Toàn quốc"
  const isUrgent = isMatchingDto ? Boolean(j.urgent) : dto ? j.urgent : false

  const rawMatchScore =
    "matchScore" in j && j.matchScore != null ? Number(j.matchScore) : null
  const matchPercent =
    rawMatchScore != null && rawMatchScore > 0
      ? Math.round(rawMatchScore)
      : null

  const distanceKm =
    "distanceKm" in j && j.distanceKm != null && Number(j.distanceKm) > 0
      ? Number(j.distanceKm)
      : null

  const explanation: ScoreExplanationDto | null = isMatchingDto
    ? j.explanation ?? null
    : "explanation" in j && j.explanation
      ? j.explanation
      : null

  const highlights: string[] = isMatchingDto
    ? j.explanation?.highlights ?? []
    : "highlights" in j && Array.isArray(j.highlights)
      ? j.highlights
      : []

  const isSaved = Boolean(
    user && (
      saved.includes(id) ||
      (dto && Boolean(j.isSaved) && !removedSavedIds.includes(id)) ||
      (savedDto && !removedSavedIds.includes(id))
    )
  )
  const initials = company
    ? company
        .split(" ")
        .map((w) => w[0])
        .join("")
        .slice(0, 2)
        .toUpperCase()
    : "CJ"

  const payDisplay =
    (j as any).salaryDisplay
      ? (j as any).salaryDisplay
      : isMatchingDto || dto || savedDto
        ? formatShiftSalaryVi((j as any).salary ?? j.salaryPerHour, (j as any).salaryType, title)
        : payText(j)

  const workType = normalizeJobType("jobType" in j ? j.jobType : undefined)
  const isProject = workType === 3
  const isRecurring = workType === 2

  const shiftBadge = savedDto
    ? null
    : isMatchingDto
      ? j.availableShiftsCount != null
        ? j.availableShiftsCount > 0
          ? isProject
            ? `${j.availableShiftsCount} vị trí còn trống`
            : `${j.availableShiftsCount} ca còn chỗ`
          : null
        : null
      : dto
        ? j.availableShiftsCount > 0
          ? isProject
            ? `${j.availableShiftsCount} vị trí còn trống`
            : `${j.availableShiftsCount} ca còn chỗ`
          : isProject
            ? "Đủ số lượng"
            : "Hết ca"
        : "shiftType" in j
          ? j.shiftType
          : null

  const timeBadge = savedDto
    ? null
    : isMatchingDto
      ? j.nextStartTime && j.nextEndTime
        ? `${String(j.nextStartTime).slice(0, 5)} - ${String(j.nextEndTime).slice(0, 5)}`
        : null
      : dto
        ? j.nextStartTime && j.nextEndTime
          ? `${j.nextStartTime.slice(0, 5)} - ${j.nextEndTime.slice(0, 5)}`
          : "Giờ linh hoạt"
        : "shift" in j
          ? j.shift
          : "Giờ linh hoạt"

  const postedText = savedDto
    ? `Đã lưu ${new Date(j.savedAtUtc).toLocaleDateString("vi-VN")}`
    : dto
      ? formatPosted(j.createdAtUtc)
      : isMatchingDto
        ? category
        : "posted" in j
          ? j.posted
          : ""

  const normalizedSavedStatus = savedDto ? j.jobStatus.toUpperCase() : "OPEN"
  const isExpiredSaved = savedDto && (j.isExpired || normalizedSavedStatus === "EXPIRED")
  const isClosedSaved = savedDto && !isExpiredSaved && normalizedSavedStatus !== "OPEN"
  const isHiddenSaved =
    savedDto && !isExpiredSaved && !isClosedSaved && Boolean(j.isHidden || j.isAvailable === false)
  const closed = isExpiredSaved || isClosedSaved || isHiddenSaved
  const unavailableLabel = isExpiredSaved
    ? "Đã hết hạn"
    : isClosedSaved
      ? "Đã đóng"
      : "Đang tạm ẩn"

  const handleToggleSave = (e: React.MouseEvent) => {
    e.preventDefault()
    e.stopPropagation()
    if (!user) {
      navigate(`/login?next=job/${id}`)
      return
    }
    actions.toggleSave(id, isSaved)
  }

  const cardClassName = `group relative flex h-full flex-col justify-between rounded-[24px] border p-5 transition-all duration-200 ${
    closed
      ? "border-slate-200 bg-slate-50/70 opacity-85"
      : isUrgent
        ? "hover:-translate-y-0.5 border-[#f6c8c6] bg-gradient-to-br from-white via-white to-[#fff6f5] shadow-[0_10px_28px_-18px_rgba(229,50,45,0.16)] hover:border-[#f05248]/60 hover:shadow-[0_18px_36px_-18px_rgba(229,50,45,0.22)]"
        : matchPercent != null && matchPercent >= 80
          ? "hover:-translate-y-0.5 border-emerald-200/90 bg-white shadow-[0_10px_28px_-18px_rgba(15,23,42,0.14)] hover:border-emerald-400 hover:shadow-[0_18px_36px_-18px_rgba(16,185,129,0.2)]"
          : "hover:-translate-y-0.5 border-[#dce5f5] bg-white shadow-[0_10px_28px_-18px_rgba(15,23,42,0.14)] hover:border-brand/40 hover:shadow-[0_18px_36px_-18px_rgba(29,78,216,0.22)]"
  }`

  const cardInner = (
    <>
      <div>
        <div className="flex items-start gap-3.5">
          {avatar ? (
            <img
              src={avatar}
              alt={company}
              className="size-13 shrink-0 rounded-2xl border border-[#e2eaf8] object-cover shadow-2xs"
            />
          ) : (
            <span
              className={`grid size-13 shrink-0 place-items-center rounded-2xl font-display text-base font-bold ${
                logoTint[category] ?? "bg-sky text-brand"
              }`}
            >
              {initials}
            </span>
          )}

          <div className="min-w-0 flex-1">
            {"jobType" in j && (
              <div className="mb-1 flex flex-wrap items-center gap-1.5">
                <span className="inline-flex items-center whitespace-nowrap rounded-md bg-sky/70 px-2 py-0.5 text-[11px] font-semibold text-brand">
                  {getJobTypeBadge(j.jobType)[0]}
                  {"isRemote" in j && j.isRemote ? " · Từ xa" : ""}
                </span>
              </div>
            )}
            <div className="flex items-start justify-between gap-2">
              <h3
                className="line-clamp-2 font-display text-[17px] font-bold leading-snug text-navy transition-colors group-hover:text-brand"
                title={title}
              >
                {title}
              </h3>

              <button
                type="button"
                onClick={handleToggleSave}
                title={isSaved ? "Bỏ lưu tin" : "Lưu tin"}
                aria-label={isSaved ? "Bỏ lưu tin" : "Lưu tin"}
                className={`-mr-1 -mt-0.5 grid size-8 shrink-0 place-items-center rounded-xl transition-colors ${
                  isSaved
                    ? "bg-brand/10 text-brand hover:bg-brand/15"
                    : "text-ink-soft hover:bg-mist/70 hover:text-navy"
                }`}
              >
                <svg
                  viewBox="0 0 24 24"
                  className="size-4.5"
                  fill={isSaved ? "currentColor" : "none"}
                  stroke="currentColor"
                  strokeWidth={1.8}
                >
                  <path
                    strokeLinecap="round"
                    strokeLinejoin="round"
                    d="M6.5 4.75A1.75 1.75 0 0 1 8.25 3h7.5A1.75 1.75 0 0 1 17.5 4.75v15.19a.6.6 0 0 1-.9.52L12 17.75l-4.6 2.71a.6.6 0 0 1-.9-.52V4.75Z"
                  />
                </svg>
              </button>
            </div>

            <p className="mt-0.5 truncate text-[13px] text-ink-soft">
              <span className="font-semibold text-[#334155]">{company}</span>
              <span className="mx-1.5 text-ink-soft/50">·</span>
              <span>{location}</span>
            </p>

            <div className="mt-2.5 flex flex-wrap items-center gap-2">
              <span className="font-display text-[17px] font-extrabold leading-none text-brand">
                {payDisplay}
              </span>

              {closed ? (
                <span className="rounded-full bg-mist px-2.5 py-0.5 text-[11px] font-semibold text-ink-soft">
                  {unavailableLabel}
                </span>
              ) : isUrgent ? (
                <span className="inline-flex items-center gap-1 rounded-full border border-[#ffd0ce] bg-[#fff1f0] px-2.5 py-0.5 text-[11px] font-bold text-[#d92d20]">
                  <svg viewBox="0 0 20 20" className="size-3" fill="currentColor" aria-hidden="true">
                    <path d="M11.3 2.3a.75.75 0 0 1 .7.95L10.6 8h3.65a.75.75 0 0 1 .58 1.22l-6.3 7.7a.75.75 0 0 1-1.3-.68L8.65 11.5H5a.75.75 0 0 1-.58-1.22l6.3-7.7a.75.75 0 0 1 .58-.28Z" />
                  </svg>
                  Tuyển gấp
                </span>
              ) : (
                <span className="inline-flex items-center gap-1 rounded-full border border-emerald-200/80 bg-emerald-50 px-2.5 py-0.5 text-[11px] font-semibold text-emerald-700">
                  <span className="size-1.5 rounded-full bg-emerald-500" />
                  Đang tuyển
                </span>
              )}

              {matchPercent != null && (
                <span
                  className={`inline-flex items-center gap-1 rounded-full border px-2.5 py-0.5 text-[11px] font-bold ${
                    matchPercent >= 80
                      ? "border-emerald-200 bg-emerald-50 text-emerald-700"
                      : matchPercent >= 60
                        ? "border-blue-200 bg-blue-50 text-blue-700"
                        : "border-purple-200 bg-purple-50 text-purple-700"
                  }`}
                >
                  {matchPercent}% phù hợp
                </span>
              )}
            </div>
          </div>
        </div>

        <div className="mt-3.5 flex flex-wrap items-center gap-2 text-xs font-medium">
          {isProject ? (
            <span className="inline-flex items-center rounded-full border border-indigo-200 bg-indigo-50 px-3 py-1 font-semibold text-indigo-700">
              Dự án / Freelance
            </span>
          ) : isRecurring ? (
            <span className="inline-flex items-center rounded-full border border-purple-200 bg-purple-50 px-3 py-1 font-semibold text-purple-700">
              Part-time định kỳ
            </span>
          ) : null}
          {timeBadge && (
            <span className="inline-flex items-center gap-1.5 rounded-full border border-[#e5ecf8] bg-[#f7f9fd] px-3 py-1 text-[#3c4a6e]">
              <svg viewBox="0 0 20 20" className="size-3.5 text-ink-soft/80" fill="none" stroke="currentColor" strokeWidth="1.7" aria-hidden="true">
                <circle cx="10" cy="10" r="7" />
                <path d="M10 6.5V10l2.3 1.5" strokeLinecap="round" strokeLinejoin="round" />
              </svg>
              {timeBadge}
            </span>
          )}
          {shiftBadge && (
            <span className="inline-flex items-center gap-1 rounded-full border border-brand/15 bg-[#eef4ff] px-3 py-1 font-semibold text-brand">
              {shiftBadge}
            </span>
          )}
          {distanceKm != null &&
            !("isRemote" in j && j.isRemote) &&
            (explanation ? explanation.isDistanceApplicable !== false : true) && (
            <span className="inline-flex items-center gap-1 rounded-full border border-[#e5ecf8] bg-[#f7f9fd] px-3 py-1 text-ink-soft">
              Cách {formatDistanceVi(distanceKm)}
            </span>
          )}
        </div>

        {explanation && (() => {
          const isRemoteJob = "isRemote" in j && Boolean(j.isRemote)
          const isDistApplicable = explanation.isDistanceApplicable !== false && !isRemoteJob
          const isSchedApplicable = explanation.isScheduleApplicable !== false && !isProject
          const isSalApplicable = explanation.isSalaryApplicable !== false
          const isCatApplicable = explanation.isCategoryApplicable !== false
          const isSchedMissing = Boolean(explanation.isSeekerScheduleMissing) && !isProject
          const activeCls = "rounded-md bg-slate-100 px-2 py-0.5"
          const mutedCls = "rounded-md border border-dashed border-slate-200 bg-slate-50 px-2 py-0.5 font-medium text-slate-400"
          return (
            <div className="mt-2.5 flex flex-wrap items-center gap-1.5 text-[11px] font-semibold text-slate-600">
              {isDistApplicable ? (
                <span className={activeCls}>📍 Khoảng cách {Math.round((explanation.distanceScore ?? 0) * 100)}%</span>
              ) : (
                <span className={mutedCls} title="Không tính khoảng cách vào trọng số điểm tổng">
                  📍 {isRemoteJob ? "Online" : "Khoảng cách —"}
                </span>
              )}
              {isSalApplicable ? (
                <span className={activeCls}>💰 Lương {Math.round((explanation.salaryScore ?? 0) * 100)}%</span>
              ) : (
                <span className={mutedCls} title="Chưa đặt lương kỳ vọng — không tính vào trọng số điểm tổng">
                  💰 Lương linh hoạt
                </span>
              )}
              {isCatApplicable ? (
                <span className={activeCls}>🏷️ Ngành {Math.round((explanation.categoryScore ?? 0) * 100)}%</span>
              ) : (
                <span className={mutedCls} title="Chưa chọn ngành ưu tiên — không tính vào trọng số điểm tổng">
                  🏷️ Mọi ngành
                </span>
              )}
              {isSchedApplicable ? (
                <span className={activeCls}>⏰ Lịch {Math.round((explanation.scheduleScore ?? 0) * 100)}%</span>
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

        {highlights.length > 0 && (
          <div className="mt-3 flex flex-wrap gap-1.5 border-t border-rule/60 pt-3">
            {highlights.slice(0, 3).map((h, idx) => (
              <span
                key={idx}
                className="inline-flex items-center gap-1 rounded-lg border border-emerald-200/70 bg-emerald-50/90 px-2.5 py-1 text-[11px] font-medium text-emerald-800"
              >
                <span className="text-emerald-600">✓</span> {h}
              </span>
            ))}
          </div>
        )}
      </div>

      <div className="mt-4 flex items-center justify-between border-t border-[#eef3fb] pt-3 text-xs">
        <span className="font-medium text-ink-soft">{postedText}</span>
        {closed ? (
          <span className="font-semibold text-ink-soft">{unavailableLabel}</span>
        ) : (
          <span className="inline-flex items-center gap-1 font-bold text-brand transition-transform group-hover:translate-x-0.5">
            Xem chi tiết <span aria-hidden="true">→</span>
          </span>
        )}
      </div>
    </>
  )

  if (closed) {
    return <div className={cardClassName}>{cardInner}</div>
  }

  return (
    <a href={`/job/${id}`} className={cardClassName}>
      {cardInner}
    </a>
  )
}
