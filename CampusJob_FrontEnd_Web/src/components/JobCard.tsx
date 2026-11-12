import { getJobTypeBadge, normalizeJobType } from "../api/recruiters"
import { payText, type Job } from "../data"
import type { JobSummaryDto, MatchingJobDto } from "../api/jobs"
import type { SavedJobDto } from "../api/savedJobs"
import { formatShiftSalaryVi } from "../api/applications"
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
  | (JobSummaryDto & { highlights?: string[] })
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
      ? Math.round(rawMatchScore > 1 ? rawMatchScore : rawMatchScore * 100)
      : null

  const distanceKm =
    "distanceKm" in j && j.distanceKm != null && Number(j.distanceKm) > 0
      ? Number(j.distanceKm)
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

  const salaryType = "salaryType" in j ? j.salaryType : undefined
  const workType = "jobType" in j ? normalizeJobType(j.jobType) : 1
  const payDisplay =
    isMatchingDto || dto || savedDto
      ? formatShiftSalaryVi(j.salaryPerHour, (j as any).salaryType, title)
      : payText(j)

  const isProject =
    (j as any).jobType === 3 ||
    String((j as any).jobType).toUpperCase().includes("PROJECT") ||
    title.toUpperCase().includes("DỰ ÁN") ||
    title.toUpperCase().includes("FREELANCE")
  const isRecurring =
    (j as any).jobType === 2 ||
    String((j as any).jobType).toUpperCase().includes("RECURRING") ||
    title.toUpperCase().includes("CỐ ĐỊNH") ||
    title.toUpperCase().includes("ĐỊNH KỲ")

  const shiftBadge = savedDto
    ? null
    : isMatchingDto
      ? j.availableShiftsCount != null
        ? j.availableShiftsCount > 0
          ? `${j.availableShiftsCount} ca còn chỗ`
          : null
        : null
      : dto
        ? j.availableShiftsCount > 0
          ? `${j.availableShiftsCount} ca còn chỗ`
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

  const closed =
    savedDto && (j.isExpired || j.jobStatus.toUpperCase() !== "OPEN")

  const handleToggleSave = (e: React.MouseEvent) => {
    e.preventDefault()
    e.stopPropagation()
    if (!user) {
      window.location.hash = `#/login?next=job/${id}`
      return
    }
    actions.toggleSave(id, isSaved)
  }

  return (
    <a
      href={`#/job/${id}`}
      className={`group relative block rounded-3xl border p-5 transition-all duration-200 hover:-translate-y-1 hover:shadow-[0_20px_40px_-20px_rgba(29,78,216,.35)] ${
        isUrgent
          ? "border-red-200/90 bg-gradient-to-br from-white via-white to-red-50/35 hover:border-red-400"
          : matchPercent != null && matchPercent >= 80
            ? "border-emerald-200/90 bg-white hover:border-emerald-400"
            : "border-rule bg-white hover:border-brand/40"
      }`}
    >
      {/* Top strip if Match Score or Urgent */}
      {(matchPercent != null || isUrgent || distanceKm != null) && (
        <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
          <div className="flex flex-wrap items-center gap-1.5">
            {isUrgent && (
              <span className="inline-flex items-center gap-1.5 rounded-full border border-red-200 bg-red-600 px-2.5 py-0.5 text-[11px] font-bold text-white shadow-xs">
                <span className="size-1.5 rounded-full bg-white animate-pulse" />
                Tuyển gấp
              </span>
            )}
            {matchPercent != null && (
              <span
                className={`inline-flex items-center gap-1 rounded-full border px-2.5 py-0.5 text-xs font-bold ${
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
            {distanceKm != null && (
              <span className="inline-flex items-center gap-1 rounded-full bg-mist/70 px-2.5 py-0.5 text-[11px] font-medium text-ink-soft">
                Cách {distanceKm.toFixed(1)} km
              </span>
            )}
          </div>
          {closed && (
            <span className="rounded-full bg-mist px-2 py-0.5 text-[11px] font-semibold text-ink-soft">
              {j.isExpired ? "Đã hết hạn" : "Đã đóng"}
            </span>
          )}
        </div>
      )}

      <div className="flex items-start gap-4">
        {avatar ? (
          <img
            src={avatar}
            alt={company}
            className="size-14 shrink-0 rounded-2xl object-cover border border-rule"
          />
        ) : (
          <span
            className={`grid size-14 shrink-0 place-items-center rounded-2xl font-display text-lg font-bold ${
              logoTint[category] ?? "bg-sky text-brand"
            }`}
          >
            {initials}
          </span>
        )}
        <div className="min-w-0 flex-1">
          {"jobType" in j && <span className="text-xs font-semibold text-brand">{getJobTypeBadge(j.jobType)[0]}{"isRemote" in j && j.isRemote ? " · Từ xa" : ""}</span>}
          <h3
            className="font-display text-lg font-semibold leading-snug pr-2 truncate group-hover:text-brand transition-colors"
            title={title}
          >
            {title}
          </h3>
          <p className="mt-0.5 text-sm text-ink-soft truncate">
            <span className="font-medium text-ink">{company}</span> · {location}
          </p>
        </div>
        <div className="flex flex-col items-end gap-1.5">
          <button
            type="button"
            onClick={handleToggleSave}
            title={isSaved ? "Bỏ lưu tin" : "Lưu tin"}
            aria-label={isSaved ? "Bỏ lưu tin" : "Lưu tin"}
            className={`grid size-8 place-items-center rounded-full transition-colors ${
              isSaved
                ? "bg-brand/10 text-brand hover:bg-brand/20"
                : "text-ink-soft hover:bg-mist hover:text-ink"
            }`}
          >
            <svg
              viewBox="0 0 24 24"
              className="size-4"
              fill={isSaved ? "currentColor" : "none"}
              stroke="currentColor"
              strokeWidth={2}
            >
              <path
                strokeLinecap="round"
                strokeLinejoin="round"
                d="M5 5a2 2 0 012-2h10a2 2 0 012 2v16l-7-3.5L5 21V5z"
              />
            </svg>
          </button>
          {!isUrgent && !closed && (
            <span className="rounded-full bg-mint px-2 py-0.5 text-[11px] font-semibold text-[#12793a]">
              Đang tuyển
            </span>
          )}
        </div>
      </div>

      <div className="mt-4 flex flex-wrap gap-2 text-xs font-semibold">
        <span className="rounded-full bg-lilac/70 px-3 py-1.5 text-[#4c27b8]">
          {payDisplay}
        </span>
        {isProject ? (
          <span className="rounded-full bg-indigo-50 border border-indigo-200 px-3 py-1.5 text-indigo-700">
            Dự án / Freelance
          </span>
        ) : isRecurring ? (
          <span className="rounded-full bg-purple-50 border border-purple-200 px-3 py-1.5 text-purple-700">
            Part-time cố định
          </span>
        ) : null}
        {shiftBadge && (
          <span className="rounded-full bg-sky px-3 py-1.5 text-brand">
            {workType === 3 ? "Dự án đang tuyển" : workType === 2 ? "Nhóm lịch định kỳ" : shiftBadge}
          </span>
        )}
        {timeBadge && (
          <span className="rounded-full bg-mist px-3 py-1.5 text-ink-soft">
            {timeBadge}
          </span>
        )}
      </div>

      {highlights.length > 0 && (
        <div className="mt-3 flex flex-wrap gap-1.5 border-t border-rule/60 pt-3">
          {highlights.slice(0, 3).map((h, idx) => (
            <span
              key={idx}
              className="inline-flex items-center gap-1 rounded-lg bg-emerald-50/90 px-2.5 py-1 text-[11px] font-medium text-emerald-800 border border-emerald-200/70"
            >
              <span className="text-emerald-600">✓</span> {h}
            </span>
          ))}
        </div>
      )}

      <div className="mt-4 flex items-center justify-between text-sm">
        <span className="text-ink-soft">{postedText}</span>
        <span className="font-semibold text-brand transition-transform group-hover:translate-x-1">
          Xem chi tiết →
        </span>
      </div>
    </a>
  )
}
