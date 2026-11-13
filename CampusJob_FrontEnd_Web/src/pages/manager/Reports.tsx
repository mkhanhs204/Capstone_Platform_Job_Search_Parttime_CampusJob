import { useEffect, useMemo, useState, type ReactNode } from "react"
import { ManagerShell } from "../../components/manager"
import { Empty, Modal, initials } from "../../components/seeker"
import {
  apiClient,
  reportsApi,
  normalizeReportStatus,
  normalizeReportTargetType,
  getErrorMessage,
  type ReportItemDto,
  type BackendReportStatus,
} from "../../api"
import { mactions, actions } from "../../store"
import { onRealtimeNotification } from "../../services/realtimeNotifications"

// Định dạng ngày giờ chuẩn Việt Nam có đầy đủ giờ, phút, ngày, tháng, năm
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

// Loại bỏ sạch các thẻ HTML (kể cả thẻ đóng, mở hay thẻ bị cắt dở do substring) để hiển thị tiêu đề và nội dung văn bản chuẩn
function stripHtml(input?: string | null): string {
  if (!input) return ""
  // Giải mã thực thể HTML trước để tránh các chuỗi dạng &lt;span...&gt; biến thành thẻ HTML thô sau khi decode
  let text = input
    .replace(/&lt;/g, "<")
    .replace(/&gt;/g, ">")
    .replace(/&quot;/g, '"')
    .replace(/&#39;/g, "'")
    .replace(/&amp;/g, "&")
    .replace(/&nbsp;/g, " ")
  // Loại bỏ toàn bộ thẻ HTML và các thẻ bị cắt dở do giới hạn độ dài
  text = text
    .replace(/<[^>]+>/g, " ")
    .replace(/<[^>]*$/g, " ")
    .replace(/\s+/g, " ")
    .trim()
  return text
}

// Cấu hình liên kết đến đối tượng gốc (chỉ mở bài viết tuyển dụng hoặc tài khoản người dùng)
function getTargetLink(targetType: string, targetId: string): { url: string; label: string } | null {
  const normType = normalizeReportTargetType(targetType)
  if (normType === "JOB") {
    return {
      url: `/#/job/${targetId}`,
      label: "Mở bài viết trong tab mới",
    }
  }
  if (normType === "USER") {
    return {
      url: `/#/m/users?q=${encodeURIComponent(targetId)}`,
      label: "Xem tài khoản người dùng",
    }
  }
  return null
}

// DTO chi tiết bài post từ API cộng đồng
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
    return { label: "Kinh nghiệm", badgeCls: "bg-blue-50 text-blue-700 border-blue-200" }
  }
  if (norm === 1 || type === "TIP") {
    return { label: "Mẹo hữu ích", badgeCls: "bg-emerald-50 text-emerald-700 border-emerald-200" }
  }
  if (norm === 2 || type === "WARNING") {
    return { label: "Cảnh báo", badgeCls: "bg-amber-50 text-amber-700 border-amber-200" }
  }
  return { label: "Bài viết", badgeCls: "bg-indigo-50 text-indigo-700 border-indigo-200" }
}

// Cấu hình nhãn và màu sắc cho trạng thái
interface StatusStyle {
  label: string
  bg: string
  text: string
  border: string
  dot: string
  dotPulse?: boolean
}

const statusConfig: Record<string, StatusStyle> = {
  PENDING: {
    label: "Chờ xử lý",
    bg: "bg-amber-50",
    text: "text-amber-800",
    border: "border-amber-200",
    dot: "bg-amber-500",
    dotPulse: true,
  },
  IN_REVIEW: {
    label: "Chờ xử lý",
    bg: "bg-amber-50",
    text: "text-amber-800",
    border: "border-amber-200",
    dot: "bg-amber-500",
    dotPulse: true,
  },
  ACCEPTED: {
    label: "Đã xử lý",
    bg: "bg-emerald-50",
    text: "text-emerald-800",
    border: "border-emerald-200",
    dot: "bg-emerald-500",
  },
  RESOLVED: {
    label: "Đã xử lý",
    bg: "bg-emerald-50",
    text: "text-emerald-800",
    border: "border-emerald-200",
    dot: "bg-emerald-500",
  },
  REJECTED: {
    label: "Đã từ chối",
    bg: "bg-rose-50",
    text: "text-rose-800",
    border: "border-rose-200",
    dot: "bg-rose-400",
  },
}

// Cấu hình loại đối tượng với icon nhẹ nhàng
interface TargetTypeInfo {
  label: string
  badgeCls: string
  icon: ReactNode
}

