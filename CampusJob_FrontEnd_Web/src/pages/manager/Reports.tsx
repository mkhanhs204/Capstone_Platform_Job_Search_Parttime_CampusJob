import { useEffect, useMemo, useRef, useState } from "react"
import { ConfirmModal, ManagerShell } from "../../components/manager"
import { Modal, SafeAvatar, avatarTone, initials } from "../../components/seeker"
import {
  apiClient,
  reportsApi,
  normalizeReportStatus,
  normalizeReportTargetType,
  getErrorMessage,
  type ReportItemDto,
  type ReportApplicationDetailDto,
  type ReportReviewDetailDto,
  type BackendReportStatus,
} from "../../api"
import { mactions, actions } from "../../store"
import { onRealtimeNotification } from "../../services/realtimeNotifications"
import { groupManagerReports, type ReportFilter } from "../../utils/managerReports"

function formatReportDateTime(iso?: string | null): string {
  if (!iso) return "—"
  const normalized = /[zZ]|[+-]\d{2}:?\d{2}$/.test(iso) ? iso : `${iso}Z`
  const d = new Date(normalized)
  if (Number.isNaN(d.getTime())) return iso
  const hours = String(d.getHours()).padStart(2, "0")
  const minutes = String(d.getMinutes()).padStart(2, "0")
  const day = String(d.getDate()).padStart(2, "0")
  const month = String(d.getMonth() + 1).padStart(2, "0")
  const year = d.getFullYear()
  return `${hours}:${minutes}, ${day}/${month}/${year}`
}

