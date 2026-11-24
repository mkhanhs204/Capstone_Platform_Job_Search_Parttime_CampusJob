import { Component, type ErrorInfo, useEffect, useMemo, useRef, useState, type ReactNode } from "react"
import { useStore } from "../store"
import { apiClient, getErrorMessage } from "../api"
import { Button } from "../components/ui"
import CommunitySortMenu from "../components/CommunitySortMenu"
import CommunityDeleteDialog from "../components/CommunityDeleteDialog"
import CommunityEditDialog from "../components/CommunityEditDialog"
import CommunityCreateDialog from "../components/CommunityCreateDialog"
import CommunityGuidelinesModal from "../components/CommunityGuidelinesModal"
import ReportEvidenceUploader from "../components/ReportEvidenceUploader"
import { formatCommunityTime, formatRelativeTime, mergeCommunityPosts } from "../utils/communityPresentation"
import { avatarTone, initials } from "../components/seeker"
import { ConfirmDialog } from "../components/ConfirmDialog"
import { useBodyScrollLock } from "../utils/useBodyScrollLock"

const reportOptions = [
  {
    id: "Spam hoặc quảng cáo rác",
    label: "Spam hoặc quảng cáo rác",
    desc: "Đăng lặp lại hoặc phát tán liên kết rác.",
  },
  {
    id: "Nghi lừa đảo hoặc đa cấp",
    label: "Nghi lừa đảo hoặc đa cấp",
    desc: "Yêu cầu nạp tiền, đặt cọc hoặc thông tin sai lệch.",
  },
  {
    id: "Xúc phạm hoặc quấy rối",
    label: "Xúc phạm hoặc quấy rối",
    desc: "Công kích cá nhân, đe dọa hoặc dùng lời lẽ thù ghét.",
  },
  {
    id: "Nội dung không phù hợp",
    label: "Nội dung không phù hợp",
    desc: "Quảng bá cờ bạc hoặc đăng nội dung phản cảm.",
  },
  {
    id: "Lý do khác",
    label: "Lý do khác",
    desc: "Mô tả điều bạn muốn ban quản lý xem xét.",
  },
]

type Post = {
  id: number
  content: string
  authorId: string
  authorName: string
  authorRole?: string
  type: string | number
  likeCount: number
  createdAtUtc: string
  commentCount: number
  isHidden: boolean
  moderationStatus?: string
  moderationReason?: string
  violationEvidence?: string
  aiModerationResultJson?: string
}

function formatRoleBadge(role?: string | null, userId?: string | null, userName?: string | null) {
  const r = (role || "").toUpperCase()
  if (r === "RECRUITER") {
    return { label: "Nhà tuyển dụng", badgeClass: "bg-[#EFF6FF] text-[#1D4ED8] border-[#BFDBFE]" }
  }
  if (r === "JOBSEEKER" || r === "SEEKER") {
    return { label: "Người tìm việc", badgeClass: "bg-[#F1F5F9] text-[#475569] border-[#E2E8F0]" }
  }
  if (r === "MANAGER") {
    return { label: "Quản lý", badgeClass: "bg-[#FEF3C7] text-[#92400E] border-[#FDE68A]" }
  }
  if (r === "ADMIN") {
    return { label: "Quản trị viên", badgeClass: "bg-[#FEE2E2] text-[#B91C1C] border-[#FECACA]" }
  }

  // Fallback theo mã ID hoặc tên hiển thị
  if (userId?.startsWith("usr-rec")) {
    return { label: "Nhà tuyển dụng", badgeClass: "bg-[#EFF6FF] text-[#1D4ED8] border-[#BFDBFE]" }
  }
  if (userId?.startsWith("usr-sv")) {
    return { label: "Người tìm việc", badgeClass: "bg-[#F1F5F9] text-[#475569] border-[#E2E8F0]" }
  }
  if (userId?.startsWith("usr-mgr")) {
    return { label: "Quản lý", badgeClass: "bg-[#FEF3C7] text-[#92400E] border-[#FDE68A]" }
  }
  if (userId?.startsWith("usr-admin")) {
    return { label: "Quản trị viên", badgeClass: "bg-[#FEE2E2] text-[#B91C1C] border-[#FECACA]" }
  }
  if (
    userName?.toLowerCase().includes("thầy") ||
    userName?.toLowerCase().includes("gia sư") ||
    userName?.toLowerCase().includes("công ty") ||
    userName?.toLowerCase().includes("quán")
  ) {
    return { label: "Nhà tuyển dụng", badgeClass: "bg-[#EFF6FF] text-[#1D4ED8] border-[#BFDBFE]" }
  }
  return null
}

function getPostModerationInfo(post: Post) {
  let reason = post.moderationReason
  let evidence = post.violationEvidence

  // Kiểm tra nếu là câu kết luận AI lành tính ("không phát hiện vi phạm") nhưng bài viết thực tế đã bị ẩn
  const isBenignAiVerdict = (text?: string | null) => {
    if (!text) return false
    const lower = text.toLowerCase()
    return (
      lower.includes("không phát hiện vi phạm") ||
      lower.includes("không có vi phạm") ||
      lower.includes("phù hợp tiêu chuẩn") ||
      lower.includes("không vi phạm")
    )
  }

  // Nếu bài viết đã bị ẩn mà reason lại chứa câu "không phát hiện vi phạm", bỏ qua để ưu tiên lý do quản lý xử lý
  if (post.isHidden && isBenignAiVerdict(reason)) {
    reason = undefined
  }

  if (!reason && post.aiModerationResultJson) {
    try {
      const parsed = JSON.parse(post.aiModerationResultJson)
      const summary = parsed.Summary || parsed.summary
      if (summary && (!post.isHidden || !isBenignAiVerdict(summary))) {
        reason = summary
      }
      if (!evidence && Array.isArray(parsed.Findings) && parsed.Findings.length > 0) {
        evidence = parsed.Findings.map((f: any) => f.Evidence).filter(Boolean).join("; ")
      }
    } catch {}
  }
  return { reason, evidence }
}

type Comment = {
  id: number
  userId: string
  userName?: string
  userRole?: string
  content: string
  createdAtUtc?: string
}

type CreatePostResultDto = {
  id: number
  moderationStatus: string
  message: string
}

const commentEmojis = ["👍", "❤️", "😄", "🎉", "🔥", "👏", "🥰", "🤔"]

const categories = [
  {
    id: "EXPERIENCE",
    label: "Kinh nghiệm",
    value: 0,
    color: "bg-[#EFF6FF] text-[#1D4ED8] border border-[#BFDBFE]",
    chipIdle: "border-[#BFDBFE] bg-[#EFF6FF]/75 text-[#1D4ED8] hover:bg-[#EFF6FF]",
    chipActive: "border-[#2563EB] bg-[#EFF6FF] text-[#1D4ED8] ring-2 ring-[#2563EB]/20 font-semibold",
    badge: "bg-[#EFF6FF] text-[#1D4ED8] border border-[#BFDBFE]",
    dot: "bg-[#2563EB]",
  },
  {
    id: "TIP",
    label: "Mẹo hữu ích",
    value: 1,
    color: "bg-[#ECFDF5] text-[#047857] border border-[#A7F3D0]",
    chipIdle: "border-[#A7F3D0] bg-[#ECFDF5]/75 text-[#047857] hover:bg-[#ECFDF5]",
    chipActive: "border-[#047857] bg-[#ECFDF5] text-[#047857] ring-2 ring-[#047857]/20 font-semibold",
    badge: "bg-[#ECFDF5] text-[#047857] border border-[#A7F3D0]",
    dot: "bg-[#047857]",
  },
  {
    id: "WARNING",
    label: "Cảnh báo",
    value: 2,
    color: "bg-[#FEF2F2] text-[#B91C1C] border border-[#FECACA]",
    chipIdle: "border-[#FECACA] bg-[#FEF2F2]/75 text-[#B91C1C] hover:bg-[#FEF2F2]",
    chipActive: "border-[#B91C1C] bg-[#FEF2F2] text-[#B91C1C] ring-2 ring-[#B91C1C]/20 font-semibold",
    badge: "bg-[#FEF2F2] text-[#B91C1C] border border-[#FECACA]",
    dot: "bg-[#B91C1C]",
  },
]

const categoryOf = (post: Post) =>
  categories.find(
    (category) =>
      String(post.type).toUpperCase() === category.id ||
      post.type === category.value ||
      String(post.type).toUpperCase() === ["EXPERIENCE", "TIP", "WARNING"][category.value]
  )

const fold = (value: string) =>
  value.normalize("NFD").replace(/[\u0300-\u036f]/g, "").replace(/đ/g, "d").toLowerCase()

const panel = "rounded-2xl border border-slate-200/90 bg-white"
const primary = "inline-flex items-center justify-center gap-2 rounded-xl bg-[#2563EB] px-4 py-2 text-xs sm:text-sm font-semibold text-white transition-colors hover:bg-[#1D4ED8] disabled:opacity-50 cursor-pointer shadow-xs"

function Icon({
  name,
  className = "size-4",
  fill = "none",
}: {
  name:
    | "people"
    | "search"
    | "plus"
    | "globe"
    | "fire"
    | "award"
    | "hash"
    | "comment"
    | "close"
    | "clock"
    | "shield"
    | "alert"
    | "trash"
    | "heart"
    | "pencil"
    | "dots"
    | "lock"
    | "check"
    | "reply"
    | "smile"
    | "send"
  className?: string
  fill?: string
}) {
  const paths: Record<string, ReactNode> = {
    people: (
      <>
        <circle cx="9" cy="7" r="3" />
        <path d="M3 21v-3a6 6 0 0 1 12 0v3M16 4a3 3 0 0 1 0 6M21 21v-3a6 6 0 0 0-4-5" />
      </>
    ),
    search: (
      <>
        <circle cx="10.5" cy="10.5" r="6.5" />
        <path d="m16 16 5 5" />
      </>
    ),
    plus: <path d="M12 5v14M5 12h14" />,
    globe: (
      <>
        <circle cx="12" cy="12" r="9" />
        <ellipse cx="12" cy="12" rx="4" ry="9" />
        <path d="M3 12h18" />
      </>
    ),
    fire: <path d="M14 3c1 5-3 5-2 9-2-1-3-3-3-5-3 3-5 6-4 9a7 7 0 0 0 14-1c0-5-3-9-5-12Z" />,
    award: (
      <>
        <circle cx="12" cy="9" r="6" />
        <path d="m8 14-1 8 5-3 5 3-1-8" />
      </>
    ),
    hash: <path d="m10 3-4 18M18 3l-4 18M4 9h17M3 15h17" />,
    comment: <path d="M21 11.5a8.5 8.5 0 0 1-8.5 8.5H4l1-4a8.5 8.5 0 1 1 16-4.5Z" />,
    close: <path d="m6 6 12 12M6 18 18 6" />,
    clock: (
      <>
        <circle cx="12" cy="12" r="10" />
        <polyline points="12 6 12 12 16 14" />
      </>
    ),
    shield: <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z" />,
    alert: (
      <>
        <circle cx="12" cy="12" r="10" />
        <line x1="12" y1="8" x2="12" y2="12" />
        <line x1="12" y1="16" x2="12.01" y2="16" />
      </>
    ),
    trash: <path d="M3 6h18M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2" />,
    heart: <path d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />,
    pencil: (
      <>
        <path d="M17 3a2.85 2.83 0 1 1 4 4L7.5 20.5 2 22l1.5-5.5Z" />
        <path d="m15 5 4 4" />
      </>
    ),
    dots: (
      <>
        <circle cx="12" cy="12" r="1.5" />
        <circle cx="19" cy="12" r="1.5" />
        <circle cx="5" cy="12" r="1.5" />
      </>
    ),
    lock: (
      <>
        <rect width="18" height="11" x="3" y="11" rx="2" ry="2" />
        <path d="M7 11V7a5 5 0 0 1 10 0v4" />
      </>
    ),
    check: <path d="M20 6 9 17l-5-5" />,
    reply: (
      <>
        <path d="M9 14 4 9l5-5" />
        <path d="M4 9h10.5a5.5 5.5 0 0 1 5.5 5.5v2.5" />
      </>
    ),
    smile: (
      <>
        <circle cx="12" cy="12" r="10" />
        <path d="M8 14s1.5 2 4 2 4-2 4-2" />
        <line x1="9" x2="9.01" y1="9" y2="9" />
        <line x1="15" x2="15.01" y1="9" y2="9" />
      </>
    ),
    send: (
      <>
        <path d="m22 2-7 20-4-9-9-4Z" />
        <path d="M22 2 11 13" />
      </>
    ),
  }
  return (
    <svg
      viewBox="0 0 24 24"
      fill={fill}
      stroke="currentColor"
      strokeWidth="1.7"
      strokeLinecap="round"
      strokeLinejoin="round"
      className={className}
      aria-hidden="true"
    >
      {paths[name]}
    </svg>
  )
}

