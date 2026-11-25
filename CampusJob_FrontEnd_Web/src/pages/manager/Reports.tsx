import { useEffect, useMemo, useRef, useState, type ReactNode } from "react"
import { ConfirmModal, ManagerShell } from "../../components/manager"
import { Empty, Modal, initials } from "../../components/seeker"
import {
  apiClient,
  reportsApi,
  normalizeReportStatus,
  normalizeReportTargetType,
  getErrorMessage,
  type ReportItemDto,
  type ReportApplicationDetailDto,
  type BackendReportStatus,
} from "../../api"
import { mactions, actions } from "../../store"
import { onRealtimeNotification } from "../../services/realtimeNotifications"

function formatReportDateTime(iso?: string | null): string {
  if (!iso) return "—"
  const d = new Date(iso)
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
      url: `/#/job/${targetId}`,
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

interface StatusStyle {
  label: string
  pillCls: string
  dotCls: string
  pulse?: boolean
}

const STATUS_STYLE: Record<string, StatusStyle> = {
  PENDING: {
    label: "Chờ xử lý",
    pillCls: "bg-amber-50 text-amber-800 border-amber-200/80",
    dotCls: "bg-amber-500",
    pulse: true,
  },
  IN_REVIEW: {
    label: "Chờ xử lý",
    pillCls: "bg-amber-50 text-amber-800 border-amber-200/80",
    dotCls: "bg-amber-500",
    pulse: true,
  },
  ACCEPTED: {
    label: "Đã xử lý",
    pillCls: "bg-emerald-50 text-emerald-700 border-emerald-200/80",
    dotCls: "bg-emerald-500",
  },
  RESOLVED: {
    label: "Đã xử lý",
    pillCls: "bg-emerald-50 text-emerald-700 border-emerald-200/80",
    dotCls: "bg-emerald-500",
  },
  REJECTED: {
    label: "Đã từ chối",
    pillCls: "bg-rose-50 text-rose-700 border-rose-200/80",
    dotCls: "bg-rose-500",
  },
}

type ReportIconName =
  | "flag"
  | "fileText"
  | "briefcase"
  | "messageSquare"
  | "user"
  | "star"
  | "search"
  | "x"
  | "refresh"
  | "clock"
  | "externalLink"
  | "eye"
  | "arrowRight"
  | "checkCircle"
  | "xCircle"
  | "heart"
  | "chevronDown"
  | "check"
  | "mail"
  | "phone"
  | "mapPin"
  | "layoutGrid"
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
          <path d="M4 15s1-1 4-1 5 2 8 2 4-1 4-1V3s-1 1-4 1-5-2-8-2-4 1-4 1z" />
          <line x1="4" y1="22" x2="4" y2="15" />
        </svg>
      )
    case "fileText":
      return (
        <svg {...props}>
          <path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z" />
          <path d="M14 2v6h6" />
          <line x1="16" y1="13" x2="8" y2="13" />
          <line x1="16" y1="17" x2="8" y2="17" />
        </svg>
      )
    case "briefcase":
      return (
        <svg {...props}>
          <rect x="2" y="7" width="20" height="14" rx="2" />
          <path d="M16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16" />
        </svg>
      )
    case "messageSquare":
      return (
        <svg {...props}>
          <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" />
        </svg>
      )
    case "user":
      return (
        <svg {...props}>
          <path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2" />
          <circle cx="12" cy="7" r="4" />
        </svg>
      )
    case "star":
      return (
        <svg {...props}>
          <polygon points="12 2 15.09 8.26 22 9.27 17 14.14 18.18 21.02 12 17.77 5.82 21.02 7 14.14 2 9.27 8.91 8.26 12 2" />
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
    case "clock":
      return (
        <svg {...props}>
          <circle cx="12" cy="12" r="10" />
          <polyline points="12 6 12 12 16 14" />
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
    case "arrowRight":
      return (
        <svg {...props}>
          <path d="M5 12h14" />
          <path d="m12 5 7 7-7 7" />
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
    case "layoutGrid":
      return (
        <svg {...props}>
          <rect x="3" y="3" width="7" height="7" rx="1.5" />
          <rect x="14" y="3" width="7" height="7" rx="1.5" />
          <rect x="14" y="14" width="7" height="7" rx="1.5" />
          <rect x="3" y="14" width="7" height="7" rx="1.5" />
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
  icon?: ReactNode
  iconWrapCls?: string
}

function CustomDropdown({
  value,
  onChange,
  options,
  ariaLabel,
  menuAlign = "right",
  fullWidthMenu = false,
}: {
  value: string
  onChange: (nextValue: string) => void
  options: DropdownOption[]
  ariaLabel: string
  menuAlign?: "left" | "right"
  fullWidthMenu?: boolean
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
        aria-haspopup="listbox"
        aria-expanded={open}
        onClick={() => setOpen((prev) => !prev)}
        className={`flex h-10 w-full items-center justify-between gap-2.5 rounded-xl border px-3.5 text-sm font-medium transition cursor-pointer ${
          open
            ? "border-blue-500 bg-white text-slate-900 ring-2 ring-blue-500/15"
            : "border-slate-200 bg-slate-50/60 text-slate-700 hover:border-slate-300 hover:bg-white"
        }`}
      >
        <span className="flex items-center gap-2 min-w-0">
          {selected?.icon && (
            <span className="shrink-0 text-slate-500 flex items-center">{selected.icon}</span>
          )}
          <span className="truncate font-semibold text-slate-800">{selected?.label}</span>
          {selected?.count !== undefined && (
            <span className="rounded-full bg-slate-200/80 px-2 py-0.5 text-[11px] font-bold tabular-nums text-slate-700">
              {selected.count}
            </span>
          )}
        </span>
        <SvgIcon
          name="chevronDown"
          className={`size-4 shrink-0 text-slate-400 transition-transform duration-150 ${
            open ? "rotate-180 text-blue-600" : ""
          }`}
        />
      </button>

      {open && (
        <div
          role="listbox"
          aria-label={ariaLabel}
          className={`absolute top-full mt-2 z-50 rounded-2xl border border-slate-200/90 bg-white p-1.5 shadow-xl ring-1 ring-slate-900/5 animate-in fade-in zoom-in-95 duration-100 ${
            fullWidthMenu ? "inset-x-0" : menuAlign === "right" ? "right-0 w-full sm:w-72" : "left-0 w-full sm:w-72"
          }`}
        >
          <div className="space-y-0.5">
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
                  className={`flex w-full items-center justify-between gap-2.5 rounded-xl px-2.5 py-2 text-left text-[13px] transition-colors cursor-pointer ${
                    active
                      ? "bg-blue-50/90 text-blue-700 font-semibold"
                      : "text-slate-700 hover:bg-slate-50 font-medium"
                  }`}
                >
                  <span className="flex items-center gap-2.5 min-w-0">
                    {opt.icon && (
                      <span
                        className={`flex size-7 shrink-0 items-center justify-center rounded-lg border ${
                          active
                            ? "border-blue-200 bg-white text-blue-600"
                            : opt.iconWrapCls || "border-slate-200/80 bg-slate-50 text-slate-500"
                        }`}
                      >
                        {opt.icon}
                      </span>
                    )}
                    <span className="truncate">{opt.label}</span>
                  </span>

                  <span className="flex items-center gap-2 shrink-0">
                    {opt.count !== undefined && (
                      <span
                        className={`min-w-[24px] text-center rounded-full px-2 py-0.5 text-[11px] font-bold tabular-nums ${
                          active
                            ? "bg-blue-600 text-white"
                            : opt.count > 0
                              ? "bg-slate-100 text-slate-700"
                              : "bg-slate-50 text-slate-400"
                        }`}
                      >
                        {opt.count}
                      </span>
                    )}
                    {active && <SvgIcon name="check" className="size-4 text-blue-600" />}
                  </span>
                </button>
              )
            })}
          </div>
        </div>
      )}
    </div>
  )
}