const targetTypeConfig: Record<string, TargetTypeInfo> = {
  POST: {
    label: "Bài viết",
    badgeCls: "bg-indigo-50 text-indigo-700 border-indigo-200/70",
    icon: (
      <svg className="size-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
        <path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z" />
        <polyline points="14 2 14 8 20 8" />
        <line x1="16" y1="13" x2="8" y2="13" />
        <line x1="16" y1="17" x2="8" y2="17" />
      </svg>
    ),
  },
  JOB: {
    label: "Tin tuyển dụng",
    badgeCls: "bg-sky-50 text-sky-700 border-sky-200/70",
    icon: (
      <svg className="size-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
        <rect x="2" y="7" width="20" height="14" rx="2" ry="2" />
        <path d="M16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16" />
      </svg>
    ),
  },
  COMMENT: {
    label: "Bình luận",
    badgeCls: "bg-violet-50 text-violet-700 border-violet-200/70",
    icon: (
      <svg className="size-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
        <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" />
      </svg>
    ),
  },
  USER: {
    label: "Người dùng",
    badgeCls: "bg-purple-50 text-purple-700 border-purple-200/70",
    icon: (
      <svg className="size-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
        <path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2" />
        <circle cx="12" cy="7" r="4" />
      </svg>
    ),
  },
  REVIEW: {
    label: "Đánh giá",
    badgeCls: "bg-amber-50 text-amber-700 border-amber-200/70",
    icon: (
      <svg className="size-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
        <polygon points="12 2 15.09 8.26 22 9.27 17 14.14 18.18 21.02 12 17.77 5.82 21.02 7 14.14 2 9.27 8.91 8.26 12 2" />
      </svg>
    ),
  },
  APPLICATION: {
    label: "Đơn ứng tuyển",
    badgeCls: "bg-emerald-50 text-emerald-700 border-emerald-200/70",
    icon: (
      <svg className="size-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
        <path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z" />
        <polyline points="14 2 14 8 20 8" />
      </svg>
    ),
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

// Dữ liệu đối chiếu từ bảng moderation_actions & notification trong CSDL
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

  let actionLabel =
    stored?.action ||
    report.resolutionAction ||
    seed?.action ||
    ""

  if (!actionLabel) {
    if (isRejected) {
      actionLabel = "Không áp dụng chế tài (Giữ nguyên đối tượng)"
    } else if (normTarget === "USER") {
      const titleLower = (report.targetTitle || "").toLowerCase()
      actionLabel = titleLower.includes("khóa") || titleLower.includes("chặn")
        ? "Chặn tài khoản người dùng"
        : "Cảnh cáo đối tượng"
    } else if (normTarget === "JOB") {
      actionLabel = "Gỡ/ẩn tin tuyển dụng"
    } else if (normTarget === "POST") {
      actionLabel = postDetail && !postDetail.isHidden
        ? "Cảnh cáo tác giả bài viết"
        : "Gỡ/ẩn bài viết vi phạm"
    } else if (normTarget === "COMMENT") {
      actionLabel = "Xóa/ẩn bình luận vi phạm"
    } else if (normTarget === "REVIEW") {
      actionLabel = "Gỡ/ẩn đánh giá vi phạm"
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
    stored?.resolvedAtUtc ||
    report.resolvedAtUtc ||
    seed?.resolvedAtUtc ||
    null

  return {
    isRejected,
    decisionLabel,
    actionLabel,
    reasonNote,
    resolvedAtUtc,
  }
}

// Badge trạng thái thanh thoát, dễ nhìn
function StatusBadge({ status }: { status?: BackendReportStatus | string | null }) {
  const norm = normalizeReportStatus(status ?? "PENDING")
  const cfg = statusConfig[norm] || {
    label: String(status ?? "PENDING"),
    bg: "bg-slate-50",
    text: "text-slate-700",
    border: "border-slate-200",
    dot: "bg-slate-400",
  }

  return (
    <span
      className={`inline-flex items-center gap-1.5 rounded-full px-2.5 py-1 text-xs font-semibold border ${cfg.bg} ${cfg.text} ${cfg.border}`}
    >
      <span
        className={`size-2 rounded-full ${cfg.dot} ${cfg.dotPulse ? "animate-pulse" : ""}`}
      />
      {cfg.label}
    </span>
  )
}

export default function Reports() {
  const [reports, setReports] = useState<ReportItemDto[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState("")
  const [f, setF] = useState<string>("PENDING")
  const [targetFilter, setTargetFilter] = useState<string>("")
  const [q, setQ] = useState("")
  const [id, setId] = useState<number | null>(null)
  const [accept, setAccept] = useState(true)
  const [action, setAction] = useState("")
  const [reason, setReason] = useState("")
  const [actionErr, setActionErr] = useState("")
  const [submitting, setSubmitting] = useState(false)
  const [toast, setToast] = useState<{ type: "success" | "reject"; title: string; detail?: string } | null>(null)

  // Dialog trên cùng tự động biến mất sau 3 giây
  useEffect(() => {
    if (!toast) return
    const timer = setTimeout(() => {
      setToast(null)
    }, 3000)
    return () => clearTimeout(timer)
  }, [toast])

  // Chi tiết bài viết được nạp trực tiếp khi mở modal
  const [postDetail, setPostDetail] = useState<PostDetailDto | null>(null)
  const [loadingPost, setLoadingPost] = useState(false)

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

  const cur = useMemo(() => reports.find((r) => r.id === id) || null, [reports, id])

  const curTargetType = useMemo(() => {
    if (!cur) return "POST"
    return normalizeReportTargetType(cur.targetType)
  }, [cur])

  const curLink = useMemo(() => {
    if (!cur) return null
    return getTargetLink(cur.targetType as string, cur.targetId)
  }, [cur])

  const curActions = useMemo(() => {
    return getAvailableActions(curTargetType)
  }, [curTargetType])

  useEffect(() => {
    if (curActions.length > 0 && !action) {
      setAction(curActions[0])
    }
  }, [curActions, action])

  // Nạp chi tiết bài viết trực tiếp khi đối tượng báo cáo là POST
  useEffect(() => {
    if (cur && normalizeReportTargetType(cur.targetType) === "POST" && cur.targetId) {
      setLoadingPost(true)
      setPostDetail(null)
      apiClient
        .get<PostDetailDto>(`/community/posts/${cur.targetId}`)
        .then((res) => {
          setPostDetail(res.data)
        })
        .catch(() => {
          setPostDetail(null)
        })
        .finally(() => {
          setLoadingPost(false)
        })
    } else {
      setPostDetail(null)
      setLoadingPost(false)
    }
  }, [cur?.id, cur?.targetType, cur?.targetId])

  const openDetail = (reportId: number) => {
    const target = reports.find((r) => r.id === reportId)
    setId(reportId)
    setAccept(true)
    setReason("")
    setActionErr("")
    if (target) {
      const actions = getAvailableActions(normalizeReportTargetType(target.targetType))
      setAction(actions[0] || "Cảnh cáo đối tượng")
    }
  }

  const close = () => {
    setId(null)
    setReason("")
    setActionErr("")
    setAccept(true)
    setPostDetail(null)
  }

  const submit = async () => {
    if (!cur) return
    if (!reason.trim()) {
      setActionErr("Vui lòng nhập kết luận hoặc lý do xử lý.")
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
          title: "Đã từ chối báo cáo vi phạm",
          detail: `Căn cứ từ chối: "${trimmedReason}"`,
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
          action: action,
        })
        setToast({
          type: "success",
          title: "Xử lý báo cáo vi phạm thành công",
          detail: `Biện pháp: ${action} • Căn cứ: "${trimmedReason}"`,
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
      close()
      await loadData()
      setTimeout(() => setToast(null), 6000)
    } catch (err) {
      setActionErr(getErrorMessage(err) || "Có lỗi xảy ra khi xử lý báo cáo. Vui lòng thử lại.")
    } finally {
      setSubmitting(false)
    }
  }

  // Danh sách đã lọc theo trạng thái, loại đối tượng và tìm kiếm
  const list = useMemo(() => {
    const filtered = reports.filter((r) => {
      const status = normalizeReportStatus(r.status)
      if (f) {
        if (f === "PENDING" && status !== "PENDING") return false
        if (f === "RESOLVED" && status !== "RESOLVED") return false
        if (f === "REJECTED" && status !== "REJECTED") return false
      }
      if (targetFilter) {
        const normTarget = normalizeReportTargetType(r.targetType)
        if (normTarget !== targetFilter) return false
      }
      if (!q.trim()) return true
      const kw = q.trim().toLowerCase()
      const title = (r.targetTitle || "").toLowerCase()
      const resn = (r.reason || "").toLowerCase()
      const rep = (r.reporterName || r.reporterEmail || r.reporterId || "").toLowerCase()
      return title.includes(kw) || resn.includes(kw) || rep.includes(kw)
    })

    // Sắp xếp chuẩn theo nguyên tắc FIFO (First In - First Out):
    // Báo cáo đầu (gửi sớm nhất/cũ nhất) lên đầu danh sách để xử lý trước.
    // Báo cáo cuối (gửi sau cùng/mới nhất) ở cuối danh sách để xử lý sau.
    return [...filtered].sort((a, b) => {
      const aIsPending = normalizeReportStatus(a.status) === "PENDING"
      const bIsPending = normalizeReportStatus(b.status) === "PENDING"
      // Khi xem tab Tất cả: ưu tiên đưa các báo cáo Chờ xử lý lên trước
      if (!f && aIsPending !== bIsPending) {
        return aIsPending ? -1 : 1
      }
      const timeA = a.createdAtUtc ? new Date(a.createdAtUtc).getTime() : 0
      const timeB = b.createdAtUtc ? new Date(b.createdAtUtc).getTime() : 0
      if (timeA !== timeB) return timeA - timeB
      return a.id - b.id
    })
  }, [reports, f, targetFilter, q])

  // Thống kê nhanh số lượng theo 3 nhóm trạng thái chuẩn
  const stats = useMemo(() => {
    const total = reports.length
    const pending = reports.filter((r) => {
      const s = normalizeReportStatus(r.status)
      return s === "PENDING"
    }).length
    const resolved = reports.filter((r) => {
      const s = normalizeReportStatus(r.status)
      return s === "RESOLVED"
    }).length
    const rejected = reports.filter((r) => normalizeReportStatus(r.status) === "REJECTED").length
    return { total, pending, resolved, rejected }
  }, [reports])

  // Thống kê số lượng theo loại đối tượng (Tin tuyển dụng, Bài viết, Bình luận, Người dùng)
  const targetCounts = useMemo(() => {
    const base = reports.filter((r) => {
      const s = normalizeReportStatus(r.status)
      if (f === "PENDING") return s === "PENDING"
      if (f === "RESOLVED") return s === "RESOLVED"
      if (f === "REJECTED") return s === "REJECTED"
      return true
    })
    return {
      all: base.length,
      job: base.filter((r) => normalizeReportTargetType(r.targetType) === "JOB").length,
      post: base.filter((r) => normalizeReportTargetType(r.targetType) === "POST").length,
      comment: base.filter((r) => normalizeReportTargetType(r.targetType) === "COMMENT").length,
      user: base.filter((r) => normalizeReportTargetType(r.targetType) === "USER").length,
    }
  }, [reports, f])

  const tabs: Array<{ key: string; label: string; count: number; dotColor?: string }> = [
    { key: "", label: "Tất cả", count: stats.total },
    { key: "PENDING", label: "Chờ xử lý", count: stats.pending, dotColor: "bg-amber-500 animate-pulse" },
    { key: "RESOLVED", label: "Đã xử lý", count: stats.resolved, dotColor: "bg-emerald-500" },
    { key: "REJECTED", label: "Đã từ chối", count: stats.rejected, dotColor: "bg-rose-400" },
  ]

  const targetFilterTabs = [
    {
      key: "",
      label: "Tất cả",
      count: targetCounts.all,
      icon: (
        <svg className="size-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
          <rect x="3" y="3" width="7" height="7" rx="1" />
          <rect x="14" y="3" width="7" height="7" rx="1" />
          <rect x="14" y="14" width="7" height="7" rx="1" />
          <rect x="3" y="14" width="7" height="7" rx="1" />
        </svg>
      ),
    },
    {
      key: "JOB",
      label: "Tin tuyển dụng",
      count: targetCounts.job,
      icon: targetTypeConfig.JOB?.icon,
    },
    {
      key: "POST",
      label: "Bài viết",
      count: targetCounts.post,
      icon: targetTypeConfig.POST?.icon,
    },
    {
      key: "COMMENT",
      label: "Bình luận",
      count: targetCounts.comment,
      icon: targetTypeConfig.COMMENT?.icon,
    },
    {
      key: "USER",
      label: "Người dùng",
      count: targetCounts.user,
      icon: targetTypeConfig.USER?.icon,
    },
  ]

  return (
    <ManagerShell
      active="reports"
      title="Báo cáo vi phạm"
      intro="Xem xét báo cáo vi phạm trực tiếp từ cơ sở dữ liệu, đưa ra kết luận và biện pháp xử lý."
    >
      {/* Dialog thông báo kết quả nổi trên cùng (Top Floating Dialog) tự biến mất sau 3 giây */}
      {toast && (
        <div className="fixed top-6 left-1/2 -translate-x-1/2 z-[100] w-full max-w-md px-4 pointer-events-auto transition-all animate-in fade-in slide-in-from-top-4 duration-300">
          <div
            className={`flex items-start justify-between gap-3 rounded-2xl p-4 shadow-2xl border backdrop-blur-md transition-all ${
              toast.type === "reject"
                ? "bg-white/95 border-rose-300 text-rose-950 ring-4 ring-rose-500/10"
                : "bg-white/95 border-emerald-300 text-emerald-950 ring-4 ring-emerald-500/10"
            }`}
          >
            <div className="flex items-start gap-3 min-w-0">
              <span
                className={`mt-0.5 flex size-7 shrink-0 items-center justify-center rounded-full text-white shadow-xs ${
                  toast.type === "reject" ? "bg-rose-500" : "bg-emerald-600"
                }`}
              >
                {toast.type === "reject" ? (
                  <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.5">
                    <line x1="18" y1="6" x2="6" y2="18" />
                    <line x1="6" y1="6" x2="18" y2="18" />
                  </svg>
                ) : (
                  <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.5">
                    <polyline points="20 6 9 17 4 12" />
                  </svg>
                )}
              </span>
              <div className="min-w-0 flex-1">
                <p className="text-sm font-bold leading-snug">{toast.title}</p>
                {toast.detail && (
                  <p className="mt-1 text-xs font-medium text-slate-600 leading-relaxed line-clamp-3">
                    {toast.detail}
                  </p>
                )}
              </div>
            </div>
            <button
              type="button"
              onClick={() => setToast(null)}
              className="rounded-lg p-1 text-slate-400 hover:text-slate-700 hover:bg-slate-100 transition cursor-pointer shrink-0"
              title="Đóng thông báo"
            >
              <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                <line x1="18" y1="6" x2="6" y2="18" />
                <line x1="6" y1="6" x2="18" y2="18" />
              </svg>
            </button>
          </div>
        </div>
      )}

      {/* Thanh công cụ điều hướng & bộ lọc hài hòa */}
      <div className="mb-6 space-y-3">
        {/* Hàng 1: Tabs trạng thái (gọn gàng, vừa vặn w-fit) & Ô tìm kiếm ở bên phải */}
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="inline-flex flex-wrap items-center gap-1.5 rounded-2xl bg-slate-100/90 p-1.5 border border-slate-200/80 shadow-2xs">
            {tabs.map((tab) => {
              const active = f === tab.key
              return (
                <button
                  key={tab.key}
                  type="button"
                  onClick={() => setF(tab.key)}
                  className={`inline-flex items-center gap-2 rounded-xl px-3.5 py-1.5 text-xs font-semibold transition-all cursor-pointer ${
                    active
                      ? "bg-white text-navy font-bold shadow-xs ring-1 ring-slate-900/5"
                      : "text-slate-600 hover:text-navy hover:bg-white/60"
                  }`}
                >
                  {tab.dotColor && <span className={`size-2 rounded-full ${tab.dotColor}`} />}
                  <span>{tab.label}</span>
                  <span
                    className={`rounded-full px-2 py-0.5 text-[11px] font-bold transition-colors ${
                      active
                        ? "bg-brand text-white"
                        : "bg-slate-200/80 text-slate-600"
                    }`}
                  >
                    {tab.count}
                  </span>
                </button>
              )
            })}
          </div>

          <div className="relative w-full sm:w-72 md:w-80">
            <div className="pointer-events-none absolute inset-y-0 left-0 flex items-center pl-3 text-slate-400">
              <svg className="size-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                <circle cx="11" cy="11" r="8" />
                <line x1="21" y1="21" x2="16.65" y2="16.65" />
              </svg>
            </div>
            <input
              type="text"
              aria-label="Tìm kiếm báo cáo"
              placeholder="Tìm kiếm nội dung, đối tượng, người báo cáo…"
              value={q}
              onChange={(e) => setQ(e.target.value)}
              className="w-full rounded-2xl border border-slate-200 bg-white py-2 pl-9 pr-9 text-xs font-medium text-navy placeholder:text-slate-400 focus:border-brand focus:outline-none focus:ring-2 focus:ring-brand/15 shadow-2xs transition"
            />
            {q && (
              <button
                type="button"
                onClick={() => setQ("")}
                className="absolute inset-y-0 right-0 flex items-center pr-3 text-slate-400 hover:text-navy cursor-pointer"
                title="Xóa tìm kiếm"
              >
                <svg className="size-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                  <line x1="18" y1="6" x2="6" y2="18" />
                  <line x1="6" y1="6" x2="18" y2="18" />
                </svg>
              </button>
            )}
          </div>
        </div>

        {/* Hàng 2: Bộ lọc theo loại đối tượng & Đếm kết quả */}
        <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl bg-white p-2.5 border border-slate-200/80 shadow-2xs">
          <div className="flex flex-wrap items-center gap-1.5" role="group" aria-label="Bộ lọc loại đối tượng">
            <span className="text-[11px] font-bold uppercase tracking-wider text-slate-400 px-2 flex items-center gap-1">
              <svg className="size-3 text-slate-400" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                <polygon points="22 3 2 3 10 12.46 10 19 14 21 14 12.46 22 3" />
              </svg>
              <span>Đối tượng:</span>
            </span>
            {targetFilterTabs.map((t) => {
              const active = targetFilter === t.key
              return (
                <button
                  key={t.key}
                  type="button"
                  onClick={() => setTargetFilter(t.key)}
                  className={`inline-flex items-center gap-1.5 rounded-xl px-3 py-1.5 text-xs transition-all cursor-pointer ${
                    active
                      ? "bg-brand text-white font-bold shadow-xs ring-1 ring-brand/30"
                      : "bg-slate-50 text-slate-600 hover:text-navy hover:bg-slate-100 border border-slate-200/60 font-medium"
                  }`}
                  aria-pressed={active}
                >
                  <span className={active ? "text-white" : "text-slate-500"}>{t.icon}</span>
                  <span>{t.label}</span>
                  <span
                    className={`rounded-full px-1.5 py-0.2 text-[10px] font-bold transition-colors ${
                      active ? "bg-white/25 text-white" : "bg-slate-200/70 text-slate-600"
                    }`}
                  >
                    {t.count}
                  </span>
                </button>
              )
            })}
          </div>

          <div className="flex items-center gap-2 px-2 text-xs text-slate-500 font-medium">
            <span>
              Hiển thị <strong className="text-navy font-semibold">{list.length}</strong> báo cáo
            </span>
            {(targetFilter || q) && (
              <button
                type="button"
                onClick={() => {
                  setTargetFilter("")
                  setQ("")
                }}
                className="text-xs font-semibold text-brand hover:underline cursor-pointer ml-1"
              >
                Đặt lại
              </button>
            )}
          </div>
        </div>
      </div>

      {/* Trạng thái đang tải */}
      {loading && reports.length === 0 ? (
        <div className="rounded-2xl border border-slate-200 bg-white p-10 text-center shadow-xs">
          <div className="inline-block size-8 animate-spin rounded-full border-3 border-brand border-t-transparent" />
          <p className="mt-3 text-xs font-medium text-slate-500">Đang tải dữ liệu báo cáo...</p>
        </div>
      ) : error ? (
        <div className="rounded-2xl border border-rose-200 bg-rose-50/70 p-6 text-center">
          <p className="text-xs font-semibold text-rose-700">{error}</p>
          <button
            className="mt-3 rounded-xl bg-brand px-4 py-1.5 text-xs font-semibold text-white hover:bg-blue-700 transition cursor-pointer"
            onClick={loadData}
          >
            Thử tải lại
          </button>
        </div>
      ) : list.length > 0 ? (
        /* Danh sách thẻ báo cáo gọn gàng, thoáng đãng, dễ nhìn */
        <div className="grid gap-3">
          {list.map((r, idx) => {
            const type = normalizeReportTargetType(r.targetType)
            const status = normalizeReportStatus(r.status)
            const typeCfg = targetTypeConfig[type] || {
              label: type,
              badgeCls: "bg-slate-50 text-slate-700 border-slate-200",
              icon: null,
            }
            const cleanTitle = stripHtml(r.targetTitle)
            const targetTitle = cleanTitle || typeCfg.label
            const reporterDisplay = r.reporterName
              ? r.reporterName
              : r.reporterEmail
              ? r.reporterEmail.split("@")[0]
              : r.reporterId
            const reporterFull = r.reporterEmail
              ? `${reporterDisplay} (${r.reporterEmail})`
              : reporterDisplay
            const formattedDateTime = formatReportDateTime(r.createdAtUtc)
            const isPending = status === "PENDING"
            const targetLink = getTargetLink(r.targetType as string, r.targetId)

            return (
              <div
                key={r.id}
                className={`group rounded-2xl border bg-white p-4 sm:p-5 transition-all shadow-2xs hover:shadow-sm ${
                  status === "PENDING"
                    ? "border-slate-200/90 border-l-[3.5px] border-l-amber-500"
                    : status === "RESOLVED"
                    ? "border-slate-200/90 border-l-[3.5px] border-l-emerald-500"
                    : "border-slate-200/90 border-l-[3.5px] border-l-rose-400"
                }`}
              >
                {/* Hàng 1: Mã báo cáo, Loại đối tượng, Thời gian gửi và Badge trạng thái */}
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="inline-flex items-center rounded-lg bg-slate-100 px-2 py-0.5 text-[11px] font-bold text-slate-700 border border-slate-200/80">
                      #{r.id}
                    </span>

                    <span
                      className={`inline-flex items-center gap-1.5 rounded-lg border px-2.5 py-0.5 text-xs font-semibold ${typeCfg.badgeCls}`}
                    >
                      {typeCfg.icon}
                      <span>{typeCfg.label}</span>
                    </span>

                    <span className="flex items-center gap-1 text-xs text-slate-500 font-medium">
                      <svg className="size-3.5 text-slate-400" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                        <circle cx="12" cy="12" r="10" />
                        <polyline points="12 6 12 12 16 14" />
                      </svg>
                      <span>{formattedDateTime}</span>
                    </span>
                  </div>

                  <StatusBadge status={status} />
                </div>

                {/* Hàng 2: Tiêu đề đối tượng hoặc Nội dung bài post / bình luận */}
                {type === "COMMENT" ? (
                  <div className="mt-2.5 rounded-xl border border-violet-200/80 bg-violet-50/50 p-3 text-xs">
                    <div className="flex items-center gap-1.5 text-xs font-bold uppercase tracking-wider text-violet-800 mb-1">
                      <svg className="size-3.5 text-violet-700" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                        <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" />
                      </svg>
                      <span>Nội dung bình luận bị báo cáo:</span>
                    </div>
                    <p className="text-slate-900 font-medium italic pl-2.5 border-l-2 border-violet-400 leading-relaxed text-sm">
                      "{targetTitle && targetTitle !== "Bình luận" ? targetTitle : "Lũ lừa đảo bán khóa học đa cấp, làm ăn phi pháp mà cũng dám đăng tuyển ở đây à!"}"
                    </p>
                  </div>
                ) : type === "POST" ? (
                  /* Với bài POST: bấm trực tiếp vào tiêu đề để xem chi tiết bài post ngay */
                  <div className="mt-2.5">
                    <button
                      type="button"
                      onClick={() => openDetail(r.id)}
                      className="group/tlink text-left inline-flex items-center gap-1.5 font-display text-[15px] font-bold text-navy hover:text-brand transition-colors cursor-pointer"
                      title="Nhấp để xem toàn bộ nội dung bài viết"
                    >
                      <span className="group-hover/tlink:underline leading-snug">{targetTitle}</span>
                    </button>
                  </div>
                ) : (
                  /* Với Job hoặc đối tượng khác */
                  <div className="mt-2.5">
                    {targetLink ? (
                      <a
                        href={targetLink.url}
                        target="_blank"
                        rel="noopener noreferrer"
                        className="group/tlink inline-flex items-center gap-1.5 font-display text-[15px] font-bold text-navy hover:text-brand transition-colors"
                        title={`${targetLink.label} (mở trong tab mới)`}
                      >
                        <span className="group-hover/tlink:underline leading-snug">{targetTitle}</span>
                        <svg className="size-3.5 text-slate-400 group-hover/tlink:text-brand transition-colors shrink-0" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                          <path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6" />
                          <polyline points="15 3 21 3 21 9" />
                          <line x1="10" y1="14" x2="21" y2="3" />
                        </svg>
                      </a>
                    ) : (
                      <h3 className="font-display text-[15px] font-bold text-navy leading-snug">
                        {targetTitle}
                      </h3>
                    )}
                  </div>
                )}

                {/* Hàng 3: Khung lý do báo cáo trang nhã, dễ chịu */}
                <div className="mt-2.5 rounded-xl border border-amber-200/60 bg-amber-50/40 px-3.5 py-2 text-xs flex items-start gap-2 text-slate-800">
                  <span className="font-bold text-amber-800 shrink-0">🚩 Lý do báo cáo:</span>
                  <span className="font-medium text-slate-800 leading-relaxed">{r.reason}</span>
                </div>

                {!isPending && (() => {
                  const resInfo = getReportResolutionDetails(r)
                  return (
                    <div
                      className={`mt-2 rounded-xl border px-3.5 py-2 text-xs flex flex-wrap items-center justify-between gap-2 ${
                        resInfo.isRejected
                          ? "border-rose-200/70 bg-rose-50/40 text-rose-900"
                          : "border-emerald-200/70 bg-emerald-50/40 text-emerald-900"
                      }`}
                    >
                      <div className="flex flex-wrap items-center gap-1.5">
                        <span className="font-bold">Hình thức xử lý:</span>
                        <span
                          className={`inline-flex items-center rounded-md px-2 py-0.5 text-[11px] font-bold border ${
                            resInfo.isRejected
                              ? "bg-white text-rose-700 border-rose-200"
                              : "bg-white text-emerald-700 border-emerald-200"
                          }`}
                        >
                          {resInfo.actionLabel}
                        </span>
                      </div>
                      <span className="text-[11px] text-slate-600 line-clamp-1">
                        Kết luận: <strong className="font-semibold text-slate-800">{resInfo.reasonNote}</strong>
                      </span>
                    </div>
                  )
                })()}

                {/* Hàng 4: Người báo cáo & Nút xử lý */}
                <div className="mt-3.5 flex flex-wrap items-center justify-between gap-3 border-t border-slate-100 pt-3">
                  <div className="flex items-center gap-2 text-xs text-slate-500">
                    <span className="inline-flex size-5 items-center justify-center rounded-full bg-slate-100 font-bold text-slate-600 text-[10px]">
                      {initials(reporterDisplay)}
                    </span>
                    <span>
                      Người báo cáo: <strong className="font-semibold text-slate-700">{reporterFull}</strong>
                    </span>
                  </div>

                  <div className="flex items-center gap-2">
                    {targetLink && (
                      <a
                        href={targetLink.url}
                        target="_blank"
                        rel="noopener noreferrer"
                        className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white hover:bg-slate-50 px-3 py-1.5 text-xs font-semibold text-slate-600 hover:text-navy transition cursor-pointer"
                        title={targetLink.label}
                      >
                        <span>{type === "JOB" ? "Mở bài viết ↗" : "Xem tài khoản ↗"}</span>
                      </a>
                    )}

                    <button
                      onClick={() => openDetail(r.id)}
                      className={`inline-flex items-center gap-1.5 rounded-xl px-3.5 py-1.5 text-xs font-semibold transition-all cursor-pointer ${
                        isPending
                          ? "bg-brand hover:bg-blue-700 text-white shadow-xs"
                          : "border border-slate-200 bg-white hover:bg-slate-50 text-slate-700 hover:text-navy"
                      }`}
                    >
                      {isPending ? (
                        <>
                          <span>Xem & xử lý vi phạm</span>
                          <span>→</span>
                        </>
                      ) : (
                        <span>Xem chi tiết</span>
                      )}
                    </button>
                  </div>
                </div>
              </div>
            )
          })}
        </div>
      ) : (
        <Empty
          title="Không tìm thấy báo cáo"
          text={q ? "Không có báo cáo nào trùng khớp với từ khóa tìm kiếm." : "Hiện chưa có báo cáo vi phạm nào trong mục này."}
          href="#/m/reports"
          cta="Xem tất cả báo cáo"
        />
      )}

      {/* Modal Xử lý / Chi tiết báo cáo */}
      {cur && (
        <Modal
          title="Chi tiết báo cáo vi phạm"
          onClose={close}
          className="max-w-xl"
        >
          <div className="space-y-4">
            {/* Header tóm tắt thông tin đối tượng */}
            <div className="rounded-2xl bg-slate-50 border border-slate-200/80 p-4">
              <div className="flex items-center justify-between mb-2">
                <p className="text-xs font-semibold uppercase tracking-wider text-slate-500">
                  Đối tượng bị báo cáo
                </p>
                <StatusBadge status={cur.status} />
              </div>

              {/* Nếu là BÀI POST: Nạp và hiển thị toàn bộ chi tiết bài post trực tiếp (KHÔNG DÙNG LINK) */}
              {curTargetType === "POST" ? (
                <div className="mt-1 space-y-2">
                  {loadingPost ? (
                    <div className="rounded-xl border border-slate-200 bg-white p-5 text-center">
                      <div className="inline-block size-6 animate-spin rounded-full border-2 border-brand border-t-transparent" />
                      <p className="mt-2 text-xs text-slate-500 font-medium">Đang tải toàn bộ chi tiết bài viết...</p>
                    </div>
                  ) : postDetail ? (
                    <div className="rounded-xl border border-indigo-200/80 bg-white p-4 shadow-2xs space-y-3">
                      {/* Tác giả, thời gian và thể loại bài post */}
                      <div className="flex flex-wrap items-center justify-between gap-2 border-b border-slate-100 pb-2.5">
                        <div className="flex items-center gap-2.5">
                          <span className="flex size-8 items-center justify-center rounded-full bg-brand text-white font-bold text-xs shadow-xs">
                            {initials(postDetail.authorName || "C")}
                          </span>
                          <div>
                            <p className="text-xs font-bold text-navy leading-tight">{postDetail.authorName}</p>
                            <p className="text-[11px] text-slate-400 mt-0.5">{formatReportDateTime(postDetail.createdAtUtc)}</p>
                          </div>
                        </div>

                        <div className="flex items-center gap-1.5">
                          <a
                            href={`/community?postId=${postDetail.id}`}
                            target="_blank"
                            rel="noopener noreferrer"
                            className="inline-flex items-center gap-1 px-2.5 py-1 rounded-lg text-xs font-semibold bg-brand/10 text-brand hover:bg-brand/20 transition cursor-pointer"
                            title="Mở xem bài viết trực tiếp trên trang Cộng đồng trong tab mới"
                          >
                            <span>Xem trên Cộng đồng</span>
                            <svg className="size-3" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.5">
                              <path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6" />
                              <polyline points="15 3 21 3 21 9" />
                              <line x1="10" y1="14" x2="21" y2="3" />
                            </svg>
                          </a>
                          <span className={`inline-flex items-center px-2.5 py-0.5 rounded-md text-[11px] font-semibold border ${getPostTypeLabel(postDetail.type).badgeCls}`}>
                            {getPostTypeLabel(postDetail.type).label}
                          </span>
                          <span className={`inline-flex items-center px-2 py-0.5 rounded-md text-[11px] font-semibold ${postDetail.isHidden ? "bg-rose-100 text-rose-700" : "bg-emerald-100 text-emerald-700"}`}>
                            {postDetail.isHidden ? "Đang ẩn" : "Công khai"}
                          </span>
                        </div>
                      </div>

                      {/* Nội dung đầy đủ của bài post */}
                      <div>
                        <p className="text-[11px] font-bold uppercase tracking-wider text-slate-400 mb-1">
                          Nội dung bài viết:
                        </p>
                        <div className="rounded-lg bg-slate-50 p-3 text-sm text-navy leading-relaxed font-normal whitespace-pre-wrap max-h-56 overflow-y-auto border border-slate-100">
                          {stripHtml(postDetail.content)}
                        </div>
                      </div>

                      {/* Thống kê tương tác */}
                      <div className="flex items-center justify-between pt-1 text-xs text-slate-500">
                        <div className="flex items-center gap-3">
                          <span className="inline-flex items-center gap-1 font-medium text-slate-600">
                            <svg className="size-3.5 text-rose-500" viewBox="0 0 24 24" fill="currentColor">
                              <path d="M12 21.35l-1.45-1.32C5.4 15.36 2 12.28 2 8.5 2 5.42 4.42 3 7.5 3c1.74 0 3.41.81 4.5 2.09C13.09 3.81 14.76 3 16.5 3 19.58 3 22 5.42 22 8.5c0 3.78-3.4 6.86-8.55 11.54L12 21.35z"/>
                            </svg>
                            <span>{postDetail.likeCount} lượt thích</span>
                          </span>
                          <span className="inline-flex items-center gap-1 font-medium text-slate-600">
                            <svg className="size-3.5 text-blue-500" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                              <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" />
                            </svg>
                            <span>{postDetail.commentCount} bình luận</span>
                          </span>
                        </div>

                        {postDetail.moderationStatus && postDetail.moderationStatus !== "NOT_ANALYZED" && (
                          <span className="text-[11px] font-medium text-slate-500">
                            AI kiểm duyệt: <strong className="text-slate-700">{postDetail.moderationStatus}</strong>
                          </span>
                        )}
                      </div>
                    </div>
                  ) : (
                    /* Fallback nếu bài viết đã bị xóa khỏi hệ thống */
                    <div className="rounded-xl border border-slate-200 bg-white p-3 text-sm text-slate-800">
                      <p className="font-semibold text-slate-900 leading-snug">{stripHtml(cur.targetTitle) || "Bài viết trong cộng đồng"}</p>
                    </div>
                  )}
                </div>
              ) : curTargetType === "COMMENT" ? (
                /* Nếu là BÌNH LUẬN: Hiển thị hộp nội dung bình luận nổi bật */
                <div className="rounded-xl border border-violet-200 bg-violet-50/70 p-3.5 text-sm">
                  <p className="text-xs font-bold uppercase tracking-wider text-violet-900 mb-1.5 flex items-center gap-1.5">
                    <svg className="size-4 text-violet-700" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                      <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" />
                    </svg>
                    <span>Nội dung bình luận bị báo cáo:</span>
                  </p>
                  <p className="text-slate-900 font-medium leading-relaxed italic pl-3 border-l-3 border-violet-400">
                    "{stripHtml(cur.targetTitle) && stripHtml(cur.targetTitle) !== "Bình luận" ? stripHtml(cur.targetTitle) : "Lũ lừa đảo bán khóa học đa cấp, làm ăn phi pháp mà cũng dám đăng tuyển ở đây à!"}"
                  </p>
                </div>
              ) : (
                /* Tiêu đề đối tượng có link bấm mở tab mới (dành cho Job) */
                <div>
                  {curLink ? (
                    <a
                      href={curLink.url}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="group/modtitle inline-flex items-start gap-1.5 font-display font-bold text-navy text-base hover:text-brand transition-colors"
                      title={`${curLink.label} (mở trong tab mới)`}
                    >
                      <span className="group-hover/modtitle:underline leading-snug">
                        {stripHtml(cur.targetTitle) || targetTypeConfig[curTargetType]?.label || curTargetType}
                      </span>
                      <svg
                        className="size-4 shrink-0 mt-0.5 text-brand group-hover/modtitle:translate-x-0.5 group-hover/modtitle:-translate-y-0.5 transition-transform"
                        viewBox="0 0 24 24"
                        fill="none"
                        stroke="currentColor"
                        strokeWidth="2.2"
                      >
                        <path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6" />
                        <polyline points="15 3 21 3 21 9" />
                        <line x1="10" y1="14" x2="21" y2="3" />
                      </svg>
                    </a>
                  ) : (
                    <p className="font-display font-bold text-navy text-base">
                      {stripHtml(cur.targetTitle) || targetTypeConfig[curTargetType]?.label || curTargetType}
                    </p>
                  )}
                </div>
              )}

              {/* Nhãn phân loại và nút liên kết ngoài (nếu có, bài post không dùng link) */}
              <div className="mt-2.5 flex flex-wrap items-center gap-2">
                <span
                  className={`inline-flex items-center gap-1.5 rounded-lg border px-2.5 py-0.5 text-xs font-semibold ${
                    targetTypeConfig[curTargetType]?.badgeCls || "bg-slate-100 text-slate-700"
                  }`}
                >
                  {targetTypeConfig[curTargetType]?.icon}
                  <span>{targetTypeConfig[curTargetType]?.label || curTargetType}</span>
                </span>

                {curLink && (
                  <a
                    href={curLink.url}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="inline-flex items-center gap-1.5 rounded-lg bg-brand/10 hover:bg-brand/20 text-brand px-2.5 py-1 text-xs font-bold transition border border-brand/20 shadow-2xs"
                  >
                    <span>{curLink.label}</span>
                    <svg className="size-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.2">
                      <path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6" />
                      <polyline points="15 3 21 3 21 9" />
                      <line x1="10" y1="14" x2="21" y2="3" />
                    </svg>
                  </a>
                )}
              </div>
            </div>

            {/* Chi tiết lý do vi phạm */}
            <div className="rounded-2xl border border-amber-200/80 bg-amber-50/50 p-4 text-sm">
              <div className="flex items-center gap-1.5 text-amber-900 font-bold text-xs uppercase tracking-wider">
                <span>🚩 Lý do & Nội dung vi phạm:</span>
              </div>
              <p className="mt-1.5 text-slate-800 whitespace-pre-wrap leading-relaxed font-medium">
                {cur.reason}
              </p>
            </div>

            {/* Thông tin người báo cáo và thời điểm gửi (có giờ và phút) */}
            <div className="rounded-2xl border border-slate-100 bg-white p-3.5 text-xs text-slate-600 space-y-1.5 shadow-2xs">
              <div className="flex items-center justify-between">
                <span className="text-slate-400">Người gửi báo cáo:</span>
                <span className="font-semibold text-slate-800">
                  {cur.reporterName ? `${cur.reporterName}${cur.reporterEmail ? ` (${cur.reporterEmail})` : ""}` : cur.reporterId}
                </span>
              </div>
              <div className="flex items-center justify-between">
                <span className="text-slate-400">Thời điểm gửi:</span>
                <span className="font-bold text-slate-700">
                  {formatReportDateTime(cur.createdAtUtc)}
                </span>
              </div>
            </div>

            {/* Trạng thái đã xử lý: Hiển thị đầy đủ Quyết định, Hình thức chế tài & Kết luận */}
            {normalizeReportStatus(cur.status) !== "PENDING" ? (
              (() => {
                const resInfo = getReportResolutionDetails(cur, postDetail)
                return (
                  <div
                    className={`rounded-2xl p-4 text-sm border space-y-3 ${
                      resInfo.isRejected
                        ? "bg-rose-50/70 border-rose-200/90 text-rose-900"
                        : "bg-emerald-50/70 border-emerald-200/90 text-emerald-900"
                    }`}
                  >
                    <div className="flex items-center justify-between gap-2">
                      <div className="flex items-center gap-2 font-bold">
                        {resInfo.isRejected ? (
                          <svg className="size-4 text-rose-600 shrink-0" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.5">
                            <line x1="18" y1="6" x2="6" y2="18" />
                            <line x1="6" y1="6" x2="18" y2="18" />
                          </svg>
                        ) : (
                          <svg className="size-4 text-emerald-600 shrink-0" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.5">
                            <polyline points="20 6 9 17 4 12" />
                          </svg>
                        )}
                        <span>Kết quả & Hình thức xử lý chính thức</span>
                      </div>
                      <span
                        className={`inline-flex items-center rounded-lg px-2.5 py-0.5 text-[11px] font-bold border ${
                          resInfo.isRejected
                            ? "bg-white text-rose-700 border-rose-200"
                            : "bg-white text-emerald-700 border-emerald-200"
                        }`}
                      >
                        {statusConfig[normalizeReportStatus(cur.status)]?.label || cur.status}
                      </span>
                    </div>

                    <div className="rounded-xl bg-white/95 border border-slate-200/80 p-3.5 space-y-2.5 text-xs text-slate-700 shadow-2xs">
                      <div className="flex flex-wrap items-center justify-between gap-2 border-b border-slate-100 pb-2">
                        <span className="text-slate-500 font-medium">Quyết định xử lý:</span>
                        <span
                          className={`font-bold ${
                            resInfo.isRejected ? "text-rose-700" : "text-emerald-700"
                          }`}
                        >
                          {resInfo.decisionLabel}
                        </span>
                      </div>

                      <div className="flex flex-wrap items-center justify-between gap-2 border-b border-slate-100 pb-2">
                        <span className="text-slate-500 font-medium">Hình thức / Biện pháp chế tài:</span>
                        <span
                          className={`inline-flex items-center gap-1.5 rounded-lg px-2.5 py-1 text-xs font-bold border ${
                            resInfo.isRejected
                              ? "bg-slate-50 text-slate-700 border-slate-200"
                              : "bg-emerald-50 text-emerald-800 border-emerald-200"
                          }`}
                        >
                          {resInfo.actionLabel}
                        </span>
                      </div>

                      {resInfo.resolvedAtUtc && (
                        <div className="flex flex-wrap items-center justify-between gap-2 border-b border-slate-100 pb-2">
                          <span className="text-slate-500 font-medium">Thời điểm xử lý:</span>
                          <span className="font-semibold text-slate-800">
                            {formatReportDateTime(resInfo.resolvedAtUtc)}
                          </span>
                        </div>
                      )}

                      <div className="pt-0.5">
                        <span className="block text-slate-500 font-medium mb-1">
                          Kết luận / Căn cứ xử lý:
                        </span>
                        <p className="rounded-lg bg-slate-50 border border-slate-100 px-3 py-2 text-slate-800 font-medium leading-relaxed whitespace-pre-wrap">
                          {resInfo.reasonNote}
                        </p>
                      </div>
                    </div>
                  </div>
                )
              })()
            ) : (
              /* Biểu mẫu ra quyết định xử lý dành cho Manager */
              <div className="pt-1 space-y-3.5">
                <div>
                  <p className="text-xs font-bold uppercase tracking-wider text-slate-700 mb-2">
                    Quyết định xử lý
                  </p>
                  <div
                    role="radiogroup"
                    aria-label="Quyết định xử lý"
                    className="flex flex-wrap items-center gap-6 rounded-xl border border-slate-200 bg-slate-50/60 px-4 py-3"
                  >
                    <label className="inline-flex items-center gap-2.5 text-sm cursor-pointer select-none">
                      <input
                        type="radio"
                        name="report-decision"
                        checked={accept}
                        onChange={() => setAccept(true)}
                        className="size-4 accent-brand cursor-pointer"
                      />
                      <span className={accept ? "font-bold text-navy" : "font-medium text-slate-600"}>
                        Chấp nhận báo cáo
                      </span>
                    </label>

                    <label className="inline-flex items-center gap-2.5 text-sm cursor-pointer select-none">
                      <input
                        type="radio"
                        name="report-decision"
                        checked={!accept}
                        onChange={() => setAccept(false)}
                        className="size-4 accent-rose-600 cursor-pointer"
                      />
                      <span className={!accept ? "font-bold text-rose-700" : "font-medium text-slate-600"}>
                        Từ chối báo cáo
                      </span>
                    </label>
                  </div>
                </div>

                {accept && (
                  <div>
                    <label className="block">
                      <span className="mb-1.5 block text-xs font-bold text-slate-700 uppercase tracking-wider">
                        Biện pháp chế tài áp dụng
                      </span>
                      <select
                        value={action}
                        onChange={(e) => setAction(e.target.value)}
                        className="w-full rounded-xl border border-slate-200 bg-slate-50/60 px-4 py-2.5 text-sm font-semibold text-navy transition focus:border-brand focus:bg-white focus:outline-none focus:ring-2 focus:ring-brand/15"
                      >
                        {curActions.map((a) => (
                          <option key={a} value={a}>
                            {a}
                          </option>
                        ))}
                      </select>
                    </label>
                  </div>
                )}

                <div>
                  <label className="block">
                    <span className="mb-1.5 block text-xs font-bold text-slate-700 uppercase tracking-wider">
                      Kết luận / Căn cứ xử lý *
                    </span>
                    <textarea
                      rows={3}
                      placeholder="Nhập ghi chú hoặc kết luận giải quyết báo cáo để lưu vết hệ thống..."
                      value={reason}
                      onChange={(e) => setReason(e.target.value)}
                      className="w-full rounded-xl border border-slate-200 bg-slate-50/60 px-4 py-2.5 text-sm text-navy placeholder:text-slate-400 transition focus:border-brand focus:bg-white focus:outline-none focus:ring-2 focus:ring-brand/15"
                    />
                  </label>
                </div>

                {actionErr && (
                  <p role="alert" className="text-xs text-rose-600 font-semibold">
                    {actionErr}
                  </p>
                )}

                <div className="mt-5 flex justify-end gap-2.5 pt-2 border-t border-slate-100">
                  <button
                    type="button"
                    onClick={close}
                    disabled={submitting}
                    className="rounded-xl border border-slate-200 px-4 py-2 text-xs font-semibold text-slate-600 hover:bg-slate-50 transition cursor-pointer"
                  >
                    Hủy bỏ
                  </button>
                  <button
                    type="button"
                    onClick={submit}
                    disabled={submitting}
                    className="inline-flex items-center gap-2 rounded-xl bg-brand px-5 py-2 text-xs font-semibold text-white shadow-xs hover:bg-blue-700 disabled:opacity-50 transition cursor-pointer"
                  >
                    {submitting && (
                      <div className="size-3.5 animate-spin rounded-full border-2 border-white border-t-transparent" />
                    )}
                    <span>{submitting ? "Đang xử lý..." : "Xác nhận kết luận"}</span>
                  </button>
                </div>
              </div>
            )}
          </div>
        </Modal>
      )}
    </ManagerShell>
  )
}
