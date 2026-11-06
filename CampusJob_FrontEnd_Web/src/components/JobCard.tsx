import { payText, type Job } from "../data"
import type { JobSummaryDto } from "../api/jobs"
import type { SavedJobDto } from "../api/savedJobs"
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

export function JobCard({ j }: { j: Job | JobSummaryDto | SavedJobDto }) {
  const { saved, user } = useStore()
  const dto = "companyName" in j
  const savedDto = "jobId" in j

  const id = savedDto ? Number(j.jobId) : j.id
  const title = j.title
  const company = dto ? j.companyName : j.company
  const avatar = dto ? j.companyAvatarUrl : undefined
  const category = dto ? j.categoryName || "Việc làm" : j.cat
  const location = dto ? j.address : `${j.district}, Hà Nội`
  const isUrgent = dto ? j.urgent : false

  const isSaved = saved.includes(id) || (dto && Boolean(j.isSaved))
  const initials = company ? company.split(" ").map((w) => w[0]).join("").slice(0, 2).toUpperCase() : "CJ"

  const payDisplay = dto
    ? j.salaryPerHour
      ? `${Number(j.salaryPerHour).toLocaleString("vi-VN")}đ/giờ`
      : "Lương thỏa thuận"
    : payText(j)

  const shiftBadge = savedDto ? null : dto
    ? j.availableShiftsCount > 0
      ? `${j.availableShiftsCount} ca còn chỗ`
      : "Hết ca"
    : j.shiftType

  const timeBadge = savedDto ? null : dto
    ? j.nextStartTime && j.nextEndTime
      ? `${j.nextStartTime.slice(0, 5)} - ${j.nextEndTime.slice(0, 5)}`
      : "Giờ linh hoạt"
    : j.shift

  const postedText = savedDto ? `Đã lưu ${new Date(j.savedAtUtc).toLocaleDateString("vi-VN")}` : dto ? formatPosted(j.createdAtUtc) : j.posted
  const closed = savedDto && (j.isExpired || j.jobStatus.toUpperCase() !== "OPEN")

  const handleToggleSave = (e: React.MouseEvent) => {
    e.preventDefault()
    e.stopPropagation()
    if (!user) {
      window.location.hash = `#/login?next=job/${id}`
      return
    }
    actions.toggleSave(id)
  }

  return (
    <a
      href={`#/job/${id}`}
      className="group relative block rounded-3xl border border-rule bg-white p-5 transition-all duration-200 hover:-translate-y-1 hover:border-brand/40 hover:shadow-[0_20px_40px_-20px_rgba(29,78,216,.35)]"
    >
      <div className="flex items-start gap-4">
        {avatar ? (
          <img
            src={avatar}
            alt={company}
            className="size-14 shrink-0 rounded-2xl object-cover border border-rule"
          />
        ) : (
          <span className={`grid size-14 shrink-0 place-items-center rounded-2xl font-display text-lg font-bold ${logoTint[category] ?? "bg-sky text-brand"}`}>
            {initials}
          </span>
        )}
        <div className="min-w-0 flex-1">
          <h3 className="font-display text-lg font-semibold leading-snug pr-2 truncate" title={title}>{title}</h3>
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
            <svg viewBox="0 0 24 24" className="size-4" fill={isSaved ? "currentColor" : "none"} stroke="currentColor" strokeWidth={2}>
              <path strokeLinecap="round" strokeLinejoin="round" d="M5 5a2 2 0 012-2h10a2 2 0 012 2v16l-7-3.5L5 21V5z" />
            </svg>
          </button>
          {closed ? (
            <span className="rounded-full bg-mist px-2 py-0.5 text-[11px] font-semibold text-ink-soft">{j.isExpired ? "Đã hết hạn" : "Đã đóng"}</span>
          ) : isUrgent ? (
            <span className="rounded-full bg-red-100 px-2 py-0.5 text-[11px] font-semibold text-red-600">Tuyển gấp</span>
          ) : (
            <span className="rounded-full bg-mint px-2 py-0.5 text-[11px] font-semibold text-[#12793a]">Đang tuyển</span>
          )}
        </div>
      </div>
      <div className="mt-4 flex flex-wrap gap-2 text-xs font-semibold">
        <span className="rounded-full bg-lilac/70 px-3 py-1.5 text-[#4c27b8]">{payDisplay}</span>
        {shiftBadge && <span className="rounded-full bg-sky px-3 py-1.5 text-brand">{shiftBadge}</span>}
        {timeBadge && <span className="rounded-full bg-mist px-3 py-1.5 text-ink-soft">{timeBadge}</span>}
      </div>
      <div className="mt-4 flex items-center justify-between text-sm">
        <span className="text-ink-soft">{postedText}</span>
        <span className="font-semibold text-brand transition-transform group-hover:translate-x-1">Xem chi tiết →</span>
      </div>
    </a>
  )
}