interface TargetTypeMeta {
  label: string
  badgeCls: string
  icon: ReactNode
}

const TARGET_TYPE_META: Record<string, TargetTypeMeta> = {
  APPLICATION: {
    label: "Người dùng",
    badgeCls: "bg-slate-100 text-slate-700 border-slate-200",
    icon: <SvgIcon name="user" className="size-3.5" />,
  },
  JOB: {
    label: "Tin tuyển dụng",
    badgeCls: "bg-sky-50/80 text-sky-700 border-sky-200/70",
    icon: <SvgIcon name="briefcase" className="size-3.5" />,
  },
  POST: {
    label: "Bài viết",
    badgeCls: "bg-indigo-50/80 text-indigo-700 border-indigo-200/70",
    icon: <SvgIcon name="fileText" className="size-3.5" />,
  },
  COMMENT: {
    label: "Bình luận",
    badgeCls: "bg-violet-50/80 text-violet-700 border-violet-200/70",
    icon: <SvgIcon name="messageSquare" className="size-3.5" />,
  },
  USER: {
    label: "Người dùng",
    badgeCls: "bg-slate-100 text-slate-700 border-slate-200",
    icon: <SvgIcon name="user" className="size-3.5" />,
  },
  REVIEW: {
    label: "Đánh giá",
    badgeCls: "bg-amber-50/80 text-amber-800 border-amber-200/70",
    icon: <SvgIcon name="star" className="size-3.5" />,
  },
}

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
      return ["Gỡ/ẩn đánh giá vi phạm", "Cảnh cáo người đánh giá"]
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