function stripHtml(input?: string | null): string {
  if (!input) return ""
  let text = input
    .replace(/&lt;/g, "<")
    .replace(/&gt;/g, ">")
    .replace(/&quot;/g, '"')
    .replace(/&#39;/g, "'")
    .replace(/&amp;/g, "&")
    .replace(/&nbsp;/g, " ")
  text = text
    .replace(/<[^>]+>/g, " ")
    .replace(/<[^>]*$/g, " ")
    .replace(/\s+/g, " ")
    .trim()
  return text
}

function getTargetLink(targetType: string, targetId: string): { url: string; label: string } | null {
  const normType = normalizeReportTargetType(targetType)
  if (normType === "JOB") {
    return {
      url: `/job/${targetId}`,
      label: "Mở tin tuyển dụng",
    }
  }
  if (normType === "USER") {
    return {
      url: `/manager/users?q=${encodeURIComponent(targetId)}`,
      label: "Xem tài khoản",
    }
  }
  return null
}

interface PostDetailDto {
  id: number
  content: string
  type: number | string
  isHidden: boolean
  moderationStatus?: string
  moderationReason?: string
  violationEvidence?: string
  createdAtUtc: string
  authorId: string
  authorName: string
  likeCount: number
  commentCount: number
}

function getPostTypeLabel(type: number | string): { label: string; badgeCls: string } {
  const norm = Number(type)
  if (norm === 0 || type === "EXPERIENCE") {
    return { label: "Kinh nghiệm", badgeCls: "bg-blue-50 text-blue-700 border-blue-200/80" }
  }
  if (norm === 1 || type === "TIP") {
    return { label: "Mẹo hữu ích", badgeCls: "bg-emerald-50 text-emerald-700 border-emerald-200/80" }
  }
  if (norm === 2 || type === "WARNING") {
    return { label: "Cảnh báo", badgeCls: "bg-amber-50 text-amber-800 border-amber-200/80" }
  }
  return { label: "Bài viết", badgeCls: "bg-slate-100 text-slate-700 border-slate-200" }
}

function getApplicationStatusLabel(status?: string | null): { label: string; cls: string } {
  const norm = (status || "").replace(/_/g, "").toUpperCase()
  switch (norm) {
    case "PENDING":
      return { label: "Chờ duyệt", cls: "bg-amber-50 text-amber-800 border-amber-200/80" }
    case "OFFERED":
      return { label: "Đã gửi đề nghị", cls: "bg-sky-50 text-sky-700 border-sky-200/80" }
    case "CONFIRMED":
      return { label: "Đã xác nhận", cls: "bg-blue-50 text-blue-700 border-blue-200/80" }
    case "COMPLETED":
      return { label: "Đã hoàn thành", cls: "bg-emerald-50 text-emerald-700 border-emerald-200/80" }
    case "NOSHOW":
      return { label: "Bùng ca (No-Show)", cls: "bg-rose-50 text-rose-700 border-rose-200/80" }
    case "REJECTED":
      return { label: "Bị từ chối", cls: "bg-slate-100 text-slate-700 border-slate-200" }
    case "WITHDRAWN":
      return { label: "Đã rút đơn", cls: "bg-slate-100 text-slate-600 border-slate-200" }
    case "DECLINED":
      return { label: "Từ chối đề nghị", cls: "bg-slate-100 text-slate-600 border-slate-200" }
    case "OFFEREXPIRED":
      return { label: "Hết hạn đề nghị", cls: "bg-slate-100 text-slate-600 border-slate-200" }
    case "CANCELLEDCONFLICT":
      return { label: "Hủy do trùng lịch", cls: "bg-orange-50 text-orange-700 border-orange-200/80" }
    default:
      return { label: status || "Không rõ", cls: "bg-slate-100 text-slate-700 border-slate-200" }
  }
}

function getAccountStatusBadge(status?: string | null): { label: string; cls: string } {
  const norm = (status || "").replace(/_/g, "").toUpperCase()
  switch (norm) {
    case "ACTIVE":
      return { label: "Đang hoạt động", cls: "bg-emerald-50 text-emerald-700 border-emerald-200/80" }
    case "BLOCKED":
      return { label: "Đã bị chặn", cls: "bg-rose-50 text-rose-700 border-rose-200/80" }
    case "SUSPENDED":
      return { label: "Đang tạm khóa", cls: "bg-amber-50 text-amber-800 border-amber-200/80" }
    case "DEACTIVATED":
      return { label: "Đã vô hiệu hóa", cls: "bg-slate-100 text-slate-600 border-slate-200" }
    case "PENDINGVERIFICATION":
      return { label: "Chờ xác minh", cls: "bg-sky-50 text-sky-700 border-sky-200/80" }
    default:
      return { label: status || "Không rõ", cls: "bg-slate-100 text-slate-700 border-slate-200" }
  }
}

const STATUS_STYLE = {
  PENDING: {
    label: "Chờ xử lý",
    icon: "clock",
    iconCls: "bg-amber-100 text-amber-700",
    activeCls: "border-amber-400 bg-[#fffbf0] ring-1 ring-amber-400 text-amber-600",
    badgeCls: "border-amber-200/80 bg-amber-50 text-amber-800",
    dotCls: "bg-amber-500",
  },
  RESOLVED: {
    label: "Đã xử lý",
    icon: "checkCircle",
    iconCls: "bg-emerald-50 text-emerald-600",
    activeCls: "border-emerald-400 bg-emerald-50 ring-1 ring-emerald-400 text-emerald-600",
    badgeCls: "border-emerald-200/80 bg-emerald-50 text-emerald-800",
    dotCls: "bg-emerald-500",
  },
  REJECTED: {
    label: "Đã từ chối",
    icon: "xCircle",
    iconCls: "bg-rose-50 text-rose-600",
    activeCls: "border-rose-400 bg-rose-50 ring-1 ring-rose-400 text-rose-600",
    badgeCls: "border-rose-200/80 bg-rose-50 text-rose-800",
    dotCls: "bg-rose-500",
  },
} as const

type ReportIconName =
  | "flag"
  | "clock"
  | "filter"
  | "sort"
  | "arrowRight"
  | "briefcase"
  | "user"
  | "star"
  | "fileText"
  | "messageSquare"
  | "search"
  | "x"
  | "refresh"
  | "externalLink"
  | "eye"
  | "checkCircle"
  | "xCircle"
  | "heart"
  | "chevronDown"
  | "check"
  | "mail"
  | "phone"
  | "mapPin"
  | "image"

function SvgIcon({ name, className = "size-4" }: { name: ReportIconName; className?: string }) {
  const props = {
    viewBox: "0 0 24 24",
    fill: "none",
    stroke: "currentColor",
    strokeWidth: 1.8,
    strokeLinecap: "round" as const,
    strokeLinejoin: "round" as const,
    className,
    "aria-hidden": true as const,
  }

  switch (name) {
    case "flag":
      return (
        <svg {...props}>
          <path d="M5 21V4c5-4 9 4 15 0v11c-6 4-10-4-15 0" />
        </svg>
      )
    case "clock":
      return (
        <svg {...props}>
          <circle cx="12" cy="12" r="9.5" />
          <path d="M12 7v5l3.5 2" />
        </svg>
      )
    case "filter":
      return (
        <svg {...props}>
          <path d="M3 7h3m4 0h11M3 17h11m4 0h3" />
          <circle cx="8" cy="7" r="2" />
          <circle cx="16" cy="17" r="2" />
        </svg>
      )
    case "sort":
      return <svg {...props}><path d="M7 20V4m-4 4 4-4 4 4m6-4v16m-4-4 4 4 4-4" /></svg>
    case "arrowRight":
      return <svg {...props}><path d="M4 12h16m-6-6 6 6-6 6" /></svg>
    case "briefcase":
      return (
        <svg {...props}>
          <rect x="2" y="7" width="20" height="14" rx="2" />
          <path d="M8 7V5a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2M2 12q10 4 20 0M12 13v2" />
        </svg>
      )
    case "user":
      return (
        <svg {...props}>
          <circle cx="12" cy="7.5" r="4" />
          <path d="M4.5 21a7.5 6 0 0 1 15 0Z" />
        </svg>
      )
    case "star":
      return <svg {...props}><path d="m12 2 3 6.5 7 1-5 5 1.2 7-6.2-3.4-6.2 3.4 1.2-7-5-5 7-1Z" /></svg>
    case "fileText":
      return (
        <svg {...props}>
          <path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z" />
          <path d="M14 2v6h6" />
          <line x1="16" y1="13" x2="8" y2="13" />
          <line x1="16" y1="17" x2="8" y2="17" />
        </svg>
      )
    case "messageSquare":
      return (
        <svg {...props}>
          <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" />
        </svg>
      )
    case "search":
      return (
        <svg {...props}>
          <circle cx="11" cy="11" r="8" />
          <path d="m21 21-4.3-4.3" />
        </svg>
      )
    case "x":
      return (
        <svg {...props}>
          <path d="M18 6 6 18" />
          <path d="m6 6 12 12" />
        </svg>
      )
    case "refresh":
      return (
        <svg {...props}>
          <path d="M21 12a9 9 0 1 1-9-9c2.52 0 4.93 1 6.74 2.74L21 8" />
          <path d="M21 3v5h-5" />
        </svg>
      )
    case "externalLink":
      return (
        <svg {...props}>
          <path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6" />
          <polyline points="15 3 21 3 21 9" />
          <line x1="10" y1="14" x2="21" y2="3" />
        </svg>
      )
    case "eye":
      return (
        <svg {...props}>
          <path d="M2 12s3-7 10-7 10 7 10 7-3 7-10 7-10-7-10-7Z" />
          <circle cx="12" cy="12" r="3" />
        </svg>
      )
    case "checkCircle":
      return (
        <svg {...props}>
          <circle cx="12" cy="12" r="10" />
          <path d="m9 12 2 2 4-4" />
        </svg>
      )
    case "xCircle":
      return (
        <svg {...props}>
          <circle cx="12" cy="12" r="10" />
          <path d="m15 9-6 6" />
          <path d="m9 9 6 6" />
        </svg>
      )
    case "heart":
      return (
        <svg {...props}>
          <path d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />
        </svg>
      )
    case "chevronDown":
      return (
        <svg {...props}>
          <path d="m6 9 6 6 6-6" />
        </svg>
      )
    case "check":
      return (
        <svg {...props}>
          <polyline points="20 6 9 17 4 12" />
        </svg>
      )
    case "mail":
      return (
        <svg {...props}>
          <rect width="20" height="16" x="2" y="4" rx="2" />
          <path d="m22 7-8.97 5.7a1.94 1.94 0 0 1-2.06 0L2 7" />
        </svg>
      )
    case "phone":
      return (
        <svg {...props}>
          <path d="M22 16.92v3a2 2 0 0 1-2.18 2 19.79 19.79 0 0 1-8.63-3.07 19.5 19.5 0 0 1-6-6 19.79 19.79 0 0 1-3.07-8.67A2 2 0 0 1 4.11 2h3a2 2 0 0 1 2 1.72 12.84 12.84 0 0 0 .7 2.81 2 2 0 0 1-.45 2.11L8.09 9.91a16 16 0 0 0 6 6l1.27-1.27a2 2 0 0 1 2.11-.45 12.84 12.84 0 0 0 2.81.7A2 2 0 0 1 22 16.92z" />
        </svg>
      )
    case "mapPin":
      return (
        <svg {...props}>
          <path d="M20 10c0 6-8 12-8 12s-8-6-8-12a8 8 0 0 1 16 0Z" />
          <circle cx="12" cy="10" r="3" />
        </svg>
      )
    case "image":
      return (
        <svg {...props}>
          <rect width="18" height="18" x="3" y="3" rx="2" ry="2" />
          <circle cx="9" cy="9" r="2" />
          <path d="m21 15-3.086-3.086a2 2 0 0 0-2.828 0L6 21" />
        </svg>
      )
  }
}

interface DropdownOption {
  value: string
  label: string
  count?: number
  dotCls?: string
}

function CustomDropdown({
  value,
  onChange,
  options,
  ariaLabel,
  icon,
}: {
  value: string
  onChange: (nextValue: string) => void
  options: DropdownOption[]
  ariaLabel: string
  icon?: ReportIconName
}) {
  const [open, setOpen] = useState(false)
  const containerRef = useRef<HTMLDivElement>(null)

  useEffect(() => {
    if (!open) return
    const handleOutside = (e: MouseEvent) => {
      if (containerRef.current && !containerRef.current.contains(e.target as Node)) {
        setOpen(false)
      }
    }
    const handleKey = (e: KeyboardEvent) => {
      if (e.key === "Escape") setOpen(false)
    }
    document.addEventListener("mousedown", handleOutside)
    document.addEventListener("keydown", handleKey)
    return () => {
      document.removeEventListener("mousedown", handleOutside)
      document.removeEventListener("keydown", handleKey)
    }
  }, [open])

  const selected = options.find((opt) => opt.value === value) || options[0]

  return (
    <div ref={containerRef} className="relative w-full">
      <button
        type="button"
        aria-label={ariaLabel}
        aria-description={selected?.label}
        aria-haspopup="listbox"
        aria-expanded={open}
        onClick={() => setOpen((prev) => !prev)}
        className={`flex h-10 w-full cursor-pointer items-center justify-between gap-1.5 rounded-xl border bg-white px-3 text-left text-[13px] font-medium text-slate-700 transition-colors ${
          open
            ? "border-blue-400 ring-2 ring-blue-100"
            : "border-slate-200 hover:border-slate-300 hover:bg-slate-50"
        }`}
      >
        <span className="flex min-w-0 items-center gap-2">
          {icon && <SvgIcon name={icon} className="hidden size-4 shrink-0 text-slate-500 @min-[21.5rem]:block" />}
          <span className="truncate">{selected?.label}</span>
        </span>
        <SvgIcon
          name="chevronDown"
          className={`size-3.5 shrink-0 text-slate-500 ${open ? "rotate-180" : ""}`}
        />
      </button>

      {open && (
        <div
          role="listbox"
          aria-label={ariaLabel}
          className="absolute inset-x-0 top-full z-50 mt-1.5 rounded-xl border border-slate-200 bg-white p-1.5 shadow-lg"
        >
          {options.map((opt) => {
            const active = opt.value === value
            return (
              <button
                key={opt.value}
                type="button"
                role="option"
                aria-selected={active}
                onClick={() => {
                  onChange(opt.value)
                  setOpen(false)
                }}
                className={`flex w-full cursor-pointer items-center justify-between gap-2 rounded-md px-2 py-2 text-left text-[13px] transition-colors ${
                  active ? "bg-blue-50 font-medium text-blue-700" : "text-slate-700 hover:bg-slate-50"
                }`}
              >
                <span className="flex min-w-0 items-center gap-2">
                  {opt.dotCls && (
                    <span aria-hidden="true" className={`size-2 shrink-0 rounded-full ${opt.dotCls}`} />
                  )}
                  <span>{opt.label}</span>
                </span>
                {opt.count !== undefined ? (
                  <span className="shrink-0 text-xs tabular-nums text-slate-500">{opt.count}</span>
                ) : active ? (
                  <SvgIcon name="check" className="size-3.5 shrink-0" />
                ) : null}
              </button>
            )
          })}
        </div>
      )}
    </div>
  )
}

const USER_TARGET_STYLE = {
  label: "Người dùng",
  icon: "user",
  badgeCls: "bg-blue-50 text-blue-700",
  dotCls: "bg-indigo-500",
} as const

const TARGET_TYPE_STYLE = {
  APPLICATION: USER_TARGET_STYLE,
  USER: USER_TARGET_STYLE,
  JOB: { label: "Tin tuyển dụng", icon: "briefcase", badgeCls: "bg-sky-50 text-sky-800", dotCls: "bg-sky-500" },
  POST: { label: "Bài viết", icon: "fileText", badgeCls: "bg-violet-50 text-violet-700", dotCls: "bg-violet-500" },
  COMMENT: { label: "Bình luận", icon: "messageSquare", badgeCls: "bg-teal-50 text-teal-700", dotCls: "bg-teal-500" },
  REVIEW: { label: "Đánh giá", icon: "star", badgeCls: "bg-fuchsia-50 text-fuchsia-700", dotCls: "bg-fuchsia-500" },
} as const

const TARGET_FILTER_TYPES = ["JOB", "POST", "COMMENT", "USER", "REVIEW"] as const
const TARGET_BADGE_CLASS = "inline-flex items-center gap-1 rounded-md px-1.5 py-0.5 text-[11px] leading-4 font-semibold"
const REPORT_COLUMNS =
  "@min-[46rem]:grid-cols-[minmax(0,1.15fr)_minmax(0,1fr)_minmax(7.5rem,.72fr)_6.75rem_5.75rem] @min-[46rem]:gap-x-4 @min-[58rem]:gap-x-6"

function getAvailableActions(targetType: string): string[] {
  switch (targetType) {
    case "USER":
      return ["Chặn tài khoản người dùng", "Cảnh cáo đối tượng"]
    case "JOB":
      return ["Gỡ/ẩn tin tuyển dụng", "Cảnh cáo nhà tuyển dụng"]
    case "POST":
      return ["Gỡ/ẩn bài viết vi phạm", "Cảnh cáo tác giả bài viết"]
    case "COMMENT":
      return ["Xóa/ẩn bình luận vi phạm", "Cảnh cáo người bình luận"]
    case "REVIEW":
      return ["Gỡ/ẩn đánh giá vi phạm"]
    case "APPLICATION":
      return ["Chặn tài khoản ứng viên", "Cảnh cáo ứng viên"]
    default:
      return ["Gỡ/ẩn nội dung", "Cảnh cáo đối tượng", "Chặn tài khoản"]
  }
}

interface StoredReportResolution {
  accept: boolean
  action: string
  reason: string
  resolvedAtUtc: string
}

const REPORT_RESOLUTION_STORAGE_KEY = "cjs_report_resolutions_v1"

const SEED_RESOLUTION_MAP: Record<
  number,
  { action: string; reason: string; resolvedAtUtc?: string }
> = {
  204: {
    action: "Chặn tài khoản người dùng",
    reason: "Vi phạm điều khoản cộng đồng nghiêm trọng, có hành vi quấy rối tin nhắn ứng viên.",
    resolvedAtUtc: "2026-11-09T08:17:46Z",
  },
  202: {
    action: "Cảnh cáo nhà tuyển dụng",
    reason: "Đã xác minh phản ánh và nhắc nhở nhà tuyển dụng thanh toán lương đúng cam kết cho sinh viên.",
    resolvedAtUtc: "2026-11-12T15:05:52Z",
  },
  201: {
    action: "Gỡ/ẩn bài viết vi phạm",
    reason: "Nội dung spam lừa đảo sinh viên (yêu cầu nạp tiền cọc trái quy định).",
    resolvedAtUtc: "2026-11-10T20:17:46Z",
  },
  19: {
    action: "Xóa/ẩn bình luận vi phạm",
    reason: "Ngôn từ bình luận thiếu chuẩn mực, vi phạm quy tắc ứng xử cộng đồng.",
    resolvedAtUtc: "2026-11-09T11:54:23Z",
  },
  17: {
    action: "Gỡ/ẩn bài viết vi phạm",
    reason: "Bài viết thông tin sai sự thật, gây hoang mang trong cộng đồng sinh viên.",
    resolvedAtUtc: "2026-11-09T11:15:24Z",
  },
  16: {
    action: "Gỡ/ẩn bài viết vi phạm",
    reason: "Nội dung bài viết gây rối, vi phạm tiêu chuẩn cộng đồng.",
    resolvedAtUtc: "2026-11-09T09:43:40Z",
  },
  2: {
    action: "Gỡ/ẩn bài viết vi phạm",
    reason: "Ẩn bài viết chứa quảng cáo cờ bạc tài xỉu trái phép.",
    resolvedAtUtc: "2026-11-09T10:28:29Z",
  },
}

function readStoredResolutions(): Record<number, StoredReportResolution> {
  try {
    const raw = localStorage.getItem(REPORT_RESOLUTION_STORAGE_KEY)
    if (!raw) return {}
    return JSON.parse(raw) as Record<number, StoredReportResolution>
  } catch {
    return {}
  }
}

function saveLocalReportResolution(reportId: number, data: StoredReportResolution) {
  try {
    const current = readStoredResolutions()
    current[reportId] = data
    localStorage.setItem(REPORT_RESOLUTION_STORAGE_KEY, JSON.stringify(current))
  } catch {
    // Ignore storage quota errors
  }
}

function getReportResolutionDetails(
  report: ReportItemDto,
  postDetail?: PostDetailDto | null,
): {
  isRejected: boolean
  decisionLabel: string
  actionLabel: string
  reasonNote: string
  resolvedAtUtc: string | null
} {
  const normStatus = normalizeReportStatus(report.status)
  const isRejected = normStatus === "REJECTED"
  const normTarget = normalizeReportTargetType(report.targetType)
  const stored = readStoredResolutions()[report.id]
  const seed = SEED_RESOLUTION_MAP[report.id]

  const decisionLabel = isRejected
    ? "Từ chối báo cáo (Không vi phạm)"
    : "Chấp nhận báo cáo (Vi phạm xác thực)"

  let actionLabel = stored?.action || report.resolutionAction || seed?.action || ""

  if (!actionLabel) {
    if (isRejected) {
      actionLabel = "Không áp dụng chế tài (Giữ nguyên đối tượng)"
    } else if (normTarget === "USER") {
      const titleLower = (report.targetTitle || "").toLowerCase()
      actionLabel =
        titleLower.includes("khóa") || titleLower.includes("chặn")
          ? "Chặn tài khoản người dùng"
          : "Cảnh cáo đối tượng"
    } else if (normTarget === "JOB") {
      actionLabel = "Gỡ/ẩn tin tuyển dụng"
    } else if (normTarget === "POST") {
      actionLabel =
        postDetail && !postDetail.isHidden ? "Cảnh cáo tác giả bài viết" : "Gỡ/ẩn bài viết vi phạm"
    } else if (normTarget === "COMMENT") {
      actionLabel = "Xóa/ẩn bình luận vi phạm"
    } else if (normTarget === "REVIEW") {
      actionLabel = "Gỡ/ẩn đánh giá vi phạm"
    } else if (normTarget === "APPLICATION") {
      actionLabel = "Chặn tài khoản ứng viên"
    } else {
      actionLabel = "Gỡ/ẩn nội dung vi phạm"
    }
  }

  const reasonNote =
    stored?.reason ||
    report.resolutionNote ||
    seed?.reason ||
    (normTarget === "POST" && postDetail?.moderationReason ? postDetail.moderationReason : "") ||
    (isRejected
      ? "Qua kiểm tra thực tế, đối tượng bị phản ánh không vi phạm quy chế hoạt động và tiêu chuẩn cộng đồng của CampusJob."
      : "Đã xác minh thông tin phản ánh là có cơ sở và áp dụng biện pháp chế tài theo quy định của nền tảng.")

  const resolvedAtUtc =
    stored?.resolvedAtUtc || report.resolvedAtUtc || seed?.resolvedAtUtc || null

  return {
    isRejected,
    decisionLabel,
    actionLabel,
    reasonNote,
    resolvedAtUtc,
  }
}

function StatusBadge({ status }: { status?: BackendReportStatus | string | null }) {
  const cfg = STATUS_STYLE[normalizeReportStatus(status ?? "PENDING")]
  return (
    <span className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-1 text-xs leading-4 font-medium whitespace-nowrap ${cfg.badgeCls}`}>
      <span aria-hidden="true" className={`size-1.5 rounded-full ${cfg.dotCls}`} />
      {cfg.label}
    </span>
  )
}

export default function Reports() {
  const [groups, setGroups] = useState(() => groupManagerReports([]))
  const reports = groups.ALL
  const loadVersion = useRef(0)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState("")
  const [statusFilter, setStatusFilter] = useState<ReportFilter>("PENDING")
  const statusReports = groups[statusFilter]
  const [sortOrder, setSortOrder] = useState("oldest")
  const [targetFilter, setTargetFilter] = useState<string>("")
  const [q, setQ] = useState("")

  const [selectedId, setSelectedId] = useState<number | null>(null)
  const [accept, setAccept] = useState(true)
  const [action, setAction] = useState("")
  const [reason, setReason] = useState("")
  const [actionErr, setActionErr] = useState("")
  const [submitting, setSubmitting] = useState(false)
  const [toast, setToast] = useState<{
    type: "success" | "reject"
    title: string
    detail?: string
  } | null>(null)

  const [postDetail, setPostDetail] = useState<PostDetailDto | null>(null)
  const [loadingPost, setLoadingPost] = useState(false)
  const [applicationDetail, setApplicationDetail] = useState<ReportApplicationDetailDto | null>(
    null,
  )
  const [loadingApplication, setLoadingApplication] = useState(false)
  const [reviewDetail, setReviewDetail] = useState<ReportReviewDetailDto | null>(null)
  const [loadingReview, setLoadingReview] = useState(false)
  const [previewEvidenceUrl, setPreviewEvidenceUrl] = useState<string | null>(null)
  const [confirmSubmitOpen, setConfirmSubmitOpen] = useState(false)

  useEffect(() => {
    if (!toast) return
    const timer = setTimeout(() => setToast(null), 4000)
    return () => clearTimeout(timer)
  }, [toast])

  const loadData = async () => {
    const version = ++loadVersion.current
    setLoading(true)
    setError("")
    try {
      const allItems: ReportItemDto[] = []
      const seenCursors = new Set<number>()
      let afterId: number | undefined = undefined
      for (let page = 0; page < 5; page++) {
        const res = await reportsApi.getReports({ limit: 50, afterId })
        if (version !== loadVersion.current) return
        allItems.push(...(res.items || []))
        if (!res.hasMore || !res.nextAfterId || seenCursors.has(res.nextAfterId)) break
        seenCursors.add(res.nextAfterId)
        afterId = res.nextAfterId
      }
      setGroups(groupManagerReports(allItems))
      mactions.fetchReports()
    } catch (err) {
      if (version !== loadVersion.current) return
      setError(getErrorMessage(err) || "Không thể tải dữ liệu báo cáo từ máy chủ.")
    } finally {
      if (version === loadVersion.current) setLoading(false)
    }
  }

  useEffect(() => {
    loadData()
    const unsub = onRealtimeNotification(() => {
      loadData()
      actions.fetchNotifications()
    })
    const timer = setInterval(() => {
      loadData()
      actions.fetchNotifications()
    }, 15000)
    return () => {
      loadVersion.current++
      unsub()
      clearInterval(timer)
    }
  }, [])

  const targetCounts = useMemo(() => {
    const counts: Record<string, number> = { ALL: statusReports.length }
    for (const r of statusReports) {
      const t = normalizeReportTargetType(r.targetType)
      const bucket = t === "APPLICATION" ? "USER" : t
      counts[bucket] = (counts[bucket] || 0) + 1
    }
    return counts
  }, [statusReports])

  const list = useMemo(() => {
    const filtered = statusReports.filter((r) => {
      if (targetFilter) {
        const normType = normalizeReportTargetType(r.targetType)
        const filterBucket = normType === "APPLICATION" ? "USER" : normType
        if (filterBucket !== targetFilter) return false
      }
      if (!q.trim()) return true
      const kw = q.trim().toLowerCase()
      const idStr = `#${r.id}`
      const title = (r.targetTitle || "").toLowerCase()
      const resn = (r.reason || "").toLowerCase()
      const rep = (r.reporterName || r.reporterEmail || r.reporterId || "").toLowerCase()
      return idStr.includes(kw) || title.includes(kw) || resn.includes(kw) || rep.includes(kw)
    })

    return filtered.sort((a, b) => {
      const aPending = normalizeReportStatus(a.status) === "PENDING"
      const bPending = normalizeReportStatus(b.status) === "PENDING"
      if (statusFilter === "ALL" && aPending !== bPending) {
        return aPending ? -1 : 1
      }
      const timeA = a.createdAtUtc ? new Date(a.createdAtUtc).getTime() : 0
      const timeB = b.createdAtUtc ? new Date(b.createdAtUtc).getTime() : 0
      const order = timeA - timeB || a.id - b.id
      return sortOrder === "newest" ? -order : order
    })
  }, [statusReports, statusFilter, targetFilter, q, sortOrder])

  const cur = useMemo(() => reports.find((r) => r.id === selectedId) || null, [reports, selectedId])

  const curTargetType = useMemo(() => {
    if (!cur) return "POST"
    return normalizeReportTargetType(cur.targetType)
  }, [cur])

  const curLink = useMemo(() => {
    if (!cur) return null
    return getTargetLink(cur.targetType as string, cur.targetId)
  }, [cur])

  const curActions = useMemo(() => getAvailableActions(curTargetType), [curTargetType])

  useEffect(() => {
    if (curActions.length > 0 && !curActions.includes(action)) {
      setAction(curActions[0])
    }
  }, [curActions, action])

  // Nạp chi tiết bài viết khi mở modal báo cáo POST
  useEffect(() => {
    if (cur && normalizeReportTargetType(cur.targetType) === "POST" && cur.targetId) {
      setLoadingPost(true)
      setPostDetail(null)
      apiClient
        .get<PostDetailDto>(`/community/posts/${cur.targetId}`)
        .then((res) => setPostDetail(res.data))
        .catch(() => setPostDetail(null))
        .finally(() => setLoadingPost(false))
    } else {
      setPostDetail(null)
      setLoadingPost(false)
    }
  }, [cur?.id, cur?.targetType, cur?.targetId])

  // Nạp chi tiết đơn ứng tuyển hoặc đánh giá khi mở modal báo cáo APPLICATION / REVIEW
  useEffect(() => {
    const normTarget = cur ? normalizeReportTargetType(cur.targetType) : null
    if (cur && normTarget === "APPLICATION") {
      setLoadingApplication(true)
      setApplicationDetail(null)
      setReviewDetail(null)
      setLoadingReview(false)
      reportsApi
        .getReportById(cur.id)
        .then((res) => setApplicationDetail(res.applicationDetail ?? null))
        .catch(() => setApplicationDetail(null))
        .finally(() => setLoadingApplication(false))
    } else if (cur && normTarget === "REVIEW") {
      setLoadingReview(true)
      setReviewDetail(null)
      setApplicationDetail(null)
      setLoadingApplication(false)
      reportsApi
        .getReportById(cur.id)
        .then((res) => setReviewDetail(res.reviewDetail ?? null))
        .catch(() => setReviewDetail(null))
        .finally(() => setLoadingReview(false))
    } else {
      setApplicationDetail(null)
      setLoadingApplication(false)
      setReviewDetail(null)
      setLoadingReview(false)
    }
  }, [cur?.id, cur?.targetType])

  const openDetail = (report: ReportItemDto) => {
    setSelectedId(report.id)
    setAccept(true)
    setReason("")
    setActionErr("")
    const available = getAvailableActions(normalizeReportTargetType(report.targetType))
    setAction(available[0] || "Cảnh cáo đối tượng")
  }

  const closeDetail = () => {
    setSelectedId(null)
    setReason("")
    setActionErr("")
    setAccept(true)
    setPostDetail(null)
    setApplicationDetail(null)
    setPreviewEvidenceUrl(null)
    setConfirmSubmitOpen(false)
  }

  const requestSubmitConfirm = () => {
    if (!cur) return
    if (!reason.trim()) {
      setActionErr("Vui lòng nhập kết luận hoặc căn cứ xử lý.")
      return
    }
    setActionErr("")
    setConfirmSubmitOpen(true)
  }

  const submit = async () => {
    if (!cur) return
    if (!reason.trim()) {
      setActionErr("Vui lòng nhập kết luận hoặc căn cứ xử lý.")
      return
    }

    setSubmitting(true)
    setActionErr("")

    try {
      const trimmedReason = reason.trim()
      if (!accept) {
        await reportsApi.updateReportStatus(cur.id, 3, {
          reason: trimmedReason,
        })
        setToast({
          type: "reject",
          title: `Đã từ chối báo cáo #${cur.id}`,
          detail: trimmedReason,
        })
      } else {
        const isHide = action.includes("Gỡ") || action.includes("ẩn") || action.includes("Xóa")
        const isBlock = action.includes("Chặn")

        if (isBlock) {
          await reportsApi.createModerationAction(cur.id, {
            action: 4,
            reason: trimmedReason,
          })
        } else if (isHide) {
          await reportsApi.createModerationAction(cur.id, {
            action: 2,
            reason: trimmedReason,
          })
        }

        await reportsApi.updateReportStatus(cur.id, 4, {
          reason: trimmedReason,
          action,
        })
        setToast({
          type: "success",
          title: `Đã xử lý báo cáo #${cur.id}`,
          detail: `${action} · ${trimmedReason}`,
        })
      }

      saveLocalReportResolution(cur.id, {
        accept,
        action: accept ? action : "Không áp dụng chế tài (Giữ nguyên đối tượng)",
        reason: trimmedReason,
        resolvedAtUtc: new Date().toISOString(),
      })
      mactions.handleReport(cur.id, accept, action, trimmedReason)
      actions.fetchNotifications()
      closeDetail()
      await loadData()
    } catch (err) {
      setActionErr(getErrorMessage(err) || "Có lỗi xảy ra khi xử lý báo cáo. Vui lòng thử lại.")
    } finally {
      setSubmitting(false)
    }
  }

  const statusFilters = [
    {
      value: "ALL", label: "Tất cả báo cáo", icon: "fileText",
      iconCls: "bg-blue-50 text-brand",
      activeCls: "border-blue-500 bg-blue-50 ring-1 ring-blue-500 text-brand",
    },
    { value: "PENDING", ...STATUS_STYLE.PENDING },
    { value: "RESOLVED", ...STATUS_STYLE.RESOLVED },
    { value: "REJECTED", ...STATUS_STYLE.REJECTED },
  ] as const
  const hasSearchOrTargetFilter = Boolean(targetFilter || q)
  const clearFilters = () => {
    setTargetFilter("")
    setQ("")
  }

  const curStatusNorm = cur ? normalizeReportStatus(cur.status) : "PENDING"
  const curIsPending = curStatusNorm === "PENDING"
  const curTypeStyle = curTargetType ? TARGET_TYPE_STYLE[curTargetType] : null
  const curTypeLabel = curTypeStyle?.label ?? ""
  const curReporterDisplay = cur
    ? cur.reporterName || (cur.reporterEmail ? cur.reporterEmail.split("@")[0] : cur.reporterId)
    : ""
  const curResInfo = cur && !curIsPending ? getReportResolutionDetails(cur, postDetail) : null

  return (
    <ManagerShell active="reports" bgClass="bg-[#f4f7ff]" compactHeader>
      {/* Thông báo nổi kết quả xử lý */}
      {toast && (
        <div role="status" className="fixed inset-x-4 top-4 z-[100] max-w-sm sm:right-5 sm:left-auto">
          <div
            className={`flex items-start gap-3 rounded-2xl border bg-white p-4 shadow-xl ${
              toast.type === "reject" ? "border-rose-200" : "border-emerald-200"
            }`}
          >
            <span
              className={`mt-0.5 flex size-7 shrink-0 items-center justify-center rounded-full text-white ${
                toast.type === "reject" ? "bg-rose-500" : "bg-emerald-600"
              }`}
            >
              <SvgIcon name={toast.type === "reject" ? "x" : "check"} className="size-4" />
            </span>
            <div className="min-w-0 flex-1">
              <p className="text-sm font-bold text-slate-900">{toast.title}</p>
              {toast.detail && (
                <p className="mt-0.5 text-xs text-slate-600 line-clamp-2">{toast.detail}</p>
              )}
            </div>
            <button
              type="button"
              onClick={() => setToast(null)}
              className="rounded-lg p-1 text-slate-400 hover:bg-slate-100 hover:text-slate-700 cursor-pointer"
              aria-label="Đóng thông báo"
            >
              <SvgIcon name="x" className="size-4" />
            </button>
          </div>
        </div>
      )}

      <div className="@container space-y-4 pb-4 sm:space-y-5">
        <header className="flex items-center justify-between gap-2 pt-1">
          <div className="flex min-w-0 items-center gap-3">
            <span className="hidden size-10 shrink-0 place-items-center rounded-xl bg-brand text-white shadow-[0_4px_10px_-4px_#1d4ed880] @sm:grid">
              <SvgIcon name="flag" className="size-5" />
            </span>
            <h1 className="font-display text-xl leading-tight font-bold tracking-tight text-navy sm:text-[27px]">
              Báo cáo vi phạm
            </h1>
          </div>
          <button
            type="button"
            onClick={() => void loadData()}
            disabled={loading}
            aria-label="Làm mới danh sách báo cáo"
            className="inline-flex h-10 shrink-0 cursor-pointer items-center justify-center gap-2 rounded-xl border border-rule bg-white px-3 text-[13px] font-semibold text-brand shadow-2xs transition-colors hover:border-blue-300 hover:bg-blue-50 disabled:cursor-wait disabled:opacity-60 sm:px-4"
          >
            <SvgIcon name="refresh" className={`size-4 ${loading ? "motion-safe:animate-spin" : ""}`} />
            <span className="hidden min-[355px]:inline">Làm mới</span>
          </button>
        </header>

        <div
          role="group"
          aria-label="Lọc theo trạng thái báo cáo"
          className="grid grid-cols-2 gap-2.5 @min-[42rem]:grid-cols-4 @min-[54rem]:gap-4"
        >
          {statusFilters.map((filter) => {
            const active = statusFilter === filter.value
            return (
              <button
                key={filter.value}
                type="button"
                aria-pressed={active}
                aria-controls="manager-report-results"
                onClick={() => setStatusFilter(filter.value)}
                className={`relative flex min-w-0 cursor-pointer items-center gap-2 rounded-2xl border p-3 text-left shadow-2xs transition-colors @min-[54rem]:gap-3.5 @min-[54rem]:px-5 @min-[54rem]:py-4 ${
                  active ? filter.activeCls : "border-rule bg-white hover:border-blue-300 hover:bg-blue-50/40"
                }`}
              >
                <span className={`hidden size-8 shrink-0 place-items-center rounded-xl @min-[18rem]:grid @min-[54rem]:size-11 ${filter.iconCls}`}>
                  <SvgIcon name={filter.icon} className="size-[18px] @min-[54rem]:size-[22px]" />
                </span>
                <span className="flex flex-col gap-1">
                  <span className="text-xs leading-4 font-medium text-ink-soft @min-[54rem]:text-[13px]">
                    {filter.value === "ALL" ? <>Tất cả<span className="hidden @min-[20.5rem]:inline"> báo cáo</span></> : filter.label}
                  </span>
                  <span className="font-display text-[22px] leading-none font-bold tabular-nums text-navy @min-[54rem]:text-[26px]">
                    {(loading || error) && reports.length === 0 ? "—" : groups[filter.value].length}
                  </span>
                </span>
                {active && (
                  <span aria-hidden="true" className="absolute right-2 bottom-2 grid size-4 place-items-center rounded-full bg-current @min-[54rem]:top-3 @min-[54rem]:right-3 @min-[54rem]:size-[18px]">
                    <SvgIcon name="check" className="size-3 stroke-[3] text-white" />
                  </span>
                )}
              </button>
            )
          })}
        </div>

        <section aria-label="Danh sách báo cáo" className="rounded-2xl border border-rule bg-white shadow-[0_3px_12px_-6px_#1e3a8a26]">
          <div className="grid gap-2.5 p-3 @min-[18.75rem]:grid-cols-[minmax(0,1fr)_6.75rem] @min-[21.5rem]:grid-cols-[minmax(0,1fr)_8rem] @min-[42rem]:grid-cols-[minmax(0,1fr)_12rem_8.75rem] @min-[42rem]:px-5 @min-[42rem]:py-3.5">
            <div className="relative col-span-full min-w-0 @min-[42rem]:col-span-1 @min-[42rem]:max-w-md">
              <SvgIcon name="search" className="pointer-events-none absolute top-1/2 left-3.5 size-[17px] -translate-y-1/2 text-slate-500" />
              <input
                type="text"
                aria-label="Tìm kiếm báo cáo"
                title="Tìm theo mã, tiêu đề, lý do hoặc người gửi"
                placeholder="Tìm theo mã, nội dung, người gửi…"
                value={q}
                onChange={(e) => setQ(e.target.value)}
                className="h-10 w-full rounded-xl border border-slate-200 bg-slate-50/80 pr-8 pl-10 text-[13px] text-slate-900 transition-colors placeholder:text-slate-500 focus:border-blue-400 focus:bg-white focus:ring-2 focus:ring-blue-100 focus:outline-none"
              />
              {q && (
                <button
                  type="button"
                  onClick={() => setQ("")}
                  className="absolute inset-y-0 right-0 grid w-9 cursor-pointer place-items-center rounded-r-xl text-slate-500 hover:text-brand"
                  aria-label="Xóa tìm kiếm"
                >
                  <SvgIcon name="x" className="size-4" />
                </button>
              )}
            </div>
            <CustomDropdown
              value={targetFilter}
              onChange={setTargetFilter}
              ariaLabel="Lọc theo loại đối tượng"
              icon="filter"
              options={[
                { value: "", label: "Tất cả đối tượng", count: targetCounts.ALL, dotCls: "bg-blue-600" },
                ...TARGET_FILTER_TYPES.map((type) => ({
                  value: type,
                  label: TARGET_TYPE_STYLE[type].label,
                  count: targetCounts[type] ?? 0,
                  dotCls: TARGET_TYPE_STYLE[type].dotCls,
                })),
              ]}
            />
            <CustomDropdown
              value={sortOrder}
              onChange={setSortOrder}
              ariaLabel="Sắp xếp theo thời gian gửi"
              icon="sort"
              options={[
                { value: "oldest", label: "Cũ nhất" },
                { value: "newest", label: "Mới nhất" },
              ]}
            />
          </div>

          {hasSearchOrTargetFilter && (
            <div className="flex min-h-8 items-center justify-end gap-3 border-t border-slate-100 px-3 sm:px-4">
              {!error && (!loading || reports.length > 0) && (
                <span role="status" className="text-xs tabular-nums text-slate-500">
                  {list.length} kết quả
                </span>
              )}
              <button
                type="button"
                onClick={clearFilters}
                className="min-h-8 cursor-pointer rounded-md text-xs font-medium text-brand underline-offset-2 hover:underline"
              >
                Đặt lại
              </button>
            </div>
          )}

          <div id="manager-report-results" aria-busy={loading} className="border-t border-blue-100">
            {loading && reports.length === 0 ? (
              <div role="status" className="grid min-h-48 place-content-center justify-items-center gap-3 p-6 text-center">
                <span className="size-7 rounded-full border-2 border-blue-600 border-t-transparent motion-safe:animate-spin" aria-hidden="true" />
                <p className="text-sm font-medium text-slate-600">Đang tải danh sách báo cáo…</p>
              </div>
            ) : error ? (
              <div className="grid min-h-40 place-content-center justify-items-center gap-2 p-6 text-center">
                <p role="alert" className="text-sm font-semibold text-rose-700">{error}</p>
                <button
                  type="button"
                  onClick={() => void loadData()}
                  className="min-h-9 cursor-pointer rounded-md px-2 text-sm font-medium text-brand hover:underline"
                >
                  Thử tải lại
                </button>
              </div>
            ) : list.length === 0 ? (
              <div className="grid min-h-48 place-content-center justify-items-center gap-2 p-6 text-center">
                <span className="grid size-10 place-items-center rounded-xl bg-slate-100 text-slate-500">
                  <SvgIcon name={hasSearchOrTargetFilter ? "search" : "fileText"} className="size-5" />
                </span>
                <p className="text-sm font-semibold text-slate-800">
                  {hasSearchOrTargetFilter ? "Không tìm thấy báo cáo" : "Chưa có báo cáo"}
                </p>
                {hasSearchOrTargetFilter ? (
                  <button
                    type="button"
                    onClick={clearFilters}
                    className="min-h-9 cursor-pointer rounded-md px-2 text-sm font-medium text-brand hover:underline"
                  >
                    Đặt lại bộ lọc
                  </button>
                ) : statusFilter !== "ALL" && reports.length > 0 ? (
                  <button
                    type="button"
                    onClick={() => setStatusFilter("ALL")}
                    className="min-h-9 cursor-pointer rounded-md px-2 text-sm font-medium text-brand hover:underline"
                  >
                    Xem tất cả báo cáo
                  </button>
                ) : null}
              </div>
            ) : (
              <>
                <div
                  aria-hidden="true"
                  className={`hidden items-center border-b border-slate-200/80 bg-[#f6f8fc] px-5 py-3 text-[12px] font-semibold text-ink-soft @min-[46rem]:grid ${REPORT_COLUMNS}`}
                >
                  <span>Đối tượng bị báo cáo</span>
                  <span>Lý do báo cáo</span>
                  <span>Người gửi</span>
                  <span className="text-center">Trạng thái</span>
                  <span className="text-center">Thao tác</span>
                </div>
                <ul
                  key={statusFilter}
                  role="list"
                  aria-label="Báo cáo"
                  className="divide-y divide-slate-100"
                >
                  {list.map((r) => {
                    const type = normalizeReportTargetType(r.targetType)
                    const status = normalizeReportStatus(r.status)
                    const isPending = status === "PENDING"
                    const targetStyle = TARGET_TYPE_STYLE[type]
                    const cleanTitle = stripHtml(r.targetTitle)
                    const headline =
                      type === "COMMENT"
                        ? cleanTitle && cleanTitle !== "Bình luận"
                          ? `"${cleanTitle}"`
                          : "Bình luận bị báo cáo"
                        : cleanTitle || `${targetStyle.label} #${r.targetId}`
                    const reporterDisplay =
                      r.reporterName ||
                      (r.reporterEmail ? r.reporterEmail.split("@")[0] : r.reporterId)
                    const resInfo = !isPending ? getReportResolutionDetails(r) : null
                    const evidenceCount = r.evidenceImageUrls?.length ?? 0
                    const actionLabel = isPending ? "Xem & xử lý" : "Xem chi tiết"

                    return (
                      <li
                        key={r.id}
                        onClick={() => openDetail(r)}
                        className={`group grid min-w-0 cursor-pointer grid-cols-1 items-center gap-2.5 px-4 py-4 transition-colors last:rounded-b-2xl hover:bg-blue-50/45 focus-within:bg-blue-50/45 @min-[46rem]:px-5 @min-[46rem]:py-3 ${REPORT_COLUMNS}`}
                      >
                        <div className="min-w-0">
                          <div className="mb-1 flex items-center justify-between gap-2">
                            <div className="flex flex-wrap items-center gap-2">
                              <span className={`${TARGET_BADGE_CLASS} ${targetStyle.badgeCls}`}>
                                <SvgIcon name={targetStyle.icon} className="size-3.5" />
                                {targetStyle.label}
                              </span>
                              <span className="text-xs font-medium tabular-nums text-slate-500">#{r.id}</span>
                            </div>
                            <div className="@min-[46rem]:hidden">
                              <StatusBadge status={status} />
                            </div>
                          </div>
                          <h3 className="line-clamp-2 text-sm leading-5 font-semibold wrap-anywhere text-navy transition-colors group-hover:text-brand">
                            {headline}
                          </h3>
                        </div>

                        <div className="min-w-0">
                          <p className="line-clamp-2 text-[13px] leading-[1.6] wrap-anywhere text-slate-600">
                            {r.reason}
                          </p>
                          {(evidenceCount > 0 || resInfo) && (
                            <div className="mt-1 flex flex-wrap items-center gap-x-2.5 gap-y-1">
                              {evidenceCount > 0 && (
                                <span className="inline-flex items-center gap-1 text-xs text-ink-soft">
                                  <SvgIcon name="image" className="size-3.5" />
                                  {evidenceCount} ảnh bằng chứng
                                </span>
                              )}
                              {resInfo && (
                                <span className="max-w-full truncate text-xs text-slate-500">
                                  {resInfo.isRejected ? "Từ chối" : resInfo.actionLabel}
                                </span>
                              )}
                            </div>
                          )}
                        </div>

                        <div className="flex min-w-0 items-center justify-between gap-2 @min-[46rem]:contents">
                          <div className="flex min-w-0 items-center gap-2.5">
                            <span
                              aria-hidden="true"
                              className={`grid size-8 shrink-0 place-items-center rounded-full text-xs font-semibold @min-[46rem]:hidden @min-[58rem]:grid ${avatarTone(reporterDisplay)}`}
                            >
                              {initials(reporterDisplay)}
                            </span>
                            <div className="min-w-0">
                              <p className="truncate text-[13px] leading-5 font-semibold text-navy" title={reporterDisplay}>{reporterDisplay}</p>
                              <time dateTime={r.createdAtUtc || undefined} className="mt-0.5 block text-[11px] leading-4 tabular-nums text-slate-500">
                                {formatReportDateTime(r.createdAtUtc)}
                              </time>
                            </div>
                          </div>

                          <div className="hidden justify-self-center @min-[46rem]:block">
                            <StatusBadge status={status} />
                          </div>

                          <button
                            type="button"
                            aria-label={`${actionLabel} báo cáo #${r.id}`}
                            onClick={(e) => {
                              e.stopPropagation()
                              openDetail(r)
                            }}
                            className={`inline-flex min-h-9 shrink-0 cursor-pointer items-center justify-center justify-self-end gap-1.5 rounded-[10px] border px-3 text-[13px] font-semibold whitespace-nowrap transition-colors ${
                              isPending
                                ? "border-brand bg-brand text-white shadow-sm hover:border-blue-800 hover:bg-blue-800"
                                : "border-rule bg-white text-brand hover:border-blue-300 hover:bg-blue-50"
                            }`}
                          >
                            {isPending ? "Xử lý" : "Chi tiết"}
                            <SvgIcon name={isPending ? "arrowRight" : "eye"} className="size-4 shrink-0" />
                          </button>
                        </div>
                      </li>
                    )
                  })}
                </ul>
              </>
            )}
          </div>
        </section>
      </div>

      {/* Modal Chi tiết & Xử lý (chỉ mở khi bấm vào báo cáo / Xem chi tiết) */}
      {cur && (
        <Modal
          title="Chi tiết báo cáo"
          onClose={closeDetail}
          className="max-w-3xl rounded-xl! p-4! sm:p-6!"
        >
          <div className="space-y-5">
            {/* 1. Đầu mục báo cáo */}
            <div className="flex flex-col items-start gap-3 border-b border-slate-200 pb-4 sm:flex-row sm:justify-between">
              <div className="min-w-0 flex-1">
                <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-xs text-slate-600">
                  <span className="tabular-nums">#{cur.id}</span>
                  {curTypeStyle && (
                    <span className={`${TARGET_BADGE_CLASS} ${curTypeStyle.badgeCls}`}>
                      {curTypeLabel}
                    </span>
                  )}
                  <StatusBadge status={cur.status} />
                  <time dateTime={cur.createdAtUtc || undefined} className="tabular-nums">
                    {formatReportDateTime(cur.createdAtUtc)}
                  </time>
                </div>

                <h3 className="mt-2 text-base leading-snug font-semibold wrap-anywhere text-navy sm:text-lg">
                  {curTargetType === "COMMENT"
                    ? "Bình luận bị báo cáo"
                    : curTargetType === "REVIEW"
                      ? `Đánh giá bị khiếu nại #${cur.targetId}`
                      : stripHtml(cur.targetTitle) || `${curTypeLabel} #${cur.targetId}`}
                </h3>
              </div>

              {curLink && (
                <a
                  href={curLink.url}
                  target="_blank"
                  rel="noopener noreferrer"
                  className="inline-flex min-h-8 shrink-0 items-center gap-1.5 text-xs font-medium text-brand underline-offset-2 hover:underline"
                >
                  <span>{curLink.label}</span>
                  <SvgIcon name="externalLink" className="size-3.5" />
                </a>
              )}
            </div>

            {/* 2. Lý do phản ánh & Người báo cáo */}
            <div className="grid grid-cols-1 md:grid-cols-12 gap-3.5">
              <div className="rounded-lg border border-slate-200 bg-slate-50 p-3.5 md:col-span-8">
                <p className="text-xs font-medium text-slate-600">Lý do báo cáo</p>
                <p className="mt-2 text-sm leading-relaxed font-medium wrap-anywhere whitespace-pre-wrap text-slate-900">
                  {cur.reason}
                </p>
              </div>

              <div className="flex flex-col justify-between gap-2.5 rounded-lg border border-slate-200 p-3.5 md:col-span-4">
                <p className="text-xs font-medium text-slate-600">
                  Người gửi báo cáo
                </p>
                <div className="flex items-center gap-2.5 min-w-0">
                  <span className="flex size-9 shrink-0 items-center justify-center rounded-xl bg-slate-100 text-xs font-bold text-navy border border-slate-200/80">
                    {initials(curReporterDisplay)}
                  </span>
                  <div className="min-w-0">
                    <p className="text-sm font-bold text-slate-900 truncate">
                      {curReporterDisplay}
                    </p>
                    {cur.reporterEmail && (
                      <p className="text-xs text-slate-500 truncate">{cur.reporterEmail}</p>
                    )}
                  </div>
                </div>
              </div>
            </div>

            {/* 2b. Ảnh bằng chứng do người báo cáo cung cấp */}
            <div className="space-y-2">
              <div className="flex flex-wrap items-center justify-between gap-x-3 gap-y-1">
                <p className="text-xs font-bold uppercase tracking-wider text-slate-500 flex items-center gap-1.5">
                  <SvgIcon name="image" className="size-3.5 text-blue-600" />
                  <span>
                    Ảnh bằng chứng ({cur.evidenceImageUrls?.length ?? 0})
                  </span>
                </p>
                {cur.evidenceImageUrls && cur.evidenceImageUrls.length > 0 && (
                  <span className="text-[11px] text-slate-400">
                    Bấm vào ảnh để xem kích thước đầy đủ
                  </span>
                )}
              </div>

              {cur.evidenceImageUrls && cur.evidenceImageUrls.length > 0 ? (
                <div className="grid grid-cols-2 sm:grid-cols-3 gap-2.5">
                  {cur.evidenceImageUrls.map((imgUrl, idx) => (
                    <button
                      key={`${imgUrl}-${idx}`}
                      type="button"
                      onClick={() => setPreviewEvidenceUrl(imgUrl)}
                      className="group relative aspect-[4/3] overflow-hidden rounded-xl border border-slate-200 bg-slate-100 cursor-pointer focus:outline-none focus:ring-2 focus:ring-blue-500"
                    >
                      <img
                        src={imgUrl}
                        alt={`Ảnh bằng chứng ${idx + 1}`}
                        className="size-full object-cover transition-transform duration-200 group-hover:scale-105"
                      />
                      <div className="absolute inset-0 bg-slate-900/0 group-hover:bg-slate-900/35 transition flex items-center justify-center">
                        <span className="opacity-0 group-hover:opacity-100 transition inline-flex items-center gap-1 rounded-full bg-white/95 px-2.5 py-1 text-[11px] font-semibold text-slate-900 shadow-sm">
                          <SvgIcon name="eye" className="size-3.5" />
                          <span>Phóng to</span>
                        </span>
                      </div>
                    </button>
                  ))}
                </div>
              ) : (
                <div className="rounded-xl border border-dashed border-slate-200 bg-slate-50/60 px-4 py-3 text-xs text-slate-400">
                  Người báo cáo không đính kèm ảnh bằng chứng.
                </div>
              )}
            </div>

            {/* 3. Bằng chứng & Chi tiết đối tượng */}
            <div className="space-y-2">
              <p className="text-xs font-bold uppercase tracking-wider text-slate-500">
                Bằng chứng &amp; chi tiết đối tượng
              </p>

              {curTargetType === "APPLICATION" ? (
                loadingApplication ? (
                  <div className="rounded-xl border border-slate-200/80 bg-slate-50/50 p-6 text-center">
                    <div className="inline-block size-5 animate-spin rounded-full border-2 border-blue-600 border-t-transparent" />
                    <p className="mt-2 text-xs font-medium text-slate-500">
                      Đang tải hồ sơ ứng viên và thông tin đơn ứng tuyển...
                    </p>
                  </div>
                ) : applicationDetail ? (
                  <div className="rounded-xl border border-slate-200/85 bg-white divide-y divide-slate-100 overflow-hidden">
                    <div className="p-4 space-y-3.5">
                      <div className="flex items-center gap-3 min-w-0">
                        <SafeAvatar
                          src={applicationDetail.candidateAvatarUrl}
                          alt={applicationDetail.candidateName}
                          className="size-11 rounded-xl object-cover border border-slate-200 shrink-0"
                          fallback={
                            <span className="flex size-11 shrink-0 items-center justify-center rounded-xl bg-blue-50 text-sm font-bold text-blue-700 border border-blue-100">
                              {initials(
                                applicationDetail.candidateName || applicationDetail.candidateId,
                              )}
                            </span>
                          }
                        />
                        <div className="min-w-0 flex-1">
                          <div className="flex flex-wrap items-center gap-2">
                            <p className="text-sm font-bold text-navy truncate">
                              {applicationDetail.candidateName}
                            </p>
                            <span
                              className={`inline-flex items-center rounded-md border px-2 py-0.5 text-[11px] font-semibold ${
                                getAccountStatusBadge(applicationDetail.candidateAccountStatus).cls
                              }`}
                            >
                              {
                                getAccountStatusBadge(applicationDetail.candidateAccountStatus)
                                  .label
                              }
                            </span>
                          </div>
                          <div className="mt-1 flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-slate-500">
                            {applicationDetail.candidateEmail && (
                              <span className="inline-flex items-center gap-1 truncate">
                                <SvgIcon name="mail" className="size-3.5 text-slate-400" />
                                <span>{applicationDetail.candidateEmail}</span>
                              </span>
                            )}
                            {applicationDetail.candidatePhone && (
                              <span className="inline-flex items-center gap-1 text-slate-700 font-medium">
                                <SvgIcon name="phone" className="size-3.5 text-slate-400" />
                                <span>{applicationDetail.candidatePhone}</span>
                              </span>
                            )}
                          </div>
                          {applicationDetail.candidateAddress && (
                            <p className="mt-1 inline-flex items-center gap-1 text-xs text-slate-500">
                              <SvgIcon name="mapPin" className="size-3.5 text-slate-400 shrink-0" />
                              <span className="truncate">{applicationDetail.candidateAddress}</span>
                            </p>
                          )}
                        </div>
                      </div>

                      <div className="grid grid-cols-3 gap-2.5">
                        <div className="rounded-xl border border-slate-200/75 bg-slate-50/70 px-3 py-2">
                          <p className="text-[11px] font-medium text-slate-500">Việc hoàn thành</p>
                          <p className="mt-0.5 text-base font-bold tabular-nums text-emerald-700">
                            {applicationDetail.completedJobsCount}
                          </p>
                        </div>
                        <div className="rounded-xl border border-slate-200/75 bg-slate-50/70 px-3 py-2">
                          <p className="text-[11px] font-medium text-slate-500">Số lần bùng ca</p>
                          <p
                            className={`mt-0.5 text-base font-bold tabular-nums ${
                              applicationDetail.noShowCount > 0 ? "text-rose-600" : "text-slate-900"
                            }`}
                          >
                            {applicationDetail.noShowCount}
                          </p>
                        </div>
                        <div className="rounded-xl border border-slate-200/75 bg-slate-50/70 px-3 py-2">
                          <p className="text-[11px] font-medium text-slate-500">Báo cáo liên quan</p>
                          <p
                            className={`mt-0.5 text-base font-bold tabular-nums ${
                              applicationDetail.relatedReportsCount > 1
                                ? "text-amber-600"
                                : "text-slate-900"
                            }`}
                          >
                            {applicationDetail.relatedReportsCount}
                          </p>
                        </div>
                      </div>
                    </div>

                    <div className="p-4 bg-slate-50/40 space-y-3">
                      <div className="flex flex-wrap items-center justify-between gap-2">
                        <a
                          href={`/job/${applicationDetail.jobId}`}
                          target="_blank"
                          rel="noopener noreferrer"
                          className="inline-flex items-center gap-1.5 text-sm font-bold text-slate-900 hover:text-blue-600 transition"
                        >
                          <span>{applicationDetail.jobTitle}</span>
                          <SvgIcon name="externalLink" className="size-3.5 text-blue-600" />
                        </a>
                        <span
                          className={`inline-flex items-center rounded-md border px-2 py-0.5 text-[11px] font-semibold ${
                            getApplicationStatusLabel(applicationDetail.applicationStatus).cls
                          }`}
                        >
                          {getApplicationStatusLabel(applicationDetail.applicationStatus).label}
                        </span>
                      </div>

                      <dl className="grid grid-cols-1 sm:grid-cols-2 gap-x-6 gap-y-1.5 text-xs">
                        <div className="flex items-center justify-between sm:justify-start sm:gap-2">
                          <dt className="text-slate-400">Mã đơn:</dt>
                          <dd className="font-mono font-semibold text-slate-800">
                            #{applicationDetail.applicationId}
                          </dd>
                        </div>
                        <div className="flex items-center justify-between sm:justify-start sm:gap-2">
                          <dt className="text-slate-400">Thời gian nộp:</dt>
                          <dd className="font-medium text-slate-800">
                            {formatReportDateTime(applicationDetail.appliedAtUtc)}
                          </dd>
                        </div>
                        {applicationDetail.shiftSummary && (
                          <div className="sm:col-span-2 flex items-center justify-between sm:justify-start sm:gap-2">
                            <dt className="text-slate-400">Ca làm việc:</dt>
                            <dd className="font-medium text-slate-800">
                              {applicationDetail.shiftSummary}
                            </dd>
                          </div>
                        )}
                        {applicationDetail.recruiterCompanyName && (
                          <div className="flex items-center justify-between sm:justify-start sm:gap-2">
                            <dt className="text-slate-400">Đơn vị tuyển:</dt>
                            <dd className="font-medium text-slate-800">
                              {applicationDetail.recruiterCompanyName}
                            </dd>
                          </div>
                        )}
                        {applicationDetail.statusReason && (
                          <div className="flex items-center justify-between sm:justify-start sm:gap-2">
                            <dt className="text-slate-400">Lý do trạng thái:</dt>
                            <dd className="font-medium text-slate-800">
                              {applicationDetail.statusReason}
                            </dd>
                          </div>
                        )}
                      </dl>

                      {applicationDetail.hasCv && (
                        <div className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-slate-200 bg-white px-3.5 py-2.5 text-xs">
                          <div className="flex items-center gap-2 min-w-0">
                            <SvgIcon name="fileText" className="size-4 text-blue-600 shrink-0" />
                            <span className="font-medium text-slate-700 truncate">
                              {applicationDetail.cvFileName || "Hồ sơ CV đính kèm"}
                            </span>
                          </div>
                          {applicationDetail.cvAccessUrl ? (
                            <a
                              href={applicationDetail.cvAccessUrl}
                              target="_blank"
                              rel="noopener noreferrer"
                              className="inline-flex items-center gap-1.5 rounded-lg bg-blue-600 px-3 py-1.5 text-xs font-semibold text-white hover:bg-blue-700 transition shrink-0"
                            >
                              <span>Mở xem CV</span>
                              <SvgIcon name="externalLink" className="size-3" />
                            </a>
                          ) : (
                            <span className="text-[11px] text-slate-400 italic">
                              Không tạo được liên kết xem CV
                            </span>
                          )}
                        </div>
                      )}
                    </div>

                    {(applicationDetail.coverLetter ||
                      applicationDetail.selfIntroduction ||
                      applicationDetail.skills.length > 0 ||
                      applicationDetail.statusHistories.length > 0) && (
                      <div className="p-4 space-y-3.5">
                        {applicationDetail.coverLetter && (
                          <div>
                            <p className="text-[11px] font-bold uppercase tracking-wider text-slate-400 mb-1">
                              Lời nhắn từ ứng viên
                            </p>
                            <p className="rounded-xl bg-slate-50 border border-slate-100 p-3 text-xs text-slate-800 leading-relaxed whitespace-pre-wrap max-h-32 overflow-y-auto">
                              {applicationDetail.coverLetter}
                            </p>
                          </div>
                        )}

                        {applicationDetail.selfIntroduction && (
                          <div>
                            <p className="text-[11px] font-bold uppercase tracking-wider text-slate-400 mb-1">
                              Giới thiệu bản thân
                            </p>
                            <p className="rounded-xl bg-slate-50 border border-slate-100 p-3 text-xs text-slate-700 leading-relaxed whitespace-pre-wrap max-h-28 overflow-y-auto">
                              {applicationDetail.selfIntroduction}
                            </p>
                          </div>
                        )}

                        {applicationDetail.skills.length > 0 && (
                          <div className="flex flex-wrap items-center gap-1.5">
                            <span className="text-[11px] font-semibold text-slate-400 mr-1">
                              Kỹ năng:
                            </span>
                            {applicationDetail.skills.map((skill) => (
                              <span
                                key={skill}
                                className="rounded-md border border-slate-200 bg-slate-50 px-2 py-0.5 text-[11px] font-medium text-slate-700"
                              >
                                {skill}
                              </span>
                            ))}
                          </div>
                        )}

                        {applicationDetail.statusHistories.length > 0 && (
                          <div>
                            <p className="text-[11px] font-bold uppercase tracking-wider text-slate-400 mb-1">
                              Lịch sử trạng thái đơn
                            </p>
                            <div className="rounded-xl border border-slate-100 bg-slate-50/70 divide-y divide-slate-100 max-h-36 overflow-y-auto">
                              {applicationDetail.statusHistories.map((h, idx) => (
                                <div
                                  key={idx}
                                  className="px-3 py-2 text-xs flex flex-wrap items-center justify-between gap-2"
                                >
                                  <div className="text-slate-700">
                                    <span className="font-semibold">
                                      {h.oldStatus
                                        ? `${getApplicationStatusLabel(h.oldStatus).label} → `
                                        : ""}
                                      {getApplicationStatusLabel(h.newStatus).label}
                                    </span>
                                    {h.details && (
                                      <span className="text-slate-500"> · {h.details}</span>
                                    )}
                                  </div>
                                  <span className="text-[11px] text-slate-400 tabular-nums">
                                    {formatReportDateTime(h.createdAtUtc)}
                                  </span>
                                </div>
                              ))}
                            </div>
                          </div>
                        )}
                      </div>
                    )}
                  </div>
                ) : (
                  <div className="rounded-xl border border-slate-200/80 bg-slate-50/60 p-4 text-xs text-slate-500">
                    Không tìm thấy dữ liệu chi tiết cho đơn ứng tuyển #{cur.targetId}.
                  </div>
                )
              ) : curTargetType === "REVIEW" ? (
                loadingReview ? (
                  <div className="rounded-xl border border-slate-200/80 bg-slate-50/50 p-6 text-center">
                    <div className="inline-block size-5 animate-spin rounded-full border-2 border-blue-600 border-t-transparent" />
                    <p className="mt-2 text-xs font-medium text-slate-500">
                      Đang tải chi tiết đánh giá bị khiếu nại...
                    </p>
                  </div>
                ) : reviewDetail ? (
                  <div className="rounded-xl border border-fuchsia-200/80 bg-white p-4 space-y-3">
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <div className="min-w-0">
                        <p className="text-xs font-bold text-slate-900 truncate">
                          {reviewDetail.companyName || reviewDetail.recruiterName || "Nhà tuyển dụng"}
                        </p>
                        <p className="text-xs text-slate-500 truncate">
                          Tin tuyển dụng: <strong className="text-slate-700">{reviewDetail.jobTitle}</strong>
                        </p>
                        <p className="text-[11px] text-slate-500 mt-0.5">
                          Ứng viên bị đánh giá: <strong className="text-slate-700">{reviewDetail.jobSeekerName || reviewDetail.jobSeekerId}</strong>
                        </p>
                      </div>
                      <div className="flex flex-col items-end gap-1 shrink-0">
                        <span className="inline-flex items-center gap-0.5 text-sm font-bold">
                          <span className="text-amber-500">{"★".repeat(reviewDetail.rating)}</span>
                          <span className="text-slate-300">{"☆".repeat(Math.max(0, 5 - reviewDetail.rating))}</span>
                          <span className="ml-1 text-xs font-semibold text-amber-700">({reviewDetail.rating}/5)</span>
                        </span>
                        <span className="text-[11px] text-slate-400">
                          {formatReportDateTime(reviewDetail.createdAtUtc)}
                        </span>
                      </div>
                    </div>
                    {reviewDetail.comment ? (
                      <blockquote className="rounded-xl border-l-4 border-fuchsia-400 bg-slate-50 px-3.5 py-2.5 text-xs leading-relaxed text-slate-700 whitespace-pre-wrap break-words">
                        {reviewDetail.comment}
                      </blockquote>
                    ) : (
                      <p className="text-xs italic text-slate-400">(Không có nhận xét bằng lời)</p>
                    )}
                    <div className="flex flex-wrap items-center justify-between gap-2 text-[11px] text-slate-500">
                      <span>
                        Trạng thái đánh giá:{" "}
                        {reviewDetail.isHidden ? (
                          <strong className="text-rose-600">Đã ẩn vĩnh viễn</strong>
                        ) : normalizeReportStatus(cur.status) === "PENDING" ? (
                          <strong className="text-amber-700">Đang tạm ẩn (chờ duyệt)</strong>
                        ) : (
                          <strong className="text-emerald-700">Đang hiển thị</strong>
                        )}
                      </span>
                    </div>
                  </div>
                ) : (
                  <div className="rounded-xl border border-slate-200/80 bg-slate-50/60 p-4 text-xs text-slate-500">
                    Không tìm thấy chi tiết đánh giá #{cur.targetId}.
                  </div>
                )
              ) : curTargetType === "POST" ? (
                loadingPost ? (
                  <div className="rounded-xl border border-slate-200/80 bg-slate-50/50 p-6 text-center">
                    <div className="inline-block size-5 animate-spin rounded-full border-2 border-blue-600 border-t-transparent" />
                    <p className="mt-2 text-xs font-medium text-slate-500">
                      Đang tải nội dung bài viết...
                    </p>
                  </div>
                ) : postDetail ? (
                  <div className="rounded-xl border border-slate-200/85 bg-white p-4 space-y-3">
                    <div className="flex flex-wrap items-center justify-between gap-2 border-b border-slate-100 pb-3">
                      <div className="flex items-center gap-2.5">
                        <span className="flex size-8 items-center justify-center rounded-lg bg-slate-100 text-xs font-bold text-navy border border-slate-200/80">
                          {initials(postDetail.authorName || "C")}
                        </span>
                        <div>
                          <p className="text-xs font-bold text-slate-900">
                            {postDetail.authorName}
                          </p>
                          <p className="text-[11px] text-slate-400">
                            {formatReportDateTime(postDetail.createdAtUtc)}
                          </p>
                        </div>
                      </div>

                      <div className="flex flex-wrap items-center gap-1.5">
                        <span
                          className={`rounded-md border px-2 py-0.5 text-[11px] font-semibold ${
                            getPostTypeLabel(postDetail.type).badgeCls
                          }`}
                        >
                          {getPostTypeLabel(postDetail.type).label}
                        </span>
                        <span
                          className={`rounded-md px-2 py-0.5 text-[11px] font-semibold ${
                            postDetail.isHidden
                              ? "bg-rose-50 text-rose-700"
                              : "bg-emerald-50 text-emerald-700"
                          }`}
                        >
                          {postDetail.isHidden ? "Đang ẩn" : "Công khai"}
                        </span>
                        <a
                          href={`/community?postId=${postDetail.id}`}
                          target="_blank"
                          rel="noopener noreferrer"
                          className="inline-flex items-center gap-1 rounded-lg border border-slate-200 bg-white px-2.5 py-1 text-xs font-semibold text-slate-700 hover:border-blue-300 hover:text-blue-700 transition"
                        >
                          <span>Xem bài viết</span>
                          <SvgIcon name="externalLink" className="size-3" />
                        </a>
                      </div>
                    </div>

                    <div className="rounded-xl bg-slate-50 border border-slate-100 p-3.5 text-sm text-slate-800 leading-relaxed whitespace-pre-wrap max-h-56 overflow-y-auto">
                      {stripHtml(postDetail.content)}
                    </div>

                    <div className="flex flex-wrap items-center justify-between gap-2 text-xs text-slate-500">
                      <div className="flex items-center gap-4">
                        <span className="inline-flex items-center gap-1">
                          <SvgIcon name="heart" className="size-3.5 text-slate-400" />
                          <span>{postDetail.likeCount} lượt thích</span>
                        </span>
                        <span className="inline-flex items-center gap-1">
                          <SvgIcon name="messageSquare" className="size-3.5 text-slate-400" />
                          <span>{postDetail.commentCount} bình luận</span>
                        </span>
                      </div>
                      {postDetail.moderationStatus &&
                        postDetail.moderationStatus !== "NOT_ANALYZED" && (
                          <span className="text-[11px]">
                            AI kiểm duyệt:{" "}
                            <strong className="text-slate-700">
                              {postDetail.moderationStatus}
                            </strong>
                          </span>
                        )}
                    </div>
                  </div>
                ) : (
                  <div className="rounded-xl border border-slate-200/80 bg-slate-50/60 p-4 text-xs text-slate-500">
                    Bài viết #{cur.targetId} không còn tồn tại hoặc đã bị gỡ khỏi hệ thống.
                  </div>
                )
              ) : curTargetType === "COMMENT" ? (
                <blockquote className="rounded-xl border border-slate-200/80 border-l-4 border-l-slate-400 bg-slate-50/70 p-4 text-sm text-slate-800 leading-relaxed italic">
                  "
                  {stripHtml(cur.targetTitle) && stripHtml(cur.targetTitle) !== "Bình luận"
                    ? stripHtml(cur.targetTitle)
                    : "Nội dung bình luận đã bị xóa hoặc không khả dụng."}
                  "
                </blockquote>
              ) : (
                <div className="rounded-xl border border-slate-200/80 bg-slate-50/60 p-4 flex flex-wrap items-center justify-between gap-3">
                  <div className="min-w-0">
                    <p className="text-xs text-slate-400 font-medium">
                      {curTypeLabel} · Mã #{cur.targetId}
                    </p>
                    <p className="mt-0.5 text-sm font-semibold text-slate-900">
                      {stripHtml(cur.targetTitle) || `${curTypeLabel} #${cur.targetId}`}
                    </p>
                  </div>
                  {curLink && (
                    <a
                      href={curLink.url}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="inline-flex items-center gap-1.5 rounded-lg bg-white border border-slate-200 px-3 py-1.5 text-xs font-semibold text-blue-600 hover:border-blue-300 transition shrink-0"
                    >
                      <span>{curLink.label}</span>
                      <SvgIcon name="externalLink" className="size-3.5" />
                    </a>
                  )}
                </div>
              )}
            </div>

            {/* 4. Ra quyết định xử lý / Kết quả đã xử lý */}
            <div className="border-t border-slate-200/80 pt-4">
              {!curIsPending && curResInfo ? (
                <div className="space-y-3">
                  <div className="flex items-center justify-between gap-2">
                    <p className="text-xs font-bold uppercase tracking-wider text-slate-500">
                      Kết quả xử lý
                    </p>
                    <StatusBadge status={cur.status} />
                  </div>

                  <div className="rounded-xl border border-slate-200/80 bg-slate-50/60 p-4 space-y-3 text-xs">
                    <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                      <div>
                        <p className="text-slate-400 font-medium">Quyết định</p>
                        <p
                          className={`mt-0.5 text-sm font-bold ${
                            curResInfo.isRejected ? "text-rose-700" : "text-emerald-700"
                          }`}
                        >
                          {curResInfo.decisionLabel}
                        </p>
                      </div>
                      <div>
                        <p className="text-slate-400 font-medium">Biện pháp chế tài</p>
                        <p className="mt-0.5 text-sm font-semibold text-slate-900">
                          {curResInfo.actionLabel}
                        </p>
                      </div>
                      {cur.resolvedBy && (
                        <div>
                          <p className="text-slate-400 font-medium">Người xử lý</p>
                          <p className="mt-0.5 font-semibold text-slate-800">{cur.resolvedBy}</p>
                        </div>
                      )}
                      {curResInfo.resolvedAtUtc && (
                        <div>
                          <p className="text-slate-400 font-medium">Thời điểm xử lý</p>
                          <p className="mt-0.5 font-semibold text-slate-800">
                            {formatReportDateTime(curResInfo.resolvedAtUtc)}
                          </p>
                        </div>
                      )}
                    </div>

                    <div className="border-t border-slate-200/70 pt-3">
                      <p className="text-slate-400 font-medium mb-1">Kết luận / Căn cứ xử lý</p>
                      <p className="rounded-lg bg-white border border-slate-200/70 p-3 text-slate-800 leading-relaxed whitespace-pre-wrap">
                        {curResInfo.reasonNote}
                      </p>
                    </div>
                  </div>
                </div>
              ) : (
                <div className="space-y-4">
                  <p className="text-xs font-bold uppercase tracking-wider text-slate-500">
                    Ra quyết định xử lý
                  </p>

                  <div
                    role="radiogroup"
                    aria-label="Quyết định xử lý"
                    className="grid grid-cols-1 sm:grid-cols-2 gap-2.5"
                  >
                    <label
                      className={`flex items-center gap-2.5 rounded-xl border px-4 py-3 text-sm cursor-pointer select-none transition ${
                        accept
                          ? "border-blue-600 bg-blue-50/60 text-navy font-semibold"
                          : "border-slate-200 bg-white text-slate-600 hover:bg-slate-50"
                      }`}
                    >
                      <input
                        type="radio"
                        name="report-decision"
                        checked={accept}
                        onChange={() => setAccept(true)}
                        className="size-4 accent-blue-600 cursor-pointer"
                      />
                      <SvgIcon
                        name="checkCircle"
                        className={`size-4 ${accept ? "text-blue-600" : "text-slate-400"}`}
                      />
                      <span>Chấp nhận báo cáo</span>
                    </label>

                    <label
                      className={`flex items-center gap-2.5 rounded-xl border px-4 py-3 text-sm cursor-pointer select-none transition ${
                        !accept
                          ? "border-rose-500 bg-rose-50/60 text-rose-900 font-semibold"
                          : "border-slate-200 bg-white text-slate-600 hover:bg-slate-50"
                      }`}
                    >
                      <input
                        type="radio"
                        name="report-decision"
                        checked={!accept}
                        onChange={() => setAccept(false)}
                        className="size-4 accent-rose-600 cursor-pointer"
                      />
                      <SvgIcon
                        name="xCircle"
                        className={`size-4 ${!accept ? "text-rose-600" : "text-slate-400"}`}
                      />
                      <span>Từ chối báo cáo</span>
                    </label>
                  </div>

                  {accept && (
                    <div>
                      <span className="mb-1.5 block text-xs font-semibold text-slate-700">
                        Biện pháp chế tài áp dụng
                      </span>
                      <CustomDropdown
                        value={action}
                        onChange={setAction}
                        ariaLabel="Biện pháp chế tài áp dụng"
                        options={curActions.map((a) => ({
                          value: a,
                          label: a,
                        }))}
                      />
                    </div>
                  )}

                  <div>
                    <label className="block">
                      <span className="mb-1.5 block text-xs font-semibold text-slate-700">
                        Kết luận / Căn cứ xử lý <span className="text-rose-500">*</span>
                      </span>
                      <textarea
                        rows={3}
                        placeholder="Ghi rõ kết quả đối chiếu và lý do xử lý để lưu vào nhật ký hệ thống và thông báo cho các bên..."
                        value={reason}
                        onChange={(e) => {
                          setReason(e.target.value)
                          if (actionErr) setActionErr("")
                        }}
                        className="w-full rounded-xl border border-slate-200 bg-slate-50/60 px-3.5 py-2.5 text-sm text-slate-900 placeholder:text-slate-400 focus:border-blue-500 focus:bg-white focus:outline-none focus:ring-2 focus:ring-blue-500/15 transition"
                      />
                    </label>
                  </div>

                  {actionErr && (
                    <p
                      role="alert"
                      className="rounded-xl border border-rose-200 bg-rose-50 px-3.5 py-2 text-xs font-semibold text-rose-700"
                    >
                      {actionErr}
                    </p>
                  )}

                  <div className="flex flex-wrap items-center justify-end gap-2.5 border-t border-slate-100 pt-3">
                    <button
                      type="button"
                      onClick={closeDetail}
                      disabled={submitting}
                      className="min-h-10 cursor-pointer rounded-xl border border-slate-200 px-4 text-xs font-semibold text-slate-600 transition hover:bg-slate-50"
                    >
                      Hủy bỏ
                    </button>
                    <button
                      type="button"
                      onClick={requestSubmitConfirm}
                      disabled={submitting}
                      className={`inline-flex min-h-10 cursor-pointer items-center gap-2 rounded-xl px-4 text-xs font-semibold text-white shadow-xs transition disabled:opacity-50 ${
                        accept
                          ? "bg-blue-600 hover:bg-blue-700"
                          : "bg-rose-600 hover:bg-rose-700"
                      }`}
                    >
                      {submitting ? (
                        <span className="size-3.5 animate-spin rounded-full border-2 border-white border-t-transparent" />
                      ) : (
                        <SvgIcon name="check" className="size-3.5" />
                      )}
                      <span>
                        {submitting
                          ? "Đang xử lý..."
                          : accept
                            ? "Xác nhận xử lý"
                            : "Xác nhận từ chối"}
                      </span>
                    </button>
                  </div>
                </div>
              )}
            </div>
          </div>
        </Modal>
      )}

      {/* Popup xác nhận trước khi thực thi xử lý báo cáo */}
      {confirmSubmitOpen && cur && (
        <ConfirmModal
          title={
            accept
              ? `Xác nhận xử lý báo cáo #${cur.id}`
              : `Xác nhận từ chối báo cáo #${cur.id}`
          }
          subtitle={cur.targetTitle || `${curTypeLabel} #${cur.targetId}`}
          description={
            accept
              ? `Bạn chắc chắn muốn chấp nhận báo cáo và áp dụng biện pháp "${action}"? Quyết định này sẽ được lưu vết và gửi thông báo tới các bên liên quan.`
              : "Bạn chắc chắn muốn từ chối báo cáo này và giữ nguyên trạng thái của đối tượng bị báo cáo?"
          }
          confirm={accept ? "Xác nhận xử lý" : "Xác nhận từ chối"}
          tone={accept ? (action.includes("Chặn") ? "danger" : "primary") : "danger"}
          loading={submitting}
          onClose={() => setConfirmSubmitOpen(false)}
          onConfirm={async () => {
            await submit()
            setConfirmSubmitOpen(false)
          }}
        />
      )}

      {/* Lightbox phóng to ảnh bằng chứng */}
      {previewEvidenceUrl && (
        <div
          role="dialog"
          aria-modal="true"
          aria-label="Xem ảnh bằng chứng"
          onClick={() => setPreviewEvidenceUrl(null)}
          className="fixed inset-0 z-[120] flex items-center justify-center bg-slate-950/85 p-4 backdrop-blur-xs"
        >
          <div
            onClick={(e) => e.stopPropagation()}
            className="relative max-w-5xl max-h-[90vh] flex flex-col items-center gap-3"
          >
            <div className="flex w-full items-center justify-between gap-3 text-white">
              <a
                href={previewEvidenceUrl}
                target="_blank"
                rel="noopener noreferrer"
                className="inline-flex items-center gap-1.5 rounded-xl bg-white/15 hover:bg-white/25 px-3 py-1.5 text-xs font-semibold text-white transition"
              >
                <span>Mở ảnh gốc trong tab mới</span>
                <SvgIcon name="externalLink" className="size-3.5" />
              </a>
              <button
                type="button"
                onClick={() => setPreviewEvidenceUrl(null)}
                className="inline-flex items-center gap-1 rounded-xl bg-white/15 hover:bg-white/25 px-3 py-1.5 text-xs font-semibold text-white transition cursor-pointer"
              >
                <SvgIcon name="x" className="size-4" />
                <span>Đóng</span>
              </button>
            </div>
            <img
              src={previewEvidenceUrl}
              alt="Ảnh bằng chứng phóng to"
              className="max-h-[82vh] max-w-full rounded-2xl object-contain shadow-2xl border border-white/10 bg-slate-900"
            />
          </div>
        </div>
      )}
    </ManagerShell>
  )
}