// Tính thời gian hiển thị thông báo linh hoạt theo độ dài text (tối thiểu 2s, tối đa 6s)
function calcToastDuration(text: string) {
  if (!text) return { totalMs: 2000, fadeStartMs: 1500 }
  const calculated = 1600 + text.trim().length * 40
  const totalMs = Math.max(2000, Math.min(6000, calculated))
  const fadeStartMs = Math.max(1500, totalMs - 500)
  return { totalMs, fadeStartMs }
}

class CommunityErrorBoundary extends Component<{ children: ReactNode }, { hasError: boolean; errorMsg?: string }> {
  constructor(props: { children: ReactNode }) {
    super(props)
    this.state = { hasError: false }
  }

  static getDerivedStateFromError(error: Error) {
    return { hasError: true, errorMsg: error?.message }
  }

  componentDidCatch(error: Error, errorInfo: ErrorInfo) {
    console.error("Community caught error:", error, errorInfo)
  }

  render() {
    if (this.state.hasError) {
      return (
        <div className="min-h-[60vh] flex flex-col items-center justify-center p-6 text-center">
          <div className="size-16 rounded-2xl bg-amber-50 text-amber-600 flex items-center justify-center mb-4 ring-1 ring-amber-200">
            <svg className="size-8" fill="none" viewBox="0 0 24 24" stroke="currentColor">
              <path strokeLinecap="round" strokeLinejoin="round" strokeWidth="2" d="M12 9v2m0 4h.01m-6.938 4h13.856c1.54 0 2.502-1.667 1.732-3L13.732 4c-.77-1.333-2.694-1.333-3.464 0L3.34 16c-.77 1.333.192 3 1.732 3z" />
            </svg>
          </div>
          <h3 className="text-lg font-bold text-navy mb-1">Đã xảy ra sự cố hiển thị</h3>
          <p className="text-sm text-slate-500 mb-5 max-w-md">Vui lòng tải lại trang để tiếp tục trải nghiệm trang cộng đồng.</p>
          <button
            type="button"
            onClick={() => window.location.reload()}
            className="px-5 py-2.5 bg-brand text-white text-xs font-semibold rounded-xl hover:bg-brand/90 transition shadow-xs cursor-pointer"
          >
            Tải lại trang
          </button>
        </div>
      )
    }
    return this.props.children
  }
}