function StatusBadge({
  status,
  compact = false,
}: {
  status?: BackendReportStatus | string | null
  compact?: boolean
}) {
  const norm = normalizeReportStatus(status ?? "PENDING")
  const cfg = STATUS_STYLE[norm] || {
    label: String(status ?? "PENDING"),
    pillCls: "bg-slate-100 text-slate-700 border-slate-200",
    dotCls: "bg-slate-400",
  }

  return (
    <span
      className={`inline-flex items-center gap-1.5 rounded-full border font-semibold whitespace-nowrap ${
        compact ? "px-2.5 py-0.5 text-[11.5px]" : "px-2.5 py-1 text-xs"
      } ${cfg.pillCls}`}
    >
      <span
        className={`size-1.5 rounded-full ${cfg.dotCls} ${cfg.pulse ? "animate-pulse" : ""}`}
      />
      {cfg.label}
    </span>
  )
}

export default function Reports() {
  const [reports, setReports] = useState<ReportItemDto[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState("")
  const [statusTab, setStatusTab] = useState<string>("PENDING")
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
  const [previewEvidenceUrl, setPreviewEvidenceUrl] = useState<string | null>(null)
  const [confirmSubmitOpen, setConfirmSubmitOpen] = useState(false)

  useEffect(() => {
    if (!toast) return
    const timer = setTimeout(() => setToast(null), 4000)
    return () => clearTimeout(timer)
  }, [toast])

  const loadData = async () => {
    setLoading(true)
    setError("")
    try {
      const res = await reportsApi.getReports({ limit: 50 })
      const items = res.items || []
      setReports(items)
      mactions.fetchReports()
    } catch (err) {
      setError(getErrorMessage(err) || "Không thể tải dữ liệu báo cáo từ máy chủ.")
    } finally {
      setLoading(false)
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
      unsub()
      clearInterval(timer)
    }
  }, [])

  const stats = useMemo(() => {
    let pending = 0
    let resolved = 0
    let rejected = 0
    for (const r of reports) {
      const s = normalizeReportStatus(r.status)
      if (s === "PENDING") pending += 1
      else if (s === "RESOLVED") resolved += 1
      else if (s === "REJECTED") rejected += 1
    }
    return { total: reports.length, pending, resolved, rejected }
  }, [reports])

  const targetCounts = useMemo(() => {
    const base = reports.filter((r) => {
      const s = normalizeReportStatus(r.status)
      if (statusTab === "PENDING") return s === "PENDING"
      if (statusTab === "RESOLVED") return s === "RESOLVED"
      if (statusTab === "REJECTED") return s === "REJECTED"
      return true
    })
    const counts: Record<string, number> = {
      ALL: base.length,
      JOB: 0,
      POST: 0,
      COMMENT: 0,
      USER: 0,
    }
    for (const r of base) {
      const t = normalizeReportTargetType(r.targetType)
      const bucket = t === "APPLICATION" ? "USER" : t
      counts[bucket] = (counts[bucket] || 0) + 1
    }
    return counts
  }, [reports, statusTab])

  const list = useMemo(() => {
    const filtered = reports.filter((r) => {
      const status = normalizeReportStatus(r.status)
      if (statusTab) {
        if (statusTab === "PENDING" && status !== "PENDING") return false
        if (statusTab === "RESOLVED" && status !== "RESOLVED") return false
        if (statusTab === "REJECTED" && status !== "REJECTED") return false
      }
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

    return [...filtered].sort((a, b) => {
      const aPending = normalizeReportStatus(a.status) === "PENDING"
      const bPending = normalizeReportStatus(b.status) === "PENDING"
      if (!statusTab && aPending !== bPending) {
        return aPending ? -1 : 1
      }
      const timeA = a.createdAtUtc ? new Date(a.createdAtUtc).getTime() : 0
      const timeB = b.createdAtUtc ? new Date(b.createdAtUtc).getTime() : 0
      if (timeA !== timeB) return timeA - timeB
      return a.id - b.id
    })
  }, [reports, statusTab, targetFilter, q])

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

  // Nạp chi tiết đơn ứng tuyển khi mở modal báo cáo APPLICATION
  useEffect(() => {
    if (cur && normalizeReportTargetType(cur.targetType) === "APPLICATION") {
      setLoadingApplication(true)
      setApplicationDetail(null)
      reportsApi
        .getReportById(cur.id)
        .then((res) => setApplicationDetail(res.applicationDetail ?? null))
        .catch(() => setApplicationDetail(null))
        .finally(() => setLoadingApplication(false))
    } else {
      setApplicationDetail(null)
      setLoadingApplication(false)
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

  const statusTabs = [
    { key: "PENDING", label: "Chờ xử lý", count: stats.pending, dot: "bg-amber-500" },
    { key: "RESOLVED", label: "Đã xử lý", count: stats.resolved, dot: "bg-emerald-500" },
    { key: "REJECTED", label: "Đã từ chối", count: stats.rejected, dot: "bg-rose-500" },
    { key: "", label: "Tất cả", count: stats.total, dot: null },
  ]

  const curStatusNorm = cur ? normalizeReportStatus(cur.status) : "PENDING"
  const curIsPending = curStatusNorm === "PENDING"
  const curTypeMeta = TARGET_TYPE_META[curTargetType] || {
    label: curTargetType,
    badgeCls: "bg-slate-100 text-slate-700 border-slate-200",
    icon: <SvgIcon name="fileText" className="size-3.5" />,
  }
  const curReporterDisplay = cur
    ? cur.reporterName || (cur.reporterEmail ? cur.reporterEmail.split("@")[0] : cur.reporterId)
    : ""
  const curResInfo = cur && !curIsPending ? getReportResolutionDetails(cur, postDetail) : null

  return (
    <ManagerShell
      active="reports"
      title="Báo cáo vi phạm"
      intro="Rà soát danh sách báo cáo vi phạm theo thứ tự tiếp nhận, bấm Xem chi tiết để đối chiếu bằng chứng và xử lý."
      bgClass="bg-[#f8fafc]"
      compactHeader
      action={
        <div className="flex items-center gap-2">
          <div className="hidden sm:inline-flex items-center gap-2 rounded-full border border-slate-200 bg-white px-3 py-1.5 text-xs font-medium text-slate-600 shadow-2xs">
            <span
              className={`size-2 rounded-full ${
                stats.pending > 0 ? "bg-amber-500 animate-pulse" : "bg-emerald-500"
              }`}
            />
            {stats.pending > 0 ? (
              <span>
                <strong className="font-bold text-slate-900 tabular-nums">{stats.pending}</strong>{" "}
                chờ xử lý
              </span>
            ) : (
              <span>Không có báo cáo tồn đọng</span>
            )}
          </div>
          <button
            type="button"
            onClick={() => void loadData()}
            disabled={loading}
            className="inline-flex items-center gap-1.5 rounded-xl border border-slate-200 bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 hover:bg-slate-50 hover:text-slate-900 disabled:opacity-60 transition cursor-pointer shadow-2xs"
            title="Tải lại danh sách báo cáo"
          >
            <SvgIcon name="refresh" className={`size-3.5 ${loading ? "animate-spin" : ""}`} />
            <span className="hidden sm:inline">Làm mới</span>
          </button>
        </div>
      }
    >
      {/* Thông báo nổi kết quả xử lý */}
      {toast && (
        <div className="fixed top-5 right-5 z-[100] w-full max-w-sm pointer-events-auto animate-in fade-in slide-in-from-top-2 duration-200">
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

      <div className="space-y-4">
        {/* Thanh lọc gọn gàng 2 hàng */}
        <div className="rounded-2xl border border-slate-200/85 bg-white shadow-2xs">
          <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-100 px-4 py-3">
            <div
              role="tablist"
              aria-label="Lọc theo trạng thái báo cáo"
              className="flex flex-wrap items-center gap-1.5"
            >
              {statusTabs.map((tab) => {
                const active = statusTab === tab.key
                return (
                  <button
                    key={tab.key}
                    type="button"
                    role="tab"
                    aria-selected={active}
                    onClick={() => setStatusTab(tab.key)}
                    className={`inline-flex items-center gap-2 rounded-full px-3.5 py-1.5 text-xs font-semibold transition cursor-pointer ${
                      active
                        ? "bg-navy text-white shadow-2xs"
                        : "bg-slate-100/80 text-slate-600 hover:bg-slate-200/70 hover:text-slate-900"
                    }`}
                  >
                    {tab.dot && !active && <span className={`size-1.5 rounded-full ${tab.dot}`} />}
                    <span>{tab.label}</span>
                    <span
                      className={`rounded-full px-1.5 py-0.5 text-[11px] font-bold tabular-nums ${
                        active ? "bg-white/20 text-white" : "bg-white text-slate-700"
                      }`}
                    >
                      {tab.count}
                    </span>
                  </button>
                )
              })}
            </div>

            <div className="flex items-center gap-2 text-xs text-slate-500">
              <span>
                Đang hiển thị{" "}
                <strong className="font-semibold text-slate-900 tabular-nums">{list.length}</strong>{" "}
                báo cáo
              </span>
              {(targetFilter || q) && (
                <button
                  type="button"
                  onClick={() => {
                    setTargetFilter("")
                    setQ("")
                  }}
                  className="inline-flex items-center gap-1 rounded-lg px-2 py-1 font-semibold text-blue-600 hover:bg-blue-50 transition cursor-pointer"
                >
                  <SvgIcon name="x" className="size-3" />
                  <span>Đặt lại</span>
                </button>
              )}
            </div>
          </div>

          <div className="flex flex-col sm:flex-row items-stretch sm:items-center gap-2.5 px-4 py-3">
            <div className="relative flex-1">
              <div className="pointer-events-none absolute inset-y-0 left-0 flex items-center pl-3.5 text-slate-400">
                <SvgIcon name="search" className="size-4" />
              </div>
              <input
                type="text"
                aria-label="Tìm kiếm báo cáo"
                placeholder="Tìm theo mã #ID, tiêu đề đối tượng, lý do hoặc người báo cáo..."
                value={q}
                onChange={(e) => setQ(e.target.value)}
                className="h-10 w-full rounded-xl border border-slate-200 bg-slate-50/60 pl-10 pr-9 text-sm text-slate-900 placeholder:text-slate-400 focus:border-blue-500 focus:bg-white focus:outline-none focus:ring-2 focus:ring-blue-500/15 transition"
              />
              {q && (
                <button
                  type="button"
                  onClick={() => setQ("")}
                  className="absolute inset-y-0 right-0 flex items-center pr-3 text-slate-400 hover:text-slate-700 cursor-pointer"
                  aria-label="Xóa tìm kiếm"
                >
                  <SvgIcon name="x" className="size-3.5" />
                </button>
              )}
            </div>

            <div className="sm:w-72 shrink-0">
              <CustomDropdown
                value={targetFilter}
                onChange={setTargetFilter}
                ariaLabel="Lọc theo loại đối tượng"
                options={[
                  {
                    value: "",
                    label: "Tất cả loại đối tượng",
                    count: targetCounts.ALL,
                    icon: <SvgIcon name="layoutGrid" className="size-3.5" />,
                  },
                  {
                    value: "JOB",
                    label: "Tin tuyển dụng",
                    count: targetCounts.JOB,
                    icon: TARGET_TYPE_META.JOB.icon,
                    iconWrapCls: TARGET_TYPE_META.JOB.badgeCls,
                  },
                  {
                    value: "POST",
                    label: "Bài viết",
                    count: targetCounts.POST,
                    icon: TARGET_TYPE_META.POST.icon,
                    iconWrapCls: TARGET_TYPE_META.POST.badgeCls,
                  },
                  {
                    value: "COMMENT",
                    label: "Bình luận",
                    count: targetCounts.COMMENT,
                    icon: TARGET_TYPE_META.COMMENT.icon,
                    iconWrapCls: TARGET_TYPE_META.COMMENT.badgeCls,
                  },
                  {
                    value: "USER",
                    label: "Người dùng",
                    count: targetCounts.USER,
                    icon: TARGET_TYPE_META.USER.icon,
                    iconWrapCls: TARGET_TYPE_META.USER.badgeCls,
                  },
                ]}
              />
            </div>
          </div>
        </div>

        {/* Danh sách báo cáo dạng hàng ngang gọn gàng */}
        {loading && reports.length === 0 ? (
          <div className="rounded-2xl border border-slate-200/85 bg-white py-16 text-center shadow-2xs">
            <div className="inline-block size-8 animate-spin rounded-full border-3 border-blue-600 border-t-transparent" />
            <p className="mt-3 text-sm font-medium text-slate-500">Đang tải danh sách báo cáo...</p>
          </div>
        ) : error ? (
          <div className="rounded-2xl border border-rose-200 bg-white p-8 text-center shadow-2xs">
            <p className="text-sm font-semibold text-rose-700">{error}</p>
            <button
              type="button"
              onClick={() => void loadData()}
              className="mt-3 rounded-xl bg-blue-600 px-4 py-2 text-xs font-semibold text-white hover:bg-blue-700 transition cursor-pointer"
            >
              Thử tải lại
            </button>
          </div>
        ) : list.length === 0 ? (
          <div className="rounded-2xl border border-slate-200/85 bg-white p-6 shadow-2xs">
            <Empty
              title="Không có báo cáo phù hợp"
              text={
                q || targetFilter
                  ? "Không tìm thấy báo cáo nào khớp với từ khóa hoặc bộ lọc hiện tại."
                  : "Hiện chưa có báo cáo nào trong mục trạng thái này."
              }
              href="/manager/reports"
              cta="Xem tất cả báo cáo"
            />
          </div>
        ) : (
          <div className="rounded-2xl border border-slate-200/85 bg-white shadow-2xs overflow-hidden">
            {/* Tiêu đề cột (Desktop) */}
            <div className="hidden lg:grid lg:grid-cols-[minmax(0,1.4fr)_minmax(0,1.3fr)_210px_130px_148px] items-center gap-4 border-b border-slate-100 bg-slate-50/70 px-5 py-3 text-[11px] font-bold uppercase tracking-wider text-slate-500">
              <span>Đối tượng bị báo cáo</span>
              <span>Lý do vi phạm</span>
              <span>Người gửi &amp; Thời gian</span>
              <span>Trạng thái</span>
              <span className="text-right">Thao tác</span>
            </div>

            {/* Các dòng báo cáo ngang */}
            <div className="divide-y divide-slate-100">
              {list.map((r) => {
                const type = normalizeReportTargetType(r.targetType)
                const status = normalizeReportStatus(r.status)
                const isPending = status === "PENDING"
                const typeMeta = TARGET_TYPE_META[type] || {
                  label: type,
                  badgeCls: "bg-slate-100 text-slate-700 border-slate-200",
                  icon: <SvgIcon name="fileText" className="size-3.5" />,
                }
                const cleanTitle = stripHtml(r.targetTitle)
                const headline =
                  type === "COMMENT"
                    ? cleanTitle && cleanTitle !== "Bình luận"
                      ? `"${cleanTitle}"`
                      : "Bình luận bị báo cáo"
                    : cleanTitle || `${typeMeta.label} #${r.targetId}`
                const reporterDisplay =
                  r.reporterName ||
                  (r.reporterEmail ? r.reporterEmail.split("@")[0] : r.reporterId)
                const resInfo = !isPending ? getReportResolutionDetails(r) : null

                return (
                  <div
                    key={r.id}
                    onClick={() => openDetail(r)}
                    className="group grid grid-cols-1 lg:grid-cols-[minmax(0,1.4fr)_minmax(0,1.3fr)_210px_130px_148px] items-start lg:items-center gap-3 lg:gap-4 px-5 py-4 hover:bg-slate-50/80 transition-colors cursor-pointer"
                  >
                    {/* Cột 1: Đối tượng bị báo cáo */}
                    <div className="min-w-0">
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="font-mono text-[11px] font-bold text-slate-400">
                          #{r.id}
                        </span>
                        <span
                          className={`inline-flex items-center gap-1 rounded-md border px-2 py-0.5 text-[11px] font-semibold ${typeMeta.badgeCls}`}
                        >
                          {typeMeta.icon}
                          <span>{typeMeta.label}</span>
                        </span>
                        <span className="lg:hidden ml-auto">
                          <StatusBadge status={status} compact />
                        </span>
                      </div>
                      <h3 className="mt-1.5 text-sm font-bold text-slate-900 group-hover:text-blue-700 transition-colors line-clamp-2 leading-snug">
                        {headline}
                      </h3>
                    </div>

                    {/* Cột 2: Lý do vi phạm (& tóm tắt kết quả nếu đã xử lý) */}
                    <div className="min-w-0">
                      <p className="text-[13px] text-slate-700 line-clamp-2 leading-relaxed">
                        {r.reason}
                      </p>
                      <div className="mt-1 flex flex-wrap items-center gap-2">
                        {r.evidenceImageUrls && r.evidenceImageUrls.length > 0 && (
                          <span className="inline-flex items-center gap-1 rounded-md border border-slate-200 bg-slate-50 px-1.5 py-0.5 text-[11px] font-semibold text-slate-600">
                            <SvgIcon name="image" className="size-3 text-blue-600" />
                            <span>{r.evidenceImageUrls.length} ảnh bằng chứng</span>
                          </span>
                        )}
                        {resInfo && (
                          <span
                            className={`text-[11.5px] font-semibold truncate ${
                              resInfo.isRejected ? "text-rose-600" : "text-emerald-700"
                            }`}
                          >
                            {resInfo.isRejected ? "Từ chối" : resInfo.actionLabel}
                          </span>
                        )}
                      </div>
                    </div>

                    {/* Cột 3: Người gửi & Thời gian */}
                    <div className="flex items-center gap-2.5 min-w-0">
                      <span className="hidden sm:flex size-8 shrink-0 items-center justify-center rounded-lg bg-slate-100 text-[11px] font-bold text-navy border border-slate-200/80">
                        {initials(reporterDisplay)}
                      </span>
                      <div className="min-w-0">
                        <p className="text-xs font-semibold text-slate-800 truncate">
                          {reporterDisplay}
                        </p>
                        <p className="mt-0.5 text-[11.5px] text-slate-400 tabular-nums">
                          {formatReportDateTime(r.createdAtUtc)}
                        </p>
                      </div>
                    </div>

                    {/* Cột 4: Trạng thái (Desktop) */}
                    <div className="hidden lg:flex items-center">
                      <StatusBadge status={status} compact />
                    </div>

                    {/* Cột 5: Nút Xem chi tiết / Xử lý */}
                    <div className="flex items-center justify-end pt-1 lg:pt-0">
                      <button
                        type="button"
                        onClick={(e) => {
                          e.stopPropagation()
                          openDetail(r)
                        }}
                        className={`inline-flex items-center gap-1.5 rounded-xl px-3.5 py-2 text-xs font-semibold transition cursor-pointer whitespace-nowrap ${
                          isPending
                            ? "bg-blue-600 text-white hover:bg-blue-700 shadow-2xs"
                            : "border border-slate-200 bg-white text-slate-700 hover:bg-slate-50 hover:text-slate-900"
                        }`}
                      >
                        {isPending ? (
                          <>
                            <span>Xem &amp; xử lý</span>
                            <SvgIcon name="arrowRight" className="size-3.5" />
                          </>
                        ) : (
                          <>
                            <SvgIcon name="eye" className="size-3.5 text-slate-400" />
                            <span>Xem chi tiết</span>
                          </>
                        )}
                      </button>
                    </div>
                  </div>
                )
              })}
            </div>
          </div>
        )}
      </div>

      {/* Modal Chi tiết & Xử lý (chỉ mở khi bấm vào báo cáo / Xem chi tiết) */}
      {cur && (
        <Modal
          title="Chi tiết báo cáo vi phạm"
          onClose={closeDetail}
          className="max-w-3xl"
        >
          <div className="space-y-5">
            {/* 1. Đầu mục báo cáo */}
            <div className="flex flex-wrap items-start justify-between gap-3 border-b border-slate-100 pb-4">
              <div className="min-w-0 flex-1">
                <div className="flex flex-wrap items-center gap-2">
                  <span className="rounded-md border border-slate-200 bg-slate-50 px-2 py-0.5 font-mono text-xs font-bold text-slate-700">
                    #{cur.id}
                  </span>
                  <span
                    className={`inline-flex items-center gap-1.5 rounded-md border px-2 py-0.5 text-xs font-semibold ${curTypeMeta.badgeCls}`}
                  >
                    {curTypeMeta.icon}
                    <span>{curTypeMeta.label}</span>
                  </span>
                  <StatusBadge status={cur.status} compact />
                  <span className="inline-flex items-center gap-1 text-xs text-slate-400">
                    <SvgIcon name="clock" className="size-3.5" />
                    <span>{formatReportDateTime(cur.createdAtUtc)}</span>
                  </span>
                </div>

                <h3 className="mt-2.5 font-display text-base sm:text-lg font-bold text-navy leading-snug">
                  {curTargetType === "COMMENT"
                    ? "Bình luận bị báo cáo"
                    : stripHtml(cur.targetTitle) || `${curTypeMeta.label} #${cur.targetId}`}
                </h3>
              </div>

              {curLink && (
                <a
                  href={curLink.url}
                  target="_blank"
                  rel="noopener noreferrer"
                  className="inline-flex items-center gap-1.5 rounded-xl border border-slate-200 bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 hover:border-blue-300 hover:text-blue-700 transition shrink-0"
                >
                  <span>{curLink.label}</span>
                  <SvgIcon name="externalLink" className="size-3.5" />
                </a>
              )}
            </div>

            {/* 2. Lý do phản ánh & Người báo cáo */}
            <div className="grid grid-cols-1 md:grid-cols-12 gap-3.5">
              <div className="md:col-span-8 rounded-xl border border-slate-200/80 border-l-4 border-l-amber-400 bg-slate-50/70 p-4">
                <div className="flex items-center gap-1.5 text-[11px] font-bold uppercase tracking-wider text-slate-500">
                  <SvgIcon name="flag" className="size-3.5 text-amber-600" />
                  <span>Lý do vi phạm được phản ánh</span>
                </div>
                <p className="mt-2 text-sm font-medium text-slate-900 whitespace-pre-wrap leading-relaxed">
                  {cur.reason}
                </p>
              </div>

              <div className="md:col-span-4 rounded-xl border border-slate-200/80 bg-white p-4 flex flex-col justify-between gap-2.5">
                <p className="text-[11px] font-bold uppercase tracking-wider text-slate-400">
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
              <div className="flex items-center justify-between gap-2">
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
                  Báo cáo này được gửi trước khi áp dụng quy định bắt buộc ảnh bằng chứng.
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
                        {applicationDetail.candidateAvatarUrl ? (
                          <img
                            src={applicationDetail.candidateAvatarUrl}
                            alt={applicationDetail.candidateName}
                            className="size-11 rounded-xl object-cover border border-slate-200 shrink-0"
                          />
                        ) : (
                          <span className="flex size-11 shrink-0 items-center justify-center rounded-xl bg-blue-50 text-sm font-bold text-blue-700 border border-blue-100">
                            {initials(
                              applicationDetail.candidateName || applicationDetail.candidateId,
                            )}
                          </span>
                        )}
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
                          href={`/#/job/${applicationDetail.jobId}`}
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
                      {curTypeMeta.label} · Mã #{cur.targetId}
                    </p>
                    <p className="mt-0.5 text-sm font-semibold text-slate-900">
                      {stripHtml(cur.targetTitle) || `${curTypeMeta.label} #${cur.targetId}`}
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
                    <StatusBadge status={cur.status} compact />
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
                        fullWidthMenu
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

                  <div className="flex items-center justify-end gap-2.5 pt-2 border-t border-slate-100">
                    <button
                      type="button"
                      onClick={closeDetail}
                      disabled={submitting}
                      className="rounded-xl border border-slate-200 px-4 py-2 text-xs font-semibold text-slate-600 hover:bg-slate-50 transition cursor-pointer"
                    >
                      Hủy bỏ
                    </button>
                    <button
                      type="button"
                      onClick={requestSubmitConfirm}
                      disabled={submitting}
                      className={`inline-flex items-center gap-2 rounded-xl px-5 py-2 text-xs font-semibold text-white shadow-xs disabled:opacity-50 transition cursor-pointer ${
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
          subtitle={cur.targetTitle || `${curTypeMeta.label} #${cur.targetId}`}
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