function CommunityContent() {
  const { user } = useStore()
  const [activeTab, setActiveTab] = useState<"FEED" | "MY_POSTS">("FEED")
  const [posts, setPosts] = useState<Post[]>([])
  const [comments, setComments] = useState<Record<number, Comment[]>>({})
  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState("")
  const [errorFading, setErrorFading] = useState(false)
  const [msg, setMsg] = useState("")
  const [msgFading, setMsgFading] = useState(false)

  // Modals & Popups
  const [compose, setCompose] = useState(false)
  const [editing, setEditing] = useState<Post | null>(null)
  const [deleting, setDeleting] = useState<Post | null>(null)
  const [showGuidelines, setShowGuidelines] = useState(false)
  const [actionMenuPostId, setActionMenuPostId] = useState<number | null>(null)

  // Tự động tính thời gian hiển thị theo độ dài text và mờ dần biến mất
  useEffect(() => {
    if (!msg) {
      setMsgFading(false)
      return
    }
    setMsgFading(false)
    const { totalMs, fadeStartMs } = calcToastDuration(msg)
    const fadeTimer = setTimeout(() => {
      setMsgFading(true)
    }, fadeStartMs)
    const clearTimer = setTimeout(() => {
      setMsg("")
      setMsgFading(false)
    }, totalMs)
    return () => {
      clearTimeout(fadeTimer)
      clearTimeout(clearTimer)
    }
  }, [msg])

  // Tự động tính thời gian hiển thị cho thông báo lỗi theo độ dài text
  useEffect(() => {
    if (!error) {
      setErrorFading(false)
      return
    }
    setErrorFading(false)
    const { totalMs, fadeStartMs } = calcToastDuration(error)
    const fadeTimer = setTimeout(() => {
      setErrorFading(true)
    }, fadeStartMs)
    const clearTimer = setTimeout(() => {
      setError("")
      setErrorFading(false)
    }, totalMs)
    return () => {
      clearTimeout(fadeTimer)
      clearTimeout(clearTimer)
    }
  }, [error])

  const [open, setOpen] = useState<number | null>(null)
  const [reply, setReply] = useState("")
  const [rep, setRep] = useState<number | null>(null)
  useBodyScrollLock(rep !== null)
  const [repType, setRepType] = useState<"POST" | "COMMENT">("POST")
  const [selectedReason, setSelectedReason] = useState<string>("")
  const [reportDetail, setReportDetail] = useState<string>("")
  const [reportEvidenceUrls, setReportEvidenceUrls] = useState<string[]>([])
  const [uploadingReportEvidence, setUploadingReportEvidence] = useState(false)
  const [reportError, setReportError] = useState("")
  const [showOptionalDetail, setShowOptionalDetail] = useState(false)
  const toggleDetailBtnRef = useRef<HTMLButtonElement>(null)
  const detailSectionRef = useRef<HTMLDivElement>(null)
  const detailInputRef = useRef<HTMLTextAreaElement>(null)
  const otherInputRef = useRef<HTMLTextAreaElement>(null)

  const handleOpenDetail = () => {
    setShowOptionalDetail(true)
    setTimeout(() => {
      detailSectionRef.current?.scrollIntoView({ behavior: "smooth", block: "nearest" })
      detailInputRef.current?.focus()
    }, 60)
  }

  const handleCloseDetail = () => {
    setShowOptionalDetail(false)
    setReportDetail("")
    setTimeout(() => {
      toggleDetailBtnRef.current?.focus()
    }, 60)
  }
  const [query, setQuery] = useState("")
  const [sort, setSort] = useState("newest")
  const [category, setCategory] = useState("ALL")

  const [replyingTo, setReplyingTo] = useState<{ commentId: number; authorName: string } | null>(null)
  const replyInputRef = useRef<HTMLInputElement>(null)
  const [editingComment, setEditingComment] = useState<{
    postId: number
    commentId: number
    initialContent: string
  } | null>(null)
  const [editCommentText, setEditCommentText] = useState("")
  const [savingCommentId, setSavingCommentId] = useState<number | null>(null)
  const [deletingCommentTarget, setDeletingCommentTarget] = useState<{ postId: number; commentId: number } | null>(null)
  const [deletingCommentBusy, setDeletingCommentBusy] = useState(false)
  const editCommentInputRef = useRef<HTMLInputElement>(null)
  const [commentEmojiTarget, setCommentEmojiTarget] = useState<
    { kind: "new"; postId: number } | { kind: "edit"; commentId: number } | null
  >(null)

  const appendCommentEmoji = (emoji: string) => {
    if (!commentEmojiTarget) return
    if (commentEmojiTarget.kind === "edit") {
      setEditCommentText((prev) => (prev.length + emoji.length <= 200 ? prev + emoji : prev))
      setTimeout(() => editCommentInputRef.current?.focus(), 20)
    } else {
      setReply((prev) => (prev.length + emoji.length <= 200 ? prev + emoji : prev))
      setTimeout(() => replyInputRef.current?.focus(), 20)
    }
  }

  const [likedPostIds, setLikedPostIds] = useState<Set<number>>(() => {
    if (typeof window === "undefined") return new Set()
    try {
      const stored = localStorage.getItem(`community_liked_posts_${user?.id || "anon"}`)
      return stored ? new Set(JSON.parse(stored)) : new Set()
    } catch {
      return new Set()
    }
  })

  // Đồng bộ danh sách bài viết đã like khi người dùng đăng nhập/đăng xuất
  useEffect(() => {
    if (!user) {
      setLikedPostIds(new Set())
      return
    }
    try {
      const stored = localStorage.getItem(`community_liked_posts_${user.id}`)
      if (stored) {
        setLikedPostIds(new Set(JSON.parse(stored)))
      }
    } catch {
      // ignore
    }
  }, [user?.id])

  // Tu dong cuon va lam noi bat bai viet khi mo tu lien ket bao cao (?post=ID, ?postId=ID hoac #post-ID)
  useEffect(() => {
    if (posts.length === 0) return;
    const urlParams = new URLSearchParams(window.location.search);
    const targetPostId = urlParams.get('postId') || urlParams.get('post') || window.location.hash.replace(/^#post-/, '');
    if (!targetPostId) return;

    const numericId = Number(targetPostId);
    const el = document.getElementById('post-' + targetPostId);
    if (el) {
      setTimeout(() => {
        el.scrollIntoView({ behavior: 'smooth', block: 'center' });
        el.classList.add('ring-4', 'ring-blue-500/40', 'shadow-xl');
        setTimeout(() => el.classList.remove('ring-4', 'ring-blue-500/40', 'shadow-xl'), 4000);
      }, 150);
      if (numericId && open !== numericId) {
        setOpen(numericId);
        void loadComments(numericId);
      }
    } else {
      apiClient.get('/community/posts/' + targetPostId)
        .then(res => {
          if (res.data) {
            setPosts(prev => [res.data, ...prev.filter(p => p.id !== res.data.id)]);
            if (numericId && open !== numericId) {
              setOpen(numericId);
              void loadComments(numericId);
            }
          }
        })
        .catch(() => {});
    }
  }, [posts])

  // Cho phép Manager, Seeker và Recruiter đều có thể đăng bài và bình luận
  const canPost = !!user && user.role !== "admin"

  // Danh sách bài của chính tôi
  const myPosts = useMemo(() => {
    if (!user) return []
    return posts.filter((p) => p.authorId === user.id)
  }, [posts, user?.id])

  // Số lượng bài chờ duyệt và bài bị ẩn của cá nhân
  const pendingCount = useMemo(() => {
    return myPosts.filter((p) => p.isHidden && p.moderationStatus === "PENDING_REVIEW").length
  }, [myPosts])

  const hiddenCount = useMemo(() => {
    return myPosts.filter((p) => p.isHidden && p.moderationStatus !== "PENDING_REVIEW").length
  }, [myPosts])

  const hasPendingOrHiddenOwnPosts = pendingCount > 0 || hiddenCount > 0

  // Danh sách bài viết hiển thị theo Tab Bảng tin vs Bài viết của tôi
  const visiblePosts = useMemo(() => {
    const source = activeTab === "FEED" ? posts.filter((post) => !post.isHidden) : myPosts

    return source
      .filter(
        (post) =>
          (category === "ALL" || categoryOf(post)?.id === category) &&
          fold(post.content + " " + post.authorName).includes(fold(query.trim()))
      )
      .sort((a, b) => {
        if (sort === "popular") {
          return b.likeCount + b.commentCount - (a.likeCount + a.commentCount) || b.id - a.id
        }
        const timeA = a.createdAtUtc ? new Date(a.createdAtUtc).getTime() : a.id
        const timeB = b.createdAtUtc ? new Date(b.createdAtUtc).getTime() : b.id
        if (sort === "oldest") {
          return timeA - timeB || a.id - b.id
        }
        return timeB - timeA || b.id - a.id
      })
  }, [posts, myPosts, activeTab, category, query, sort])

  // Số lượng bài theo chủ đề trên bảng tin chỉ tính bài công khai
  const publicPosts = useMemo(() => posts.filter((post) => !post.isHidden), [posts])

  const members = useMemo(() => {
    const counts = new Map<string, { name: string; count: number }>()
    for (const post of publicPosts) {
      const key = post.authorId || post.authorName
      const entry = counts.get(key) ?? { name: post.authorName, count: 0 }
      entry.count++
      counts.set(key, entry)
    }
    return [...counts.values()].sort((a, b) => b.count - a.count).slice(0, 5)
  }, [publicPosts])

  const startPost = () => {
    if (!user) {
      window.location.hash = "#/login?next=community"
      return
    }
    if (!canPost) {
      setMsg("Tài khoản quản trị viên tối cao (Admin) chỉ dùng để quản trị. Sinh viên, Nhà tuyển dụng và Quản lý đều có thể đăng bài.")
      return
    }
    setCompose(true)
  }

  const [hasMore, setHasMore] = useState(false)
  const [nextAfterId, setNextAfterId] = useState<number | null>(null)
  const [loadingMore, setLoadingMore] = useState(false)
  const observerTargetRef = useRef<HTMLDivElement>(null)

  const loadPosts = async (signal?: AbortSignal) => {
    const [publicPostsRes, ownPostsRes] = await Promise.all([
      apiClient.get<{ items: Post[]; hasMore: boolean; nextAfterId: number | null }>("/community/posts", {
        params: { limit: 10, isHidden: false },
        signal,
      }),
      user
        ? apiClient.get<{ items: Post[]; hasMore: boolean; nextAfterId: number | null }>("/community/posts/mine", {
            params: { limit: 10 },
            signal,
          })
        : Promise.resolve(null),
    ])
    if (!signal?.aborted) {
      setPosts(mergeCommunityPosts(publicPostsRes.data.items, ownPostsRes?.data.items ?? [], user?.id))
      setHasMore(publicPostsRes.data.hasMore)
      setNextAfterId(publicPostsRes.data.nextAfterId)
    }
  }

  const loadMorePosts = async () => {
    if (!hasMore || !nextAfterId || loadingMore || busy) return
    setLoadingMore(true)
    try {
      const { data } = await apiClient.get<{ items: Post[]; hasMore: boolean; nextAfterId: number | null }>(
        "/community/posts",
        {
          params: { afterId: nextAfterId, limit: 10, isHidden: false },
        }
      )
      setPosts((current) => {
        const existingIds = new Set(current.map((p) => p.id))
        const newUnique = data.items.filter((p) => !existingIds.has(p.id))
        return [...current, ...newUnique]
      })
      setHasMore(data.hasMore)
      setNextAfterId(data.nextAfterId)
    } catch (err) {
      setError(getErrorMessage(err))
    } finally {
      setLoadingMore(false)
    }
  }

  // Tự động tải thêm bài viết khi cuộn đến cuối trang (Infinite Scroll)
  useEffect(() => {
    if (!hasMore || loadingMore || loading || activeTab !== "FEED") return
    const observer = new IntersectionObserver(
      (entries) => {
        if (entries[0]?.isIntersecting) {
          void loadMorePosts()
        }
      },
      { threshold: 0.1 }
    )
    const currentTarget = observerTargetRef.current
    if (currentTarget) observer.observe(currentTarget)
    return () => {
      if (currentTarget) observer.unobserve(currentTarget)
    }
  }, [hasMore, nextAfterId, loadingMore, loading, activeTab])

  useEffect(() => {
    const controller = new AbortController()
    void loadPosts(controller.signal)
      .catch((err) => {
        if (!controller.signal.aborted) setError(getErrorMessage(err))
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false)
      })
    return () => controller.abort()
  }, [user?.id])

  const loadComments = async (id: number) => {
    try {
      const { data } = await apiClient.get<{ value?: { items?: Comment[] }; items?: Comment[] }>(
        `/community/posts/${id}/comments`,
        {
          params: { limit: 50 },
        }
      )
      const rawItems = data?.value?.items ?? data?.items ?? []
      const items = (Array.isArray(rawItems) ? rawItems : [])
        .filter((c): c is Comment => Boolean(c && typeof c === "object" && c.id && c.content))
        .sort((a, b) => a.id - b.id)
      setComments((current) => ({ ...current, [id]: items }))
      setPosts((current) =>
        current.map((p) => (p.id === id ? { ...p, commentCount: Math.max(p.commentCount, items.length) } : p))
      )
    } catch (err) {
      console.error("Lỗi khi tải bình luận:", err)
    }
  }

  const toggleComments = async (id: number) => {
    if (open === id) {
      setOpen(null)
      setReplyingTo(null)
      setEditingComment(null)
      setEditCommentText("")
      return
    }
    setReply("")
    setReplyingTo(null)
    setEditingComment(null)
    setEditCommentText("")
    setError("")
    setOpen(id)
    try {
      await loadComments(id)
    } catch (err) {
      setError(getErrorMessage(err))
    }
  }

  const getCommentAuthor = (comment?: Comment | null, post?: Post | null) => {
    if (!comment) return "Thành viên"
    if (comment.userName && comment.userName !== "Thành viên") return comment.userName
    if (comment.userId === user?.id) return user.name || "Bạn"
    if (post && comment.userId === post.authorId) return post.authorName
    return "Thành viên"
  }

  const handleReply = (targetComment: Comment, post: Post) => {
    if (!targetComment) return
    const authorName = getCommentAuthor(targetComment, post)
    setReplyingTo({ commentId: targetComment.id, authorName })
    setReply(`@${authorName} `)
    setTimeout(() => {
      replyInputRef.current?.focus()
    }, 50)
  }

  const renderCommentContent = (content?: string, knownNames: string[] = []) => {
    if (!content) return null
    const imgRegex = /(https?:\/\/[^\s]+(?:\.png|\.jpe?g|\.gif|\.webp|res\.cloudinary\.com[^\s]+))/i
    const imgMatch = content.match(imgRegex)
    const imgUrl = imgMatch ? imgMatch[0] : null
    const textWithoutImg = imgUrl ? content.replace(imgUrl, "").trim() : content

    let mentionPart = ""
    let restPart = textWithoutImg

    const sortedNames = [...knownNames].filter(Boolean).sort((a, b) => b.length - a.length)
    let matched = false
    for (const name of sortedNames) {
      const prefix = `@${name}`
      if (textWithoutImg.startsWith(prefix)) {
        mentionPart = prefix
        restPart = textWithoutImg.slice(prefix.length)
        matched = true
        break
      }
    }

    if (!matched && textWithoutImg.startsWith("@")) {
      const firstSpaceIndex = textWithoutImg.indexOf(" ")
      if (firstSpaceIndex > 1) {
        mentionPart = textWithoutImg.slice(0, firstSpaceIndex)
        restPart = textWithoutImg.slice(firstSpaceIndex)
      }
    }

    return (
      <div className="mt-1 text-[13.5px] leading-relaxed text-[#050505] break-words [overflow-wrap:break-word] font-facebook">
        {mentionPart && (
          <span className="font-semibold text-brand hover:underline cursor-pointer mr-1">{mentionPart}</span>
        )}
        <span>{restPart}</span>
        {imgUrl && (
          <div className="mt-2 max-w-sm">
            <img
              src={imgUrl}
              alt="Ảnh đính kèm bình luận"
              loading="lazy"
              className="max-h-60 rounded-xl border border-rule object-cover shadow-2xs hover:opacity-95 transition"
            />
          </div>
        )}
      </div>
    )
  }

  // Thích / Bỏ thích bài viết với Optimistic UI
  const toggleLike = async (postId: number) => {
    if (!user) {
      window.location.hash = "#/login?next=community"
      return
    }

    const wasLiked = likedPostIds.has(postId)
    const nextLiked = new Set(likedPostIds)
    if (wasLiked) {
      nextLiked.delete(postId)
    } else {
      nextLiked.add(postId)
    }
    setLikedPostIds(nextLiked)
    try {
      localStorage.setItem(`community_liked_posts_${user.id}`, JSON.stringify(Array.from(nextLiked)))
    } catch {
      // ignore
    }

    setPosts((current) =>
      current.map((p) => {
        if (p.id === postId) {
          const delta = wasLiked ? -1 : 1
          return { ...p, likeCount: Math.max(0, p.likeCount + delta) }
        }
        return p
      })
    )

    try {
      if (wasLiked) {
        await apiClient.post(`/community/posts/${postId}/unlike`)
      } else {
        await apiClient.post(`/community/posts/${postId}/like`)
      }
    } catch (err) {
      // Rollback nếu thất bại
      setLikedPostIds(likedPostIds)
      try {
        localStorage.setItem(`community_liked_posts_${user.id}`, JSON.stringify(Array.from(likedPostIds)))
      } catch {
        // ignore
      }
      setPosts((current) =>
        current.map((p) => {
          if (p.id === postId) {
            const delta = wasLiked ? 1 : -1
            return { ...p, likeCount: Math.max(0, p.likeCount + delta) }
          }
          return p
        })
      )
      setError(getErrorMessage(err) || "Không thể cập nhật lượt thích.")
    }
  }

  // Gửi bài viết mới
  const handleCreatePost = async (content: string, type: number) => {
    setBusy(true)
    setError("")
    try {
      const { data } = await apiClient.post<CreatePostResultDto>(
        "/community/posts",
        { content, type },
        { timeout: 60000 }
      )
      setCompose(false)
      await loadPosts()

      if (data.moderationStatus === "PENDING_REVIEW") {
        setMsg("Bài viết đã được gửi và đang chờ ban quản lý phê duyệt theo quy chuẩn cộng đồng.")
        setActiveTab("MY_POSTS")
      } else if (data.moderationStatus === "HIDE") {
        setMsg("Bài viết có dấu hiệu vi phạm chính sách và đã được tự động ẩn. Bạn có thể xem lại tại mục 'Bài viết của tôi'.")
        setActiveTab("MY_POSTS")
      } else {
        setMsg("Đã đăng bài viết thành công.")
      }
    } catch (err) {
      const errorMsg = getErrorMessage(err) || "Không thể đăng bài viết."
      throw new Error(errorMsg)
    } finally {
      setBusy(false)
    }
  }

  // Gửi bình luận
  const sendComment = async (e: React.FormEvent, postId: number) => {
    e.preventDefault()
    const contentToSend = reply.trim()
    if (!contentToSend || busy) return
    if (contentToSend.length > 200) {
      setError("Nội dung bình luận không được vượt quá 200 ký tự.")
      return
    }
    setBusy(true)
    setError("")
    try {
      await apiClient.post(`/community/posts/${postId}/comments`, {
        content: contentToSend,
      })
      setReply("")
      setReplyingTo(null)
      await loadComments(postId)
      setPosts((current) =>
        current.map((p) =>
          p.id === postId ? { ...p, commentCount: Math.max(p.commentCount + 1, (comments[postId]?.length ?? 0) + 1) } : p
        )
      )
    } catch (err) {
      setError(getErrorMessage(err) || "Không thể gửi bình luận.")
    } finally {
      setBusy(false)
    }
  }

  const startEditComment = (postId: number, comment: Comment) => {
    setError("")
    setEditingComment({
      postId,
      commentId: comment.id,
      initialContent: comment.content,
    })
    setEditCommentText(comment.content)
    setTimeout(() => {
      editCommentInputRef.current?.focus()
    }, 40)
  }

  const cancelEditComment = () => {
    if (savingCommentId !== null) return
    setEditingComment(null)
    setEditCommentText("")
  }

  const saveCommentEdit = async (e: React.FormEvent, postId: number, commentId: number) => {
    e.preventDefault()
    if (savingCommentId !== null) return
    const trimmed = editCommentText.trim()
    if (!trimmed) {
      setError("Vui lòng nhập nội dung bình luận.")
      return
    }
    if (trimmed.length > 200) {
      setError("Nội dung bình luận không được vượt quá 200 ký tự.")
      return
    }
    if (editingComment && trimmed === editingComment.initialContent.trim()) {
      setEditingComment(null)
      setEditCommentText("")
      return
    }

    setSavingCommentId(commentId)
    setError("")
    try {
      await apiClient.put(`/community/posts/${postId}/comments/${commentId}`, {
        content: trimmed,
      })
      setEditingComment(null)
      setEditCommentText("")
      await loadComments(postId)
      setMsg("Đã cập nhật bình luận.")
    } catch (err) {
      setError(getErrorMessage(err) || "Không thể cập nhật bình luận.")
    } finally {
      setSavingCommentId(null)
    }
  }

  const deleteComment = (postId: number, commentId: number) => {
    setDeletingCommentTarget({ postId, commentId })
  }

  const confirmDeleteComment = async () => {
    if (!deletingCommentTarget || deletingCommentBusy) return
    const { postId, commentId } = deletingCommentTarget
    setDeletingCommentBusy(true)
    try {
      await apiClient.delete(`/community/posts/${postId}/comments/${commentId}`)
      if (editingComment?.commentId === commentId) {
        setEditingComment(null)
        setEditCommentText("")
      }
      await loadComments(postId)
      setPosts((current) =>
        current.map((p) =>
          p.id === postId ? { ...p, commentCount: Math.max(0, p.commentCount - 1) } : p
        )
      )
      setDeletingCommentTarget(null)
      setMsg("Đã xóa bình luận.")
    } catch (err) {
      setDeletingCommentTarget(null)
      setError(getErrorMessage(err) || "Không thể xóa bình luận.")
    } finally {
      setDeletingCommentBusy(false)
    }
  }

  const openReport = (type: "POST" | "COMMENT", id: number) => {
    if (!user) {
      window.location.hash = "#/login?next=community"
      return
    }
    // Không thể báo cáo chính mình
    if (type === "POST") {
      const targetPost = posts.find((p) => p.id === id)
      if (targetPost && targetPost.authorId === user.id) {
        setError("Bạn không thể báo cáo bài viết của chính mình.")
        return
      }
    } else if (type === "COMMENT") {
      const allComments = Object.values(comments).flat()
      const targetComment = allComments.find((c) => c.id === id)
      if (targetComment && targetComment.userId === user.id) {
        setError("Bạn không thể báo cáo bình luận của chính mình.")
        return
      }
    }
    setRepType(type)
    setRep(id)
    setSelectedReason(reportOptions[0]?.id || "")
    setReportDetail("")
    setReportEvidenceUrls([])
    setUploadingReportEvidence(false)
    setReportError("")
    setShowOptionalDetail(false)
  }

  const submitReport = async () => {
    if (rep === null || !selectedReason || busy) return
    if (selectedReason === "Lý do khác" && !reportDetail.trim()) {
      setReportError("Vui lòng nhập lý do cụ thể khi chọn 'Lý do khác'.")
      return
    }
    if (uploadingReportEvidence) {
      setReportError("Vui lòng đợi ảnh bằng chứng tải lên hoàn tất.")
      return
    }
    if (reportEvidenceUrls.length === 0) {
      setReportError("Vui lòng tải lên ít nhất 1 ảnh làm bằng chứng vi phạm.")
      return
    }
    // Kiểm tra an toàn: không thể báo cáo nội dung của chính mình
    if (repType === "POST") {
      const targetPost = posts.find((p) => p.id === rep)
      if (targetPost && targetPost.authorId === user?.id) {
        setError("Bạn không thể báo cáo bài viết của chính mình.")
        setRep(null)
        return
      }
    } else if (repType === "COMMENT") {
      const allComments = Object.values(comments).flat()
      const targetComment = allComments.find((c) => c.id === rep)
      if (targetComment && targetComment.userId === user?.id) {
        setError("Bạn không thể báo cáo bình luận của chính mình.")
        setRep(null)
        return
      }
    }
    setBusy(true)
    setError("")
    setReportError("")
    const fullReason = selectedReason === "Lý do khác"
      ? `Lý do khác: ${reportDetail.trim()}`
      : (reportDetail.trim() ? `${selectedReason}: ${reportDetail.trim()}` : selectedReason)
    const targetType = repType === "POST" ? 4 : 5
    try {
      await apiClient.post("/reports", {
        targetType,
        targetId: String(rep),
        reason: fullReason,
        evidenceImageUrls: reportEvidenceUrls,
      })
      setRep(null)
      setSelectedReason("")
      setReportDetail("")
      setReportEvidenceUrls([])
      setReportError("")
      setShowOptionalDetail(false)
      setMsg("Đã gửi báo cáo. Ban quản lý sẽ xem xét.")
    } catch (err) {
      setReportError(getErrorMessage(err) || "Không thể gửi báo cáo. Vui lòng thử lại sau.")
    } finally {
      setBusy(false)
    }
  }

  const deletePost = async () => {
    if (!deleting || busy || deleting.authorId !== user?.id) return
    const id = deleting.id
    setBusy(true)
    setError("")
    try {
      await apiClient.delete(`/community/posts/${id}`)
      setPosts((current) => current.filter((post) => post.id !== id))
      setComments((current) => {
        const next = { ...current }
        delete next[id]
        return next
      })
      if (open === id) setOpen(null)
      setDeleting(null)
      setMsg("Đã xóa bài viết của bạn.")
    } catch (err) {
      setDeleting(null)
      setError(getErrorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  const savePostEdit = async (id: number, content: string, type: number) => {
    setBusy(true)
    setError("")
    try {
      await apiClient.put(`/community/posts/${id}`, { content, type }, { timeout: 60000 })
      setEditing(null)
      await loadPosts()
      setMsg("Đã cập nhật bài viết thành công.")
    } catch (err) {
      const errorMsg = getErrorMessage(err) || "Không thể cập nhật bài viết."
      throw new Error(errorMsg)
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="theme-pro min-h-[calc(100vh-72px)] flex-1 bg-snow">
      {/* Header Banner */}
      <section className="border-b border-[#E2E8F0] bg-white">
        <div className="mx-auto max-w-7xl px-5 pt-6 pb-0 sm:px-8">
          <div className="flex flex-col justify-between gap-4 sm:flex-row sm:items-center">
            {/* Tiêu đề & phụ đề */}
            <div className="flex items-center gap-3">
              <span className="grid size-11 shrink-0 place-items-center rounded-xl border border-blue-200 bg-blue-50 text-[#2563EB]">
                <Icon name="people" className="size-5" />
              </span>
              <div>
                <h1 className="font-display text-xl font-bold tracking-tight text-[#111827] sm:text-[22px]">
                  Cộng đồng CampusJob
                </h1>
                <p className="mt-0.5 text-xs sm:text-sm text-[#64748B]">
                  Chia sẻ kinh nghiệm và tìm việc làm thêm an toàn.
                </p>
              </div>
            </div>

            {/* Thanh tìm kiếm & nút + Đăng bài */}
            <div className="flex items-center gap-2.5">
              <div className="relative w-full sm:w-64">
                <span className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-[#64748B]">
                  <Icon name="search" className="size-4" />
                </span>
                <input
                  aria-label="Tìm bài viết"
                  value={query}
                  onChange={(e) => setQuery(e.target.value)}
                  placeholder="Tìm bài viết…"
                  className="w-full rounded-xl border border-[#E2E8F0] bg-white py-2 pl-9 pr-9 text-xs sm:text-sm text-[#111827] outline-none placeholder:text-[#64748B] focus:border-[#2563EB] focus:ring-2 focus:ring-[#2563EB]/15 transition"
                />
                {query && (
                  <button
                    type="button"
                    aria-label="Xóa tìm kiếm bài viết"
                    onClick={() => setQuery("")}
                    className="absolute right-3 top-1/2 -translate-y-1/2 text-[#64748B] hover:text-[#2563EB]"
                  >
                    <Icon name="close" className="size-3.5" />
                  </button>
                )}
              </div>

              <button type="button" onClick={startPost} className={primary}>
                <Icon name="plus" className="size-4" />
                <span>Đăng bài</span>
              </button>
            </div>
          </div>

          {/* Hai Tab: Bảng tin & Bài viết của tôi */}
          <div className="mt-5 flex items-center gap-8 border-b border-transparent">
            <button
              type="button"
              onClick={() => setActiveTab("FEED")}
              className={`relative pb-3 text-sm font-bold transition cursor-pointer ${
                activeTab === "FEED" ? "text-[#2563EB]" : "text-[#64748B] hover:text-[#111827]"
              }`}
            >
              <span>Bảng tin</span>
              {activeTab === "FEED" && (
                <span className="absolute inset-x-0 bottom-0 h-0.5 bg-[#2563EB] rounded-full" />
              )}
            </button>

            <button
              type="button"
              onClick={() => {
                if (!user) {
                  window.location.hash = "#/login?next=community"
                  return
                }
                setActiveTab("MY_POSTS")
              }}
              className={`relative flex items-center gap-1.5 pb-3 text-sm font-bold transition cursor-pointer ${
                activeTab === "MY_POSTS" ? "text-[#2563EB]" : "text-[#64748B] hover:text-[#111827]"
              }`}
            >
              <span>Bài viết của tôi</span>
              {hasPendingOrHiddenOwnPosts && (
                <span className="size-2 rounded-full bg-amber-500 ring-2 ring-white" />
              )}
              {activeTab === "MY_POSTS" && (
                <span className="absolute inset-x-0 bottom-0 h-0.5 bg-[#2563EB] rounded-full" />
              )}
            </button>
          </div>
        </div>
      </section>

      {/* Main Content Layout: Cột chính bên trái (~70%), Cột phụ bên phải (~30%) */}
      <div className="mx-auto grid max-w-7xl items-start gap-7 px-5 py-6 sm:px-8 lg:grid-cols-[minmax(0,1fr)_320px]">
        {/* Cột trái: Bảng tin chính */}
        <main className="min-w-0" aria-label="Nội dung bài viết">
          {/* Hàng bộ lọc chủ đề & Sắp xếp trên cùng một hàng ngay trên danh sách */}
          <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
            {/* Bộ lọc chủ đề */}
            <div className="flex flex-wrap items-center gap-2" aria-label="Chủ đề bài viết">
              <button
                type="button"
                onClick={() => setCategory("ALL")}
                aria-pressed={category === "ALL"}
                className={`inline-flex items-center gap-1.5 rounded-full px-3.5 py-1.5 text-xs sm:text-sm font-medium transition cursor-pointer ${
                  category === "ALL"
                    ? "bg-[#2563EB] text-white shadow-xs font-semibold"
                    : "border border-[#E2E8F0] bg-white text-[#64748B] hover:border-[#CBD5E1] hover:text-[#111827]"
                }`}
              >
                Tất cả
              </button>
              {categories.map((item) => {
                const isSelected = category === item.id
                return (
                  <button
                    key={item.id}
                    type="button"
                    onClick={() => setCategory(item.id)}
                    aria-pressed={isSelected}
                    className={`inline-flex items-center gap-1.5 rounded-full border px-3.5 py-1.5 text-xs sm:text-sm font-medium transition cursor-pointer ${
                      isSelected ? item.chipActive : item.chipIdle
                    }`}
                  >
                    <span className={`size-1.5 rounded-full ${item.dot}`} />
                    <span>{item.label}</span>
                  </button>
                )
              })}
            </div>

            {/* Sắp xếp */}
            <div className="flex items-center gap-2 shrink-0">
              <CommunitySortMenu value={sort} onChange={setSort} />
            </div>
          </div>

          {/* Toast Notifications */}
          <div className="fixed top-6 left-1/2 -translate-x-1/2 z-50 flex flex-col items-center gap-2 pointer-events-none px-4 max-w-md w-full">
            {msg && (
              <div
                role="status"
                className={`pointer-events-auto flex w-auto max-w-full items-center gap-3 rounded-2xl border border-emerald-200/90 bg-white/95 px-5 py-3 text-sm font-semibold text-emerald-900 shadow-2xl backdrop-blur-md transition-all duration-500 ${
                  msgFading
                    ? "opacity-0 -translate-y-3 scale-95"
                    : "opacity-100 translate-y-0 scale-100 animate-in fade-in slide-in-from-top-4"
                }`}
              >
                <span className="grid size-6 place-items-center rounded-full bg-emerald-100 text-emerald-600 shrink-0">
                  <svg viewBox="0 0 20 20" className="size-4" fill="currentColor">
                    <path
                      fillRule="evenodd"
                      d="M16.707 5.293a1 1 0 010 1.414l-8 8a1 1 0 01-1.414 0l-4-4a1 1 0 011.414-1.414L8 12.586l7.293-7.293a1 1 0 011.414 0z"
                      clipRule="evenodd"
                    />
                  </svg>
                </span>
                <span className="leading-snug">{msg}</span>
                <button
                  type="button"
                  title="Đóng thông báo"
                  onClick={() => setMsg("")}
                  className="ml-2 text-emerald-800/50 hover:text-emerald-950 font-bold cursor-pointer"
                >
                  ✕
                </button>
              </div>
            )}

            {error && (
              <div
                role="alert"
                className={`pointer-events-auto flex w-auto max-w-full items-center gap-3 rounded-2xl border border-danger/30 bg-white/95 px-5 py-3 text-sm font-semibold text-danger shadow-2xl backdrop-blur-md transition-all duration-500 ${
                  errorFading
                    ? "opacity-0 -translate-y-3 scale-95"
                    : "opacity-100 translate-y-0 scale-100 animate-in fade-in slide-in-from-top-4"
                }`}
              >
                <span className="grid size-6 place-items-center rounded-full bg-danger/10 text-danger shrink-0">
                  <svg viewBox="0 0 20 20" className="size-4" fill="currentColor">
                    <path
                      fillRule="evenodd"
                      d="M10 18a8 8 0 100-16 8 8 0 000 16zM8.707 7.293a1 1 0 00-1.414 1.414L8.586 10l-1.293 1.293a1 1 0 101.414 1.414L10 11.414l1.293 1.293a1 1 0 001.414-1.414L11.414 10l1.293-1.293a1 1 0 00-1.414-1.414L10 8.586 8.707 7.293z"
                      clipRule="evenodd"
                    />
                  </svg>
                </span>
                <span className="leading-snug">{error}</span>
                <button
                  type="button"
                  title="Đóng thông báo"
                  onClick={() => setError("")}
                  className="ml-2 text-danger/50 hover:text-danger font-bold cursor-pointer"
                >
                  ✕
                </button>
              </div>
            )}
          </div>

          {/* Danh sách bài viết */}
          <div className="grid gap-4">
            {visiblePosts.map((post) => {
              const postCategory = categoryOf(post)
              const rawLines = post.content.split("\n")
              const hasMultiLines = rawLines.length > 1
              const title = rawLines[0] || post.content
              const body = rawLines.slice(1).join("\n").trim()
              const isHtml = post.content.includes("<") && post.content.includes(">")
              const isOwnPost = post.authorId === user?.id
              const modInfo = getPostModerationInfo(post)

              return (
                <article
                  key={post.id}
                  id={"post-" + post.id}
                  className={`${panel} p-4 sm:p-5 transition-all hover:shadow-md min-w-0 overflow-hidden font-facebook`}
                >
                  {/* Trạng thái kiểm duyệt: Trong tab Bài viết của tôi, hiển thị rõ ràng và gọn gàng */}
                  {activeTab === "MY_POSTS" && (
                    <div className="mb-3.5">
                      {post.isHidden && post.moderationStatus === "PENDING_REVIEW" ? (
                        <div className="flex flex-col gap-1 rounded-xl border border-amber-200 bg-amber-50/70 p-3 text-xs text-amber-950">
                          <div className="flex items-center gap-2">
                            <span className="inline-flex items-center gap-1.5 rounded-md bg-amber-100 px-2 py-0.5 text-[11px] font-bold text-amber-700">
                              <span className="size-1.5 rounded-full bg-amber-500 animate-pulse" />
                              Đang chờ duyệt
                            </span>
                            <span className="text-slate-400">·</span>
                            <span className="text-slate-500 font-medium">Chỉ bạn thấy bài này</span>
                          </div>
                          <p className="mt-0.5 text-amber-900/90 leading-relaxed">
                            {modInfo.reason ? (
                              <>
                                <span className="font-semibold text-amber-950">Lý do chờ duyệt:</span> {modInfo.reason}
                              </>
                            ) : (
                              "Bài viết đã được gửi và đang chờ ban quản lý kiểm duyệt theo quy chuẩn cộng đồng."
                            )}
                          </p>
                          {modInfo.evidence && (
                            <p className="text-[11px] text-amber-800/80">
                              <span className="font-semibold">Nội dung nghi vấn:</span> “{modInfo.evidence}”
                            </p>
                          )}
                        </div>
                      ) : post.isHidden ? (
                        <div className="flex flex-col gap-1.5 rounded-xl border border-rose-200 bg-rose-50/70 p-3 text-xs text-rose-950">
                          <div className="flex items-center gap-2">
                            <span className="inline-flex items-center gap-1.5 rounded-md bg-rose-100 px-2 py-0.5 text-[11px] font-bold text-rose-700">
                              <span className="size-1.5 rounded-full bg-rose-500" />
                              Đã bị ẩn
                            </span>
                            <span className="text-slate-400">·</span>
                            <span className="text-slate-500 font-medium">Chỉ bạn thấy bài này</span>
                          </div>
                          <p className="mt-0.5 text-rose-900/90 leading-relaxed">
                            <span className="font-semibold text-rose-950">Lý do vi phạm:</span>{" "}
                            {modInfo.reason || "Nội dung vi phạm quy chuẩn cộng đồng theo quyết định của ban quản lý."}
                          </p>
                          {modInfo.evidence && (
                            <div className="rounded-lg bg-rose-100/70 px-2.5 py-1.5 text-[11px] text-rose-900">
                              <span className="font-semibold">Từ ngữ / dấu hiệu vi phạm:</span> “{modInfo.evidence}”
                            </div>
                          )}
                        </div>
                      ) : (
                        <div className="flex items-center justify-between pb-1">
                          <span className="inline-flex items-center gap-1.5 rounded-full bg-emerald-50 px-2.5 py-0.5 text-xs font-semibold text-emerald-700 ring-1 ring-emerald-600/20">
                            <span className="size-1.5 rounded-full bg-emerald-500" />
                            Đã công khai
                          </span>
                        </div>
                      )}
                    </div>
                  )}

                  {/* Header tác giả & Menu ⋯ */}
                  <div className="flex items-center justify-between gap-3">
                    <div className="flex items-center gap-3 min-w-0">
                      <span
                        className={`grid size-10 shrink-0 place-items-center rounded-full text-sm font-bold ${avatarTone(
                          post.authorName
                        )}`}
                      >
                        {initials(post.authorName)}
                      </span>
                      <div className="min-w-0 flex-1">
                        <div className="flex items-center gap-2 flex-wrap">
                          <p className="truncate text-[15px] font-semibold text-[#050505] leading-snug">
                            {post.authorName}
                          </p>
                          {(() => {
                            const roleInfo = formatRoleBadge(post.authorRole, post.authorId, post.authorName)
                            if (!roleInfo) return null
                            return (
                              <span className={`inline-flex items-center rounded-md border px-1.5 py-0.5 text-[11px] font-semibold leading-none shadow-2xs ${roleInfo.badgeClass}`}>
                                {roleInfo.label}
                              </span>
                            )
                          })()}
                        </div>
                        <time
                          dateTime={post.createdAtUtc}
                          title="Giờ đăng"
                          className="mt-0.5 block text-xs text-[#65676B]"
                        >
                          {formatRelativeTime(post.createdAtUtc)}
                        </time>
                      </div>
                    </div>

                    <div className="flex items-center gap-2">
                      {postCategory && (
                        <button
                          onClick={() => setCategory(postCategory.id)}
                          className={`rounded-full px-2.5 py-0.5 text-xs font-semibold transition hover:opacity-90 cursor-pointer ${postCategory.color}`}
                        >
                          {postCategory.label}
                        </button>
                      )}

                      {/* Nút tùy chọn ⋯ (chỉ hiển thị khi đã đăng nhập và có thao tác trong menu) */}
                      {user && (!isOwnPost || activeTab !== "MY_POSTS") && (
                        <div className="relative">
                          <button
                            type="button"
                            title="Tùy chọn"
                            onClick={() =>
                              setActionMenuPostId(actionMenuPostId === post.id ? null : post.id)
                            }
                            className="grid size-8 place-items-center rounded-full text-slate-400 hover:bg-slate-100 hover:text-slate-700 transition cursor-pointer"
                          >
                            <Icon name="dots" className="size-4" />
                          </button>

                          {actionMenuPostId === post.id && (
                            <>
                              <div
                                className="fixed inset-0 z-20"
                                onClick={() => setActionMenuPostId(null)}
                              />
                              <div className="absolute right-0 top-full mt-1 z-30 w-44 rounded-xl border border-slate-200 bg-white py-1 shadow-lg ring-1 ring-black/5 animate-in fade-in zoom-in-95 duration-100">
                                {isOwnPost ? (
                                  <>
                                    <button
                                      type="button"
                                      onClick={() => {
                                        setActionMenuPostId(null)
                                        setEditing(post)
                                      }}
                                      className="flex w-full items-center gap-2 px-3.5 py-2 text-xs font-medium text-slate-700 hover:bg-slate-50 cursor-pointer"
                                    >
                                      <Icon name="pencil" className="size-3.5 text-blue-600" />
                                      <span>Chỉnh sửa bài viết</span>
                                    </button>
                                    <button
                                      type="button"
                                      onClick={() => {
                                        setActionMenuPostId(null)
                                        setDeleting(post)
                                      }}
                                      className="flex w-full items-center gap-2 px-3.5 py-2 text-xs font-medium text-rose-600 hover:bg-rose-50 cursor-pointer"
                                    >
                                      <Icon name="trash" className="size-3.5 text-rose-500" />
                                      <span>Xóa bài viết</span>
                                    </button>
                                  </>
                                ) : user ? (
                                  <button
                                    type="button"
                                    onClick={() => {
                                      setActionMenuPostId(null)
                                      openReport("POST", post.id)
                                    }}
                                    className="flex w-full items-center gap-2 px-3.5 py-2 text-xs font-medium text-slate-700 hover:bg-slate-50 cursor-pointer"
                                  >
                                    <Icon name="alert" className="size-3.5 text-amber-500" />
                                    <span>Báo cáo bài viết</span>
                                  </button>
                                ) : null}
                              </div>
                            </>
                          )}
                        </div>
                      )}
                    </div>
                  </div>

                  {/* Nội dung bài viết */}
                  <div className="mt-3 min-w-0 overflow-hidden">
                    {isHtml ? (
                      <div
                        className="prose prose-sm max-w-none text-[#050505] font-facebook leading-[1.45] break-words [overflow-wrap:break-word] [&_img]:my-3 [&_img]:max-h-96 [&_img]:rounded-2xl [&_img]:border [&_img]:border-rule/50 [&_img]:shadow-sm [&_ul]:list-disc [&_ul]:pl-5 [&_ol]:list-decimal [&_ol]:pl-5 [&_blockquote]:border-l-4 [&_blockquote]:border-brand/40 [&_blockquote]:pl-3 [&_blockquote]:italic"
                        dangerouslySetInnerHTML={{ __html: post.content }}
                      />
                    ) : hasMultiLines ? (
                      <>
                        <h2 className="font-facebook text-base sm:text-[17px] font-bold leading-snug text-[#050505] break-words [overflow-wrap:break-word]">
                          {title}
                        </h2>
                        {body.length > 0 && (
                          <p className="mt-2 whitespace-pre-line text-[15px] font-facebook leading-[1.45] text-[#050505] break-words [overflow-wrap:break-word]">
                            {body}
                          </p>
                        )}
                      </>
                    ) : (
                      <p className="whitespace-pre-line text-[15px] font-facebook leading-[1.45] text-[#050505] break-words [overflow-wrap:break-word]">
                        {post.content}
                      </p>
                    )}
                  </div>

                  {/* Footer của bài viết */}
                  <div className="mt-3.5 flex items-center justify-between gap-4 border-t border-rule/40 pt-3 text-xs font-medium text-ink-soft">
                    <div className="flex items-center gap-2 sm:gap-3">
                      {!post.isHidden ? (
                        <>
                          {/* Nút Thích bài viết */}
                          <button
                            type="button"
                            aria-label={likedPostIds.has(post.id) ? "Bỏ thích" : "Thích bài viết"}
                            onClick={() => void toggleLike(post.id)}
                            className={`inline-flex items-center gap-1.5 rounded-lg px-2.5 py-1 text-xs font-semibold transition cursor-pointer ${
                              likedPostIds.has(post.id)
                                ? "bg-rose-50 text-rose-600 hover:bg-rose-100"
                                : "text-ink-soft hover:bg-slate-100 hover:text-rose-600"
                            }`}
                          >
                            <Icon
                              name="heart"
                              className="size-4 transition-transform active:scale-125"
                              fill={likedPostIds.has(post.id) ? "currentColor" : "none"}
                            />
                            <span>{post.likeCount > 0 ? post.likeCount : "Thích"}</span>
                          </button>

                          {/* Nút Bình luận */}
                          <button
                            type="button"
                            aria-expanded={open === post.id}
                            className="inline-flex items-center gap-2 rounded-lg px-2 py-1 transition hover:bg-slate-100 hover:text-brand cursor-pointer"
                            onClick={() => void toggleComments(post.id)}
                          >
                            <Icon name="comment" className="size-4" />
                            <span>Bình luận ({post.commentCount})</span>
                          </button>
                        </>
                      ) : (
                        <span className="text-xs text-slate-400 italic">Bài viết chưa công khai</span>
                      )}
                    </div>

                    {/* Thao tác Chỉnh sửa & Xóa bài viết trong tab Bài viết của tôi */}
                    {isOwnPost && activeTab === "MY_POSTS" && (
                      <div className="flex items-center gap-2">
                        <button
                          type="button"
                          className="inline-flex items-center gap-1.5 rounded-xl border border-rose-200 bg-rose-50/80 px-3 py-1.5 text-xs font-semibold text-rose-700 transition hover:bg-rose-100 cursor-pointer"
                          onClick={() => setDeleting(post)}
                        >
                          <Icon name="trash" className="size-3.5 text-rose-600" />
                          <span>Xóa bài viết</span>
                        </button>
                        <button
                          type="button"
                          className="inline-flex items-center gap-1.5 rounded-xl border border-blue-200 bg-blue-50/80 px-3 py-1.5 text-xs font-semibold text-[#1D4ED8] transition hover:bg-blue-100 cursor-pointer"
                          onClick={() => setEditing(post)}
                        >
                          <Icon name="pencil" className="size-3.5 text-[#2563EB]" />
                          <span>Chỉnh sửa</span>
                        </button>
                      </div>
                    )}
                  </div>

                  {/* Phần bình luận */}
                  {!post.isHidden && open === post.id && (
                    <div className="mt-4 space-y-4 border-t border-rule/40 pt-4">
                      {/* Danh sách bình luận */}
                      <div className="space-y-4">
                        {(comments[post.id] ?? []).length === 0 ? (
                          <p className="py-2 text-center text-xs text-ink-soft/60">
                            Chưa có bình luận nào. Hãy là người đầu tiên chia sẻ suy nghĩ của bạn!
                          </p>
                        ) : (
                          (() => {
                            const postComments = (comments[post.id] ?? []).filter(
                              (c): c is Comment => Boolean(c && typeof c === "object" && c.id && c.content)
                            )
                            const knownNames = Array.from(
                              new Set([
                                post.authorName,
                                ...(user?.name ? [user.name] : []),
                                ...postComments.map((c) => getCommentAuthor(c, post)),
                              ])
                            ).filter(Boolean)

                            return postComments.map((comment) => {
                              const commentAuthor = getCommentAuthor(comment, post)
                              const isAuthor = comment.userId === post.authorId
                              const isOwnComment = Boolean(
                                user?.id && comment.userId && user.id.toLowerCase() === comment.userId.toLowerCase()
                              )
                              const isEditingThisComment =
                                editingComment?.postId === post.id && editingComment?.commentId === comment.id
                              const timeDisplay = formatRelativeTime(comment.createdAtUtc)
                              const isReply = Boolean(comment.content?.trim().startsWith("@"))

                              return (
                                <div
                                  key={comment.id}
                                  className={`flex items-start gap-3 transition-colors ${
                                    isReply ? "ml-9 sm:ml-12" : ""
                                  }`}
                                >
                                  {/* Avatar */}
                                  <span
                                    className={`shrink-0 grid place-items-center rounded-full font-bold ${avatarTone(
                                      commentAuthor
                                    )} ${isReply ? "size-7 sm:size-8 text-[11px]" : "size-8 sm:size-9 text-xs"}`}
                                  >
                                    {initials(commentAuthor)}
                                  </span>

                                  {/* Khung nội dung comment */}
                                  <div className="min-w-0 flex-1">
                                    <div className="flex flex-wrap items-center gap-1.5 text-xs">
                                      <span className="font-semibold text-[#050505] text-[13.5px]">
                                        {commentAuthor}
                                      </span>
                                      {(() => {
                                        const roleInfo = formatRoleBadge(comment.userRole, comment.userId, commentAuthor)
                                        if (!roleInfo) return null
                                        return (
                                          <span className={`inline-flex items-center rounded border px-1.5 py-0.5 text-[10px] font-semibold leading-none ${roleInfo.badgeClass}`}>
                                            {roleInfo.label}
                                          </span>
                                        )
                                      })()}
                                      <span className="text-slate-400">·</span>
                                      <span
                                        className="text-xs text-[#64748B]"
                                        title={comment.createdAtUtc ? formatCommunityTime(comment.createdAtUtc) : ""}
                                      >
                                        {timeDisplay}
                                      </span>
                                      {isAuthor && (
                                        <>
                                          <span className="text-slate-400">·</span>
                                          <span className="inline-flex items-center gap-1 rounded-full bg-slate-100 px-2 py-0.5 text-[11px] font-semibold text-slate-700 ring-1 ring-slate-300/60">
                                            <svg className="size-3 text-slate-600" viewBox="0 0 24 24" fill="currentColor">
                                              <path d="M12 14c1.66 0 3-1.34 3-3V5c0-1.66-1.34-3-3-3S9 3.34 9 5v6c0 1.66 1.34 3 3 3z" />
                                              <path d="M17 11c0 2.76-2.24 5-5 5s-5-2.24-5-5H5c0 3.53 2.61 6.43 6 6.92V21h2v-3.08c3.39-.49 6-3.39 6-6.92h-2z" />
                                            </svg>
                                            Author
                                          </span>
                                        </>
                                      )}
                                    </div>

                                    {/* Nội dung bình luận hoặc form chỉnh sửa trực tiếp */}
                                    {isEditingThisComment ? (
                                      <form
                                        onSubmit={(e) => void saveCommentEdit(e, post.id, comment.id)}
                                        className="mt-1.5 space-y-2 rounded-xl border border-blue-200 bg-slate-50/70 p-2.5"
                                      >
                                        <div className="relative">
                                          <input
                                            ref={editCommentInputRef}
                                            type="text"
                                            aria-label="Chỉnh sửa bình luận"
                                            maxLength={200}
                                            value={editCommentText}
                                            disabled={savingCommentId === comment.id}
                                            onChange={(e) => setEditCommentText(e.target.value)}
                                            onKeyDown={(e) => {
                                              if (e.key === "Escape") {
                                                e.preventDefault()
                                                setCommentEmojiTarget(null)
                                                cancelEditComment()
                                              }
                                            }}
                                            placeholder="Nhập nội dung bình luận..."
                                            className="w-full rounded-lg border border-[#CBD5E1] bg-white pl-3 pr-9 py-1.5 text-[13.5px] text-[#050505] outline-none focus:border-[#2563EB] focus:ring-2 focus:ring-[#2563EB]/15"
                                          />
                                          <button
                                            type="button"
                                            title="Chèn biểu tượng cảm xúc"
                                            aria-label="Chèn biểu tượng cảm xúc"
                                            disabled={savingCommentId === comment.id}
                                            onClick={() =>
                                              setCommentEmojiTarget((cur) =>
                                                cur?.kind === "edit" && cur.commentId === comment.id
                                                  ? null
                                                  : { kind: "edit", commentId: comment.id }
                                              )
                                            }
                                            className="absolute right-2 top-1/2 -translate-y-1/2 grid size-6 place-items-center rounded-md text-[#64748B] hover:bg-slate-100 hover:text-[#2563EB] cursor-pointer transition"
                                          >
                                            <Icon name="smile" className="size-4" />
                                          </button>

                                          {commentEmojiTarget?.kind === "edit" &&
                                            commentEmojiTarget.commentId === comment.id && (
                                              <div className="absolute right-0 bottom-full mb-1.5 z-30 flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-2 py-1.5 shadow-lg ring-1 ring-black/5">
                                                {commentEmojis.map((em) => (
                                                  <button
                                                    key={em}
                                                    type="button"
                                                    onClick={() => appendCommentEmoji(em)}
                                                    className="grid size-7 place-items-center rounded-lg text-base hover:bg-slate-100 cursor-pointer transition"
                                                  >
                                                    {em}
                                                  </button>
                                                ))}
                                              </div>
                                            )}
                                        </div>
                                        <div className="flex items-center justify-between gap-2 text-[11px]">
                                          <span
                                            className={
                                              editCommentText.length >= 190 ? "text-amber-600 font-medium" : "text-[#64748B]"
                                            }
                                          >
                                            {editCommentText.length}/200 ký tự
                                          </span>
                                          <div className="flex items-center gap-2">
                                            <button
                                              type="button"
                                              disabled={savingCommentId === comment.id}
                                              onClick={() => {
                                                setCommentEmojiTarget(null)
                                                cancelEditComment()
                                              }}
                                              className="inline-flex items-center gap-1 rounded-lg border border-slate-200 bg-white px-2.5 py-1 text-xs font-semibold text-slate-600 hover:bg-slate-100 disabled:opacity-50 cursor-pointer transition"
                                            >
                                              <Icon name="close" className="size-3.5" />
                                              <span>Hủy</span>
                                            </button>
                                            <button
                                              type="submit"
                                              disabled={savingCommentId === comment.id || !editCommentText.trim()}
                                              className="inline-flex items-center gap-1 rounded-lg bg-[#2563EB] px-3 py-1 text-xs font-semibold text-white hover:bg-[#1D4ED8] disabled:opacity-50 cursor-pointer transition"
                                            >
                                              <Icon name="check" className="size-3.5" />
                                              <span>{savingCommentId === comment.id ? "Đang lưu..." : "Lưu"}</span>
                                            </button>
                                          </div>
                                        </div>
                                      </form>
                                    ) : (
                                      <>
                                        {renderCommentContent(comment.content, knownNames)}

                                        {/* Nút thao tác */}
                                        <div className="mt-1.5 flex flex-wrap items-center gap-3.5 text-xs font-semibold text-ink-soft">
                                          {canPost && (
                                            <button
                                              type="button"
                                              onClick={() => handleReply(comment, post)}
                                              className="inline-flex items-center gap-1 text-ink-soft hover:text-navy hover:underline cursor-pointer transition"
                                            >
                                              <Icon name="reply" className="size-3.5" />
                                              <span>Trả lời</span>
                                            </button>
                                          )}
                                          {isOwnComment ? (
                                            <>
                                              <button
                                                type="button"
                                                onClick={() => {
                                                  setCommentEmojiTarget(null)
                                                  startEditComment(post.id, comment)
                                                }}
                                                className="inline-flex items-center gap-1 text-ink-soft/80 hover:text-brand hover:underline cursor-pointer transition font-medium"
                                              >
                                                <Icon name="pencil" className="size-3.5" />
                                                <span>Chỉnh sửa</span>
                                              </button>
                                              <button
                                                type="button"
                                                onClick={() => void deleteComment(post.id, comment.id)}
                                                className="inline-flex items-center gap-1 text-ink-soft/70 hover:text-danger cursor-pointer transition font-normal"
                                              >
                                                <Icon name="trash" className="size-3.5" />
                                                <span>Xóa</span>
                                              </button>
                                            </>
                                          ) : user ? (
                                            <button
                                              type="button"
                                              onClick={() => openReport("COMMENT", comment.id)}
                                              className="inline-flex items-center gap-1 text-ink-soft/70 hover:text-danger cursor-pointer transition font-normal"
                                            >
                                              <Icon name="alert" className="size-3.5" />
                                              <span>Báo cáo</span>
                                            </button>
                                          ) : null}
                                        </div>
                                      </>
                                    )}
                                  </div>
                                </div>
                              )
                            })
                          })()
                        )}
                      </div>

                      {/* Khung nhập bình luận mới */}
                      {canPost && (
                        <div className="pt-2">
                          {replyingTo && (
                            <div className="mb-2 flex items-center justify-between rounded-xl bg-sky/50 px-3 py-1.5 text-xs text-brand">
                              <span className="flex items-center gap-1.5">
                                <svg
                                  className="size-3.5"
                                  viewBox="0 0 24 24"
                                  fill="none"
                                  stroke="currentColor"
                                  strokeWidth="2"
                                >
                                  <path d="M9 14 4 9l5-5" />
                                  <path d="M4 9h10.5a5.5 5.5 0 0 1 5.5 5.5v2.5" />
                                </svg>
                                Đang trả lời <b className="text-navy">@{replyingTo.authorName}</b>
                              </span>
                              <button
                                type="button"
                                onClick={() => {
                                  setReplyingTo(null)
                                  setReply("")
                                }}
                                className="text-ink-soft hover:text-danger cursor-pointer text-sm font-bold"
                              >
                                ✕
                              </button>
                            </div>
                          )}
                          <form
                            onSubmit={(e) => {
                              setCommentEmojiTarget(null)
                              void sendComment(e, post.id)
                            }}
                            className="flex items-start gap-2.5"
                          >
                            <span
                              className={`grid size-8 shrink-0 place-items-center rounded-full text-xs font-bold mt-0.5 ${avatarTone(
                                user?.name
                              )}`}
                            >
                              {user ? initials(user.name) : <Icon name="people" className="size-4" />}
                            </span>
                            <div className="flex-1 flex items-center gap-2">
                              <div className="relative flex-1">
                                <input
                                  ref={replyInputRef}
                                  aria-label="Bình luận"
                                  maxLength={200}
                                  value={reply}
                                  onChange={(e) => setReply(e.target.value)}
                                  onKeyDown={(e) => {
                                    if (e.key === "Escape") setCommentEmojiTarget(null)
                                  }}
                                  placeholder="Viết bình luận…"
                                  className="w-full rounded-lg border border-[#E2E8F0] bg-white pl-4 pr-10 py-2 text-sm text-[#111827] placeholder:text-[#64748B] outline-none transition focus:border-[#2563EB] focus:ring-2 focus:ring-[#2563EB]/15"
                                />
                                <button
                                  type="button"
                                  title="Chèn biểu tượng cảm xúc"
                                  aria-label="Chèn biểu tượng cảm xúc"
                                  onClick={() =>
                                    setCommentEmojiTarget((cur) =>
                                      cur?.kind === "new" && cur.postId === post.id
                                        ? null
                                        : { kind: "new", postId: post.id }
                                    )
                                  }
                                  className="absolute right-2.5 top-1/2 -translate-y-1/2 grid size-7 place-items-center rounded-md text-[#64748B] hover:bg-slate-100 hover:text-[#2563EB] cursor-pointer transition"
                                >
                                  <Icon name="smile" className="size-4" />
                                </button>

                                {commentEmojiTarget?.kind === "new" &&
                                  commentEmojiTarget.postId === post.id && (
                                    <div className="absolute right-0 bottom-full mb-1.5 z-30 flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-2 py-1.5 shadow-lg ring-1 ring-black/5">
                                      {commentEmojis.map((em) => (
                                        <button
                                          key={em}
                                          type="button"
                                          onClick={() => appendCommentEmoji(em)}
                                          className="grid size-7 place-items-center rounded-lg text-base hover:bg-slate-100 cursor-pointer transition"
                                        >
                                          {em}
                                        </button>
                                      ))}
                                    </div>
                                  )}
                              </div>
                              <button
                                type="submit"
                                disabled={busy || !reply.trim()}
                                className="inline-flex items-center gap-1.5 rounded-lg bg-[#2563EB] px-4 py-2 text-xs font-semibold text-white transition hover:bg-[#1D4ED8] disabled:opacity-50 cursor-pointer"
                              >
                                <Icon name="send" className="size-3.5" />
                                <span>Gửi</span>
                              </button>
                            </div>
                          </form>
                        </div>
                      )}
                    </div>
                  )}
                </article>
              )
            })}

            {/* Xem thêm / Tải thêm theo phân trang Backend */}
            {activeTab === "FEED" && hasMore && (
              <div ref={observerTargetRef} className="pt-2 pb-4 text-center">
                <button
                  type="button"
                  disabled={loadingMore}
                  onClick={() => void loadMorePosts()}
                  className="inline-flex items-center gap-2 rounded-xl border border-slate-200 bg-white px-5 py-2.5 text-xs font-semibold text-slate-700 shadow-2xs hover:bg-slate-50 hover:border-slate-300 disabled:opacity-50 cursor-pointer transition"
                >
                  {loadingMore ? (
                    <>
                      <span className="size-3.5 border-2 border-brand border-t-transparent rounded-full animate-spin" />
                      <span>Đang tải thêm bài viết…</span>
                    </>
                  ) : (
                    <>
                      <Icon name="plus" className="size-3.5" />
                      <span>Xem thêm bài viết</span>
                    </>
                  )}
                </button>
              </div>
            )}

            {activeTab === "FEED" && !hasMore && !loading && visiblePosts.length > 0 && (
              <p className="py-6 text-center text-xs text-[#64748B]">
                Đã hiển thị tất cả bài viết chia sẻ.
              </p>
            )}

            {loading && (
              <div role="status" className={`${panel} p-12 text-center text-sm text-ink-soft`}>
                Đang tải các chia sẻ từ cộng đồng…
              </div>
            )}

            {!loading && !error && !visiblePosts.length && (
              <div className={`${panel} flex min-h-72 flex-col items-center justify-center px-6 py-12 text-center`}>
                <span className="mb-5 grid size-20 place-items-center rounded-full bg-sky/60 text-brand">
                  <Icon name="search" className="size-10" />
                </span>
                <h2 className="font-display text-lg font-bold text-navy">
                  {activeTab === "MY_POSTS"
                    ? "Bạn chưa có bài viết nào"
                    : posts.length
                    ? "Không tìm thấy bài viết"
                    : "Chưa có bài viết nào"}
                </h2>
                <p className="mt-2 text-sm text-ink-soft">
                  {activeTab === "MY_POSTS"
                    ? "Hãy là người đầu tiên chia sẻ kinh nghiệm hoặc cảnh báo tới cộng đồng!"
                    : posts.length
                    ? "Thử từ khóa khác hoặc xem tất cả chủ đề."
                    : "Hãy là người đầu tiên chia sẻ trong danh mục này!"}
                </p>
                <button
                  className={`${primary} mt-6`}
                  onClick={
                    activeTab === "MY_POSTS"
                      ? startPost
                      : posts.length
                      ? () => {
                          setQuery("")
                          setCategory("ALL")
                        }
                      : startPost
                  }
                >
                  {activeTab === "MY_POSTS"
                    ? "Tạo bài viết ngay"
                    : posts.length
                    ? "Xem tất cả bài viết"
                    : "Đăng bài ngay"}
                </button>
              </div>
            )}
          </div>
        </main>

        {/* Cột phải: Sidebar (Quy chuẩn cộng đồng, Bài viết của tôi tóm tắt, Top thành viên) */}
        <aside
          className="sticky top-[88px] self-start space-y-5 max-h-[calc(100vh-100px)] overflow-y-auto [scrollbar-width:none] [&::-webkit-scrollbar]:hidden"
          aria-label="Thông tin cộng đồng"
        >
          {/* Card 1: Quy chuẩn cộng đồng */}
          <section className="rounded-2xl border border-sky-100 bg-[#F0F7FF]/70 p-5 shadow-2xs">
            <div className="flex items-start gap-3.5">
              <span className="grid size-10 shrink-0 place-items-center rounded-xl bg-blue-100 text-[#2563EB] shadow-2xs">
                <Icon name="shield" className="size-5" />
              </span>
              <div>
                <h2 className="text-sm font-bold text-slate-900">Quy chuẩn cộng đồng</h2>
                <p className="mt-1 text-xs text-slate-600 leading-relaxed">
                  Chia sẻ đúng sự thật và tôn trọng người khác.
                </p>
                <button
                  type="button"
                  onClick={() => setShowGuidelines(true)}
                  className="mt-3 inline-flex items-center text-xs font-semibold text-[#2563EB] hover:text-[#1D4ED8] hover:underline cursor-pointer"
                >
                  Xem quy chuẩn
                </button>
              </div>
            </div>
          </section>

          {/* Card 2: Tóm tắt bài viết của tôi (Hiển thị khi đã đăng nhập) */}
          {user && (
            <section className="rounded-2xl border border-slate-200 bg-white p-5 shadow-2xs">
              <h2 className="text-sm font-bold text-slate-900">Bài viết của tôi</h2>
              <p className="mt-1 flex items-center gap-1.5 text-xs text-slate-500">
                <Icon name="lock" className="size-3 text-slate-400" />
                <span>Chỉ bạn thấy mục này</span>
              </p>

              <div className="mt-3.5 space-y-2.5 text-xs">
                <div className="flex items-center justify-between">
                  <span className="flex items-center gap-2 font-medium text-slate-700">
                    <span className="size-1.5 rounded-full bg-amber-500" />
                    <span>Đang chờ duyệt</span>
                  </span>
                  <span className="rounded-md bg-slate-100 px-2 py-0.5 text-xs font-semibold text-slate-600 tabular-nums">
                    {pendingCount}
                  </span>
                </div>

                <div className="flex items-center justify-between">
                  <span className="flex items-center gap-2 font-medium text-slate-700">
                    <span className="size-1.5 rounded-full bg-rose-500" />
                    <span>Đã bị ẩn</span>
                  </span>
                  <span className="rounded-md bg-slate-100 px-2 py-0.5 text-xs font-semibold text-slate-600 tabular-nums">
                    {hiddenCount}
                  </span>
                </div>
              </div>

              <button
                type="button"
                onClick={() => setActiveTab("MY_POSTS")}
                className="mt-4 inline-flex items-center text-xs font-semibold text-[#2563EB] hover:text-[#1D4ED8] hover:underline cursor-pointer"
              >
                Xem bài viết của tôi
              </button>
            </section>
          )}

          {/* Card 3: Top thành viên năng động */}
          <section className="rounded-2xl border border-slate-200 bg-white p-5 shadow-2xs">
            <h2 className="flex items-center gap-2 text-sm font-bold text-[#111827]">
              <span className="grid size-8 place-items-center rounded-xl bg-[#FEF3C7] text-[#D97706]">
                <Icon name="award" />
              </span>
              Top thành viên năng động
            </h2>
            <div className="mt-4 space-y-3.5">
              {members.map((member, index) => (
                <div key={member.name + index} className="flex items-center gap-3">
                  <span
                    className={`grid size-8 shrink-0 place-items-center rounded-full text-xs font-bold ${avatarTone(
                      member.name
                    )}`}
                  >
                    {initials(member.name)}
                  </span>
                  <div className="min-w-0 flex-1">
                    <p className="truncate text-xs font-semibold text-[#111827]">{member.name}</p>
                    <p className="text-[11px] text-[#64748B]">{member.count} bài chia sẻ</p>
                  </div>
                  <span className="rounded-md bg-[#F1F5F9] px-2 py-0.5 text-[11px] font-semibold text-[#64748B]">
                    #{index + 1}
                  </span>
                </div>
              ))}
              {!members.length && (
                <p className="py-4 text-center text-xs text-[#64748B]">
                  {loading ? "Đang tải…" : "Chưa có dữ liệu"}
                </p>
              )}
            </div>
          </section>
        </aside>
      </div>

      {/* Modal tạo bài viết mới */}
      {compose && (
        <CommunityCreateDialog
          busy={busy}
          onCancel={() => setCompose(false)}
          onSubmit={handleCreatePost}
        />
      )}

      {/* Modal xem Quy chuẩn cộng đồng */}
      {showGuidelines && (
        <CommunityGuidelinesModal onClose={() => setShowGuidelines(false)} />
      )}

      {/* Modal xác nhận xóa bình luận */}
      <ConfirmDialog
        open={deletingCommentTarget !== null}
        title="Xác nhận xóa bình luận?"
        description="Bạn có chắc chắn muốn xóa bình luận này? Thao tác này không thể hoàn tác."
        confirmLabel="Xóa bình luận"
        cancelLabel="Hủy"
        tone="danger"
        busy={deletingCommentBusy}
        onClose={() => setDeletingCommentTarget(null)}
        onConfirm={() => void confirmDeleteComment()}
      />

      {/* Modal xác nhận xóa bài viết */}
      {deleting && (
        <CommunityDeleteDialog
          post={deleting}
          busy={busy}
          onCancel={() => setDeleting(null)}
          onConfirm={() => void deletePost()}
        />
      )}

      {/* Modal chỉnh sửa bài viết */}
      {editing && (
        <CommunityEditDialog
          post={editing}
          busy={busy}
          onCancel={() => setEditing(null)}
          onSave={savePostEdit}
        />
      )}

      {/* Modal báo cáo bài viết / bình luận */}
      {rep !== null && (
        <div
          className="theme-pro fixed inset-0 z-50 flex items-center justify-center p-3 sm:p-4 bg-slate-900/50 backdrop-blur-[2px] transition-opacity"
          role="dialog"
          aria-modal="true"
          aria-labelledby="report-modal-title"
          onClick={(e) => {
            if (e.target === e.currentTarget && !busy) setRep(null)
          }}
          onKeyDown={(e) => {
            if (e.key === "Escape" && !busy) setRep(null)
          }}
        >
          <div className="relative my-auto flex max-h-[min(90vh,680px)] sm:max-h-[min(92vh,740px)] w-full max-w-[500px] sm:max-w-[520px] flex-col rounded-2xl border border-rule/80 bg-white shadow-2xl overflow-hidden animate-in fade-in zoom-in-95 duration-150">
            {/* Header */}
            <div className="flex shrink-0 items-center justify-between border-b border-rule/60 bg-white px-5 py-3.5 sm:px-6 sm:py-4">
              <div className="flex items-center gap-3">
                <span className="grid size-9 place-items-center rounded-xl border border-rose-100 bg-rose-50 text-danger shrink-0">
                  <svg className="size-5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                    <path d="M4 15s1-1 4-1 5 2 8 2 4-1 4-1V3s-1 1-4 1-5-2-8-2-4 1-4 1z" />
                    <line x1="4" y1="22" x2="4" y2="15" />
                  </svg>
                </span>
                <div>
                  <h2 id="report-modal-title" className="font-display text-base sm:text-lg font-bold text-navy">
                    Báo cáo {repType === "POST" ? "bài viết" : "bình luận"}
                  </h2>
                  <p className="text-xs text-[#64748B] mt-0.5">
                    Ban quản lý sẽ xem xét báo cáo của bạn.
                  </p>
                </div>
              </div>
              <button
                type="button"
                onClick={() => setRep(null)}
                disabled={busy}
                className="grid size-8 place-items-center rounded-full text-ink-soft hover:bg-slate-100 hover:text-navy cursor-pointer transition disabled:opacity-40"
                title="Đóng"
                aria-label="Đóng"
              >
                <Icon name="close" className="size-4" />
              </button>
            </div>

            {/* Scrollable Body */}
            <div className="flex-1 overflow-y-auto px-5 py-3.5 sm:px-6 space-y-3.5 min-h-0">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-2">
                  Chọn lý do báo cáo:
                </label>
                {/* Gộp 5 mục vào 1 danh sách duy nhất có đường phân cách mảnh */}
                <div className="rounded-xl border border-slate-200/90 bg-white divide-y divide-slate-100 overflow-hidden shadow-2xs">
                  {reportOptions.map((opt) => {
                    const isSelected = selectedReason === opt.id
                    const isOther = opt.id === "Lý do khác"
                    return (
                      <div
                        key={opt.id}
                        onClick={() => {
                          if (selectedReason !== opt.id) {
                            if (selectedReason === "Lý do khác" || opt.id === "Lý do khác") {
                              setReportDetail("")
                              setShowOptionalDetail(false)
                            }
                            setSelectedReason(opt.id)
                          }
                          if (isOther) {
                            setTimeout(() => {
                              otherInputRef.current?.scrollIntoView({ behavior: "smooth", block: "nearest" })
                              otherInputRef.current?.focus()
                            }, 60)
                          }
                        }}
                        className={`transition cursor-pointer ${
                          isSelected ? "bg-[#EFF6FF]/70" : "bg-white hover:bg-slate-50/70"
                        }`}
                      >
                        <div className="flex w-full items-start gap-3 px-3.5 py-2.5">
                          {/* Nút radio đặt bên trái */}
                          <span
                            className={`size-4 rounded-full border-2 grid place-items-center mt-0.5 shrink-0 transition-colors ${
                              isSelected ? "border-brand bg-brand" : "border-slate-300 bg-white"
                            }`}
                          >
                            {isSelected && <span className="size-1.5 rounded-full bg-white" />}
                          </span>

                          <div className="flex-1 min-w-0">
                            <p className={`text-xs sm:text-sm font-semibold ${isSelected ? "text-brand" : "text-slate-800"}`}>
                              {opt.label}
                            </p>
                            <p className="text-[11px] sm:text-xs text-[#64748B] mt-0.5 leading-snug">
                              {opt.desc}
                            </p>
                          </div>
                        </div>

                        {/* Khi chọn Lý do khác: mở ô nhập text ngay dưới lựa chọn và yêu cầu nhập trước khi gửi */}
                        {isSelected && isOther && (
                          <div className="px-3.5 pb-3.5 pt-1.5 pl-10 border-t border-blue-100/60 mt-1" onClick={(e) => e.stopPropagation()}>
                            <label htmlFor="custom-reason-input" className="block text-xs font-semibold text-slate-700 mb-1.5">
                              Mô tả lý do <span className="text-danger">*</span>
                            </label>
                            <textarea
                              ref={otherInputRef}
                              id="custom-reason-input"
                              autoFocus
                              rows={2}
                              value={reportDetail}
                              onChange={(e) => setReportDetail(e.target.value)}
                              disabled={busy}
                              placeholder={repType === "POST" ? "Bạn thấy vấn đề gì trong bài viết này?" : "Bạn thấy vấn đề gì trong bình luận này?"}
                              className="w-full rounded-lg border border-slate-300 bg-white p-2.5 text-xs text-navy outline-none transition focus:border-transparent focus:ring-2 focus:ring-brand focus:outline-none resize-none placeholder:text-slate-400"
                            />
                            {!reportDetail.trim() && (
                              <p className="mt-1 text-[11px] text-amber-600 font-medium">
                                * Vui lòng nhập mô tả trước khi gửi báo cáo
                              </p>
                            )}
                          </div>
                        )}
                      </div>
                    )
                  })}
                </div>
              </div>

              {/* Với các lý do có sẵn: dùng liên kết + Thêm chi tiết (không bắt buộc) */}
              {selectedReason !== "Lý do khác" && (
                <div ref={detailSectionRef} className="pt-0.5">
                  {!showOptionalDetail && !reportDetail.trim() ? (
                    <button
                      ref={toggleDetailBtnRef}
                      type="button"
                      onClick={handleOpenDetail}
                      className="inline-flex items-center gap-1.5 text-xs font-semibold text-brand hover:text-brand/80 hover:underline transition cursor-pointer"
                    >
                      <svg className="size-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.5" strokeLinecap="round">
                        <line x1="12" y1="5" x2="12" y2="19" />
                        <line x1="5" y1="12" x2="19" y2="12" />
                      </svg>
                      <span>Thêm chi tiết (không bắt buộc)</span>
                    </button>
                  ) : (
                    <div className="space-y-1.5 animate-in fade-in duration-150">
                      <div className="flex items-center justify-between">
                        <label htmlFor="report-detail-input" className="block text-xs font-semibold text-slate-700">
                          Mô tả thêm chi tiết (tùy chọn):
                        </label>
                        {!reportDetail.trim() && (
                          <button
                            type="button"
                            onClick={handleCloseDetail}
                            className="text-[11px] text-slate-400 hover:text-slate-600 cursor-pointer"
                          >
                            Thu gọn
                          </button>
                        )}
                      </div>
                      <textarea
                        ref={detailInputRef}
                        id="report-detail-input"
                        rows={2}
                        value={reportDetail}
                        onChange={(e) => setReportDetail(e.target.value)}
                        disabled={busy}
                        placeholder={repType === "POST" ? "Bạn thấy vấn đề gì trong bài viết này?" : "Bạn thấy vấn đề gì trong bình luận này?"}
                        className="w-full rounded-xl border border-slate-300 bg-snow/60 p-2.5 text-xs text-navy outline-none transition focus:border-transparent focus:ring-2 focus:ring-brand focus:outline-none focus:bg-white resize-none placeholder:text-slate-400"
                      />
                    </div>
                  )}
                </div>
              )}
              {/* Tải ảnh làm bằng chứng (bắt buộc) */}
              <div className="pt-1">
                <ReportEvidenceUploader
                  urls={reportEvidenceUrls}
                  onChange={(nextUrls) => {
                    setReportEvidenceUrls(nextUrls)
                    if (nextUrls.length > 0 && reportError) setReportError("")
                  }}
                  onUploadingChange={setUploadingReportEvidence}
                  disabled={busy}
                />
              </div>

              {reportError && (
                <p role="alert" className="rounded-xl border border-rose-200 bg-rose-50 px-3 py-2 text-xs font-medium text-rose-700">
                  {reportError}
                </p>
              )}
            </div>

            {/* Fixed Footer */}
            <div className="flex shrink-0 items-center justify-end gap-2.5 border-t border-rule/50 bg-slate-50/70 px-5 py-3 sm:px-6">
              <Button
                variant="ghost"
                type="button"
                disabled={busy || uploadingReportEvidence}
                onClick={() => setRep(null)}
                className="!rounded-xl !px-4 !py-2 text-xs"
              >
                Hủy
              </Button>
              <Button
                type="button"
                disabled={
                  busy ||
                  uploadingReportEvidence ||
                  !selectedReason ||
                  (selectedReason === "Lý do khác" && !reportDetail.trim()) ||
                  reportEvidenceUrls.length === 0
                }
                onClick={() => void submitReport()}
                className="!rounded-xl !px-5 !py-2 text-xs !bg-brand hover:!bg-[#1741b8] text-white font-semibold disabled:opacity-40 shadow-xs transition"
              >
                {busy ? "Đang gửi…" : "Gửi báo cáo"}
              </Button>
            </div>
          </div>
        </div>
      )}
    </div>
  )
}

export default function Community() {
  return (
    <CommunityErrorBoundary>
      <CommunityContent />
    </CommunityErrorBoundary>
  )
}
