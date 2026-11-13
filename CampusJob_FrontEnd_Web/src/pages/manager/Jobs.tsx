import { normalizeJobType, getJobTypeBadge, formatDaysOfWeekVi } from "../../api/recruiters"
import { useCallback, useEffect, useMemo, useState } from "react"
import { ManagerShell, ReasonModal } from "../../components/manager"
import { Button } from "../../components/ui"
import { apiClient, getErrorMessage } from "../../api"
import { initials } from "../../components/seeker"
import { actions } from "../../store"

// Kiểu dữ liệu tin tuyển dụng lấy trực tiếp từ database backend qua API /api/moderation/jobs
export interface ModerationJobDto {
  jobType?: number | string
  isRemote?: boolean
  deadline?: string | null
  vacancies?: number
  coverImageUrl?: string | null
  recurringShifts?: Array<{id:number;shiftName:string;daysOfWeek:string;startDate:string;endDate:string;startTime:string;endTime:string;vacancies:number}>
  timeSlots?: Array<{id:number;workDate:string;startTime:string;endTime:string;vacancies:number}>
  id: number
  key: string
  title: string
  recruiterId: string
  companyName: string
  categoryId: number
  categoryName: string
  address: string
  salary?: number | null
  salaryType: string
  salaryDisplay?: string | null
  description: string
  requirements?: string | null
  status: string
  isHidden: boolean
  managerModerationStatus: "PENDING" | "APPROVED" | "CHANGES_REQUESTED" | "REJECTED" | string
  aiModerationStatus: string
  aiConfidenceScore?: number | null
  aiModerationResultJson?: string | null
  moderationReason?: string | null
  violationEvidence?: string | null
  version: string
  createdAtUtc: string
  expiredAtUtc?: string | null
  modNote?: string | null
}

// Kiểu dữ liệu bài viết cộng đồng từ database backend qua API /api/community/posts
interface PostItemDto {
  id: number
  content: string
  type: number | string
  isHidden: boolean
  moderationStatus?: string
  aiConfidenceScore?: number
  aiModerationResultJson?: string
  moderationReason?: string
  violationEvidence?: string
  createdAtUtc: string
  authorId: string
  authorName: string
  authorAvatarUrl?: string
  authorRole?: string
  imageUrl?: string
  likesCount?: number
  commentsCount?: number
}

interface CommentDto {
  id: number
  content: string
  authorId: string
  authorName: string
  authorRole?: string
  createdAtUtc: string
}

// Định dạng ngày giờ Việt Nam chuẩn xác
function formatDateTime(iso?: string | null): string {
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

// Nhãn và màu sắc loại bài viết cộng đồng - tương phản cao
function getPostTypeLabel(type: number | string): { label: string; badgeCls: string } {
  const norm = Number(type)
  if (norm === 0 || type === "EXPERIENCE") {
    return { label: "Kinh nghiệm", badgeCls: "bg-blue-50 text-blue-800 border-blue-200" }
  }
  if (norm === 1 || type === "TIP") {
    return { label: "Mẹo hữu ích", badgeCls: "bg-emerald-50 text-emerald-800 border-emerald-200" }
  }
  if (norm === 2 || type === "WARNING") {
    return { label: "Cảnh báo", badgeCls: "bg-rose-50 text-rose-800 border-rose-200" }
  }
  return { label: "Bài viết", badgeCls: "bg-indigo-50 text-indigo-800 border-indigo-200" }
}

// Nhãn vai trò người dùng chuẩn tiếng Việt
function formatRoleBadge(role?: string | null, userId?: string | null) {
  const r = (role || "").toUpperCase()
  if (r === "RECRUITER" || userId?.startsWith("usr-rec") || userId?.startsWith("user-rec")) {
    return { label: "Nhà tuyển dụng", badgeClass: "bg-blue-50 text-blue-800 border-blue-200" }
  }
  if (r === "JOBSEEKER" || r === "SEEKER" || userId?.startsWith("usr-sv")) {
    return { label: "Người tìm việc", badgeClass: "bg-slate-100 text-slate-800 border-slate-200" }
  }
  if (r === "MANAGER" || userId?.startsWith("usr-mgr")) {
    return { label: "Quản lý", badgeClass: "bg-amber-50 text-amber-900 border-amber-300" }
  }
  if (r === "ADMIN" || userId?.startsWith("usr-admin")) {
    return { label: "Quản trị viên", badgeClass: "bg-rose-50 text-rose-800 border-rose-200" }
  }
  return { label: "Người tìm việc", badgeClass: "bg-slate-100 text-slate-800 border-slate-200" }
}

// Phân loại trạng thái tin tuyển dụng theo dữ liệu database
function getJobStatusInfo(job: ModerationJobDto): {
  key: "PENDING" | "APPROVED" | "CHANGES_REQUESTED" | "REJECTED"
  label: string
  badgeCls: string
  dotCls: string
} {
  const norm = (job.managerModerationStatus || "").toUpperCase()
  if (norm === "PENDING" || (!norm && job.aiModerationStatus === "PENDING")) {
    return {
      key: "PENDING",
      label: "Chờ duyệt",
      badgeCls: "bg-amber-50 text-amber-900 border-amber-300 font-bold",
      dotCls: "bg-amber-500 animate-pulse",
    }
  }
  if (norm === "APPROVED") {
    return {
      key: "APPROVED",
      label: "Đã duyệt",
      badgeCls: "bg-emerald-50 text-emerald-800 border-emerald-200 font-semibold",
      dotCls: "bg-emerald-500",
    }
  }
  if (norm === "CHANGES_REQUESTED" || norm === "CHANGES") {
    return {
      key: "CHANGES_REQUESTED",
      label: "Cần chỉnh sửa",
      badgeCls: "bg-sky-50 text-sky-800 border-sky-200 font-semibold",
      dotCls: "bg-sky-500",
    }
  }
  if (norm === "REJECTED") {
    return {
      key: "REJECTED",
      label: "Từ chối",
      badgeCls: "bg-rose-50 text-rose-800 border-rose-200 font-semibold",
      dotCls: "bg-rose-500",
    }
  }
  return {
    key: "PENDING",
    label: "Chờ duyệt",
    badgeCls: "bg-amber-50 text-amber-900 border-amber-300 font-bold",
    dotCls: "bg-amber-500 animate-pulse",
  }
}

// Phân loại trạng thái chuẩn của bài viết cộng đồng
function getPostStatusInfo(p: PostItemDto): {
  key: "PENDING" | "APPROVED" | "HIDDEN"
  label: string
  badgeCls: string
  dotCls: string
} {
  // 1. Kiểm tra trạng thái Chờ duyệt trước: Khi AI gắn cờ chờ duyệt hoặc chưa duyệt
  // Lưu ý: Bài viết chờ duyệt luôn có isHidden = 1 để không lộ ra ngoài cho người dùng thường,
  // do đó phải kiểm tra PENDING_REVIEW / FLAGGED trước khi xét isHidden.
  if (
    p.moderationStatus === "PENDING_REVIEW" ||
    p.moderationStatus === "FLAGGED" ||
    p.moderationStatus === "NOT_ANALYZED"
  ) {
    return {
      key: "PENDING",
      label: "Chờ duyệt",
      badgeCls: "bg-amber-50 text-amber-900 border-amber-300 font-bold",
      dotCls: "bg-amber-500 animate-pulse",
    }
  }

  // 2. Nếu quản lý chủ động ẩn hoặc từ chối bài viết
  if (
    p.moderationStatus === "HIDDEN" ||
    p.moderationStatus === "REJECTED" ||
    (p.isHidden && p.moderationStatus === "PASSED")
  ) {
    return {
      key: "HIDDEN",
      label: "Đã ẩn",
      badgeCls: "bg-rose-50 text-rose-800 border-rose-200 font-semibold",
      dotCls: "bg-rose-600",
    }
  }

  // 3. Đã duyệt hiển thị công khai
  return {
    key: "APPROVED",
    label: "Đã duyệt",
    badgeCls: "bg-emerald-50 text-emerald-800 border-emerald-200 font-semibold",
    dotCls: "bg-emerald-500",
  }
}

// Trích xuất chi tiết phân tích AI cho bài viết cộng đồng (Lý do chờ duyệt & Nội dung nghi vấn)
function getPostModerationDetails(p: PostItemDto): {
  reason?: string
  evidence?: string
  confidence?: number
} {
  let reason = p.moderationReason
  let evidence = p.violationEvidence
  let confidence = p.aiConfidenceScore

  if (p.aiModerationResultJson) {
    try {
      const parsed = JSON.parse(p.aiModerationResultJson)
      const summary = parsed.Summary || parsed.summary
      if (summary) {
        reason = summary
      }
      if (!evidence && Array.isArray(parsed.Findings) && parsed.Findings.length > 0) {
        evidence = parsed.Findings.map((f: any) => f.Evidence || f.evidence).filter(Boolean).join("; ")
      }
      if (
        (confidence === undefined || confidence === null) &&
        Array.isArray(parsed.Findings) &&
        parsed.Findings.length > 0
      ) {
        confidence = parsed.Findings[0]?.Confidence || parsed.Findings[0]?.confidence
      }
    } catch {}
  }

  return { reason, evidence, confidence }
}

// Trích xuất nội dung bài viết thuần, loại bỏ các thẻ HTML rác/UI bị dán vào
function getCleanPostText(raw?: string | null): string {
  if (!raw) return ""
  if (typeof document !== "undefined" && (raw.includes("<") || raw.includes("&"))) {
    try {
      const parser = new DOMParser()
      const doc = parser.parseFromString(raw, "text/html")
      // Gỡ bỏ hoàn toàn thẻ svg, button, form, nav, script, style và container UI bị copy nhầm
      doc.querySelectorAll("svg, button, form, nav, script, style, [class*='border-t']").forEach((el) => el.remove())
      const text = doc.body.textContent?.trim()
      if (text) return text
    } catch {}
  }
  return raw.replace(/<[^>]+>/g, " ").replace(/\s+/g, " ").trim()
}

export default function Jobs() {
  // 2 phần chính: Tin tuyển dụng ("jobs") & Bài viết cộng đồng ("posts")
  const [mainTab, setMainTab] = useState<"jobs" | "posts">("jobs")

  // --- State của Phần 1: Tin tuyển dụng (LẤY TỪ DATABASE - Mặc định: CHỜ DUYỆT) ---
  const [jobs, setJobs] = useState<ModerationJobDto[]>([])
  const [loadingJobs, setLoadingJobs] = useState(false)
  const [jobsError, setJobsError] = useState<string | null>(null)
  const [dbJobCounts, setDbJobCounts] = useState<{
    all: number
    pending: number
    approved: number
    changes: number
    rejected: number
  }>({ all: 0, pending: 0, approved: 0, changes: 0, rejected: 0 })

  const [jobFilter, setJobFilter] = useState<"PENDING" | "APPROVED" | "CHANGES_REQUESTED" | "REJECTED" | "">("PENDING")
  const [jobSortOrder, setJobSortOrder] = useState<"FIFO" | "LIFO">("FIFO")
  const [jobSearch, setJobSearch] = useState("")
  const [viewingJob, setViewingJob] = useState<ModerationJobDto | null>(null)
  const [askJob, setAskJob] = useState<null | {
    job: ModerationJobDto
    type: "REJECTED" | "CHANGES_REQUESTED"
  }>(null)
  const [processingJobId, setProcessingJobId] = useState<number | null>(null)

  // --- State của Phần 2: Bài viết cộng đồng (LẤY TỪ DATABASE - Mặc định: CHỜ DUYỆT) ---
  const [posts, setPosts] = useState<PostItemDto[]>([])
  const [loadingPosts, setLoadingPosts] = useState(false)
  const [postsError, setPostsError] = useState<string | null>(null)
  const [postStatusFilter, setPostStatusFilter] = useState<"PENDING" | "APPROVED" | "HIDDEN" | "">("PENDING")
  const [postSortOrder, setPostSortOrder] = useState<"FIFO" | "LIFO">("FIFO")
  const [postTypeFilter, setPostTypeFilter] = useState<string>("")
  const [postSearch, setPostSearch] = useState("")
  const [viewingPost, setViewingPost] = useState<PostItemDto | null>(null)
  const [postComments, setPostComments] = useState<CommentDto[]>([])
  const [loadingComments, setLoadingComments] = useState(false)
  const [hidingPost, setHidingPost] = useState<PostItemDto | null>(null)
  const [togglingPostId, setTogglingPostId] = useState<number | null>(null)

  // Toast thông báo nổi
  const [toast, setToast] = useState<{
    type: "success" | "reject"
    title: string
    detail?: string
  } | null>(null)

  useEffect(() => {
    if (!toast) return
    const timer = setTimeout(() => setToast(null), 5000)
    return () => clearTimeout(timer)
  }, [toast])

  // ==================== API PHẦN 1: TIN TUYỂN DỤNG ====================
  const loadJobs = useCallback(async () => {
    setLoadingJobs(true)
    setJobsError(null)
    try {
      const { data } = await apiClient.get<{
        items: ModerationJobDto[]
        counts: { all: number; pending: number; approved: number; changes: number; rejected: number }
      }>("/moderation/jobs", {
        params: {
          status: jobFilter || undefined,
          search: jobSearch.trim() || undefined,
          limit: 50,
        },
      })
      setJobs(data.items || [])
      if (data.counts) {
        setDbJobCounts(data.counts)
      }
    } catch (err: unknown) {
      setJobsError(getErrorMessage(err) || "Không thể tải danh sách tin tuyển dụng từ cơ sở dữ liệu.")
    } finally {
      setLoadingJobs(false)
    }
  }, [jobFilter, jobSearch])

  useEffect(() => {
    loadJobs()
  }, [loadJobs])

  // Xử lý quyết định kiểm duyệt tin tuyển dụng trong database
  const handleDecideJob = async (
    jobId: number,
    decision: "APPROVED" | "REJECTED" | "CHANGES_REQUESTED",
    note: string = ""
  ) => {
    setProcessingJobId(jobId)
    try {
      await apiClient.patch(`/moderation/jobs/${jobId}/decision`, {
        decision,
        note: note.trim() || undefined,
      })

      setToast({
        type: decision === "APPROVED" ? "success" : "reject",
        title:
          decision === "APPROVED"
            ? "Đã phê duyệt tin tuyển dụng"
            : decision === "REJECTED"
            ? "Đã từ chối tin tuyển dụng"
            : "Đã yêu cầu chỉnh sửa tin",
        detail: note ? `Ghi chú: ${note}` : "Trạng thái tin đã được cập nhật và gửi thông báo tới nhà tuyển dụng.",
      })
      void actions.fetchNotifications()

      setViewingJob(null)
      setAskJob(null)
      await loadJobs()
    } catch (err) {
      setToast({
        type: "reject",
        title: "Lỗi xử lý tin tuyển dụng",
        detail: getErrorMessage(err) || "Không thể cập nhật quyết định kiểm duyệt.",
      })
    } finally {
      setProcessingJobId(null)
    }
  }

  // ==================== API PHẦN 2: BÀI VIẾT CỘNG ĐỒNG ====================
  const loadPosts = useCallback(async () => {
    setLoadingPosts(true)
    setPostsError(null)
    try {
      const { data } = await apiClient.get<{ items: PostItemDto[] }>("/community/posts", {
        params: { limit: 50 },
      })
      setPosts(data.items || [])
    } catch (err: unknown) {
      setPostsError(getErrorMessage(err) || "Không thể tải danh sách bài viết cộng đồng.")
    } finally {
      setLoadingPosts(false)
    }
  }, [])

  useEffect(() => {
    loadPosts()
  }, [loadPosts])

  // Phê duyệt hiển thị bài viết cộng đồng
  const handleApprovePost = async (post: PostItemDto) => {
    setTogglingPostId(post.id)
    try {
      await apiClient.patch(`/community/posts/${post.id}/visibility`, {
        isHidden: false,
        moderationStatus: "PASSED",
      })

      setPosts((prev) =>
        prev.map((p) =>
          p.id === post.id
            ? { ...p, isHidden: false, moderationStatus: "PASSED" }
            : p
        )
      )

      setToast({
        type: "success",
        title: "Đã phê duyệt bài viết",
        detail: `Bài viết của "${post.authorName}" đã được duyệt công khai và hiển thị trên cộng đồng.`,
      })
      void actions.fetchNotifications()

      if (viewingPost && viewingPost.id === post.id) {
        setViewingPost((prev) => (prev ? { ...prev, isHidden: false, moderationStatus: "PASSED" } : null))
      }
    } catch (err) {
      setToast({
        type: "reject",
        title: "Lỗi phê duyệt bài viết",
        detail: getErrorMessage(err) || "Không thể phê duyệt bài viết.",
      })
    } finally {
      setTogglingPostId(null)
    }
  }

  // Từ chối / Ẩn bài viết vi phạm
  const handleConfirmHidePost = async (reason: string) => {
    if (!hidingPost) return
    const post = hidingPost
    setTogglingPostId(post.id)
    try {
      await apiClient.patch(`/community/posts/${post.id}/visibility`, {
        isHidden: true,
        reason: reason.trim() || "Vi phạm tiêu chuẩn cộng đồng",
        moderationStatus: "HIDDEN",
      })

      setPosts((prev) =>
        prev.map((p) =>
          p.id === post.id
            ? {
                ...p,
                isHidden: true,
                moderationStatus: "HIDDEN",
                moderationReason: reason || p.moderationReason,
              }
            : p
        )
      )

      setToast({
        type: "reject",
        title: "Đã ẩn bài viết vi phạm",
        detail: `Bài viết của "${post.authorName}" đã bị ẩn. Đã gửi thông báo lý do đến tác giả.`,
      })
      void actions.fetchNotifications()

      if (viewingPost && viewingPost.id === post.id) {
        setViewingPost((prev) => (prev ? { ...prev, isHidden: true, moderationStatus: "HIDDEN" } : null))
      }
      setHidingPost(null)
    } catch (err) {
      setToast({
        type: "reject",
        title: "Lỗi ẩn bài viết",
        detail: getErrorMessage(err) || "Không thể ẩn bài viết.",
      })
    } finally {
      setTogglingPostId(null)
    }
  }

  // Khôi phục bài viết đã ẩn
  const handleRestorePost = async (post: PostItemDto) => {
    setTogglingPostId(post.id)
    try {
      await apiClient.patch(`/community/posts/${post.id}/visibility`, {
        isHidden: false,
        moderationStatus: "PASSED",
      })

      setPosts((prev) =>
        prev.map((p) =>
          p.id === post.id
            ? { ...p, isHidden: false, moderationStatus: "PASSED" }
            : p
        )
      )

      setToast({
        type: "success",
        title: "Đã hiện lại bài viết",
        detail: `Bài viết của "${post.authorName}" đã được hiển thị công khai bình thường.`,
      })
      void actions.fetchNotifications()
      if (viewingPost && viewingPost.id === post.id) {
        setViewingPost((prev) => (prev ? { ...prev, isHidden: false, moderationStatus: "PASSED" } : null))
      }
    } catch (err) {
      setToast({
        type: "reject",
        title: "Lỗi khôi phục",
        detail: getErrorMessage(err) || "Không thể khôi phục bài viết.",
      })
    } finally {
      setTogglingPostId(null)
    }
  }

  const handleOpenPostDetail = async (p: PostItemDto) => {
    setViewingPost(p)
    setLoadingComments(true)
    try {
      const { data } = await apiClient.get(`/community/posts/${p.id}/comments`, {
        params: { limit: 50 },
      })
      const items = data?.value?.items ?? data?.items ?? []
      setPostComments(items)
    } catch {
      setPostComments([])
    } finally {
      setLoadingComments(false)
    }
  }

  // Danh sách tin tuyển dụng đã sắp xếp theo thứ tự duyệt (Mặc định FIFO: cái nào trước duyệt trước)
  const filteredJobs = useMemo(() => {
    return [...jobs].sort((a, b) => {
      const timeA = a.createdAtUtc ? new Date(a.createdAtUtc).getTime() : 0
      const timeB = b.createdAtUtc ? new Date(b.createdAtUtc).getTime() : 0

      if (jobSortOrder === "FIFO") {
        if (timeA !== timeB && !isNaN(timeA) && !isNaN(timeB)) return timeA - timeB
        return a.id - b.id
      } else {
        if (timeA !== timeB && !isNaN(timeA) && !isNaN(timeB)) return timeB - timeA
        return b.id - a.id
      }
    })
  }, [jobs, jobSortOrder])

  // Danh sách bài viết đã lọc theo trạng thái, chủ đề, từ khóa và sắp xếp (Mặc định FIFO: cái nào trước duyệt trước)
  const filteredPosts = useMemo(() => {
    const list = posts.filter((p) => {
      const status = getPostStatusInfo(p).key

      // Lọc trạng thái (Mặc định: CHỜ DUYỆT)
      if (postStatusFilter !== "" && status !== postStatusFilter) {
        return false
      }

      // Lọc loại bài viết
      if (postTypeFilter !== "") {
        const typeNorm = String(p.type)
        if (postTypeFilter === "0" && typeNorm !== "0" && p.type !== "EXPERIENCE") return false
        if (postTypeFilter === "1" && typeNorm !== "1" && p.type !== "TIP") return false
        if (postTypeFilter === "2" && typeNorm !== "2" && p.type !== "WARNING") return false
      }

      // Tìm kiếm
      if (postSearch.trim()) {
        const needle = postSearch.trim().toLowerCase()
        const hit =
          p.content.toLowerCase().includes(needle) ||
          p.authorName?.toLowerCase().includes(needle) ||
          String(p.id).includes(needle)
        if (!hit) return false
      }
      return true
    })

    // Sắp xếp: "cái nào trước duyệt trước" (FIFO: bài gửi trước/cũ hơn lên đầu để kiểm duyệt trước)
    return [...list].sort((a, b) => {
      const timeA = a.createdAtUtc ? new Date(a.createdAtUtc).getTime() : 0
      const timeB = b.createdAtUtc ? new Date(b.createdAtUtc).getTime() : 0

      if (postSortOrder === "FIFO") {
        if (timeA !== timeB && !isNaN(timeA) && !isNaN(timeB)) return timeA - timeB
        return a.id - b.id
      } else {
        if (timeA !== timeB && !isNaN(timeA) && !isNaN(timeB)) return timeB - timeA
        return b.id - a.id
      }
    })
  }, [posts, postStatusFilter, postTypeFilter, postSearch, postSortOrder])

  const postStats = useMemo(() => {
    const pending = posts.filter((p) => getPostStatusInfo(p).key === "PENDING").length
    const approved = posts.filter((p) => getPostStatusInfo(p).key === "APPROVED").length
    const hidden = posts.filter((p) => getPostStatusInfo(p).key === "HIDDEN").length
    return {
      all: posts.length,
      pending,
      approved,
      hidden,
    }
  }, [posts])

  return (
    <ManagerShell
      active="jobs"
      title="Kiểm duyệt nội dung"
      intro="Xem xét các tin tuyển dụng và bài viết cộng đồng trong hàng đợi chờ duyệt từ cơ sở dữ liệu; phê duyệt hoặc từ chối nội dung vi phạm quy định."
      bgClass="bg-white"
    >
      {/* Toast thông báo nổi trên đầu */}
      {toast && (
        <div className="fixed top-20 left-1/2 -translate-x-1/2 z-[10000] w-full max-w-md px-4 pointer-events-auto transition-all duration-300">
          <div
            className={`flex items-start justify-between gap-3 rounded-2xl p-4 shadow-2xl border backdrop-blur-md transition-all ${
              toast.type === "reject"
                ? "bg-white/95 border-rose-300 text-rose-950 ring-4 ring-rose-500/10 shadow-rose-500/10"
                : "bg-white/95 border-emerald-300 text-emerald-950 ring-4 ring-emerald-500/10 shadow-emerald-500/10"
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

      {/* 2 PHẦN CHÍNH: KIỂM DUYỆT TIN ĐĂNG VÀ BÀI VIẾT CỘNG ĐỒNG (THANH CHUYỂN TAB HIỆN ĐẠI) */}
      <div className="mb-6 flex items-center gap-6 sm:gap-8 border-b border-slate-200">
        <button
          type="button"
          onClick={() => setMainTab("jobs")}
          className={`group relative pb-3.5 text-sm font-semibold transition-all flex items-center gap-2.5 cursor-pointer ${
            mainTab === "jobs"
              ? "text-blue-600 font-bold border-b-2 border-blue-600 -mb-px"
              : "text-slate-500 hover:text-slate-900"
          }`}
        >
          <svg
            className={`size-4.5 transition-colors ${mainTab === "jobs" ? "text-blue-600" : "text-slate-400 group-hover:text-slate-600"}`}
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            strokeWidth="2"
          >
            <rect x="2" y="7" width="20" height="14" rx="2" ry="2" />
            <path d="M16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16" />
          </svg>
          <span>Tin tuyển dụng</span>
          <span
            className={`rounded-full px-2 py-0.5 text-[11px] font-bold transition-colors ${
              mainTab === "jobs"
                ? "bg-blue-50 text-blue-700 ring-1 ring-blue-600/20"
                : "bg-slate-100 text-slate-600 group-hover:bg-slate-200/70"
            }`}
          >
            {dbJobCounts.pending}
          </span>
        </button>

        <button
          type="button"
          onClick={() => setMainTab("posts")}
          className={`group relative pb-3.5 text-sm font-semibold transition-all flex items-center gap-2.5 cursor-pointer ${
            mainTab === "posts"
              ? "text-blue-600 font-bold border-b-2 border-blue-600 -mb-px"
              : "text-slate-500 hover:text-slate-900"
          }`}
        >
          <svg
            className={`size-4.5 transition-colors ${mainTab === "posts" ? "text-blue-600" : "text-slate-400 group-hover:text-slate-600"}`}
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            strokeWidth="2"
          >
            <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" />
          </svg>
          <span>Bài viết cộng đồng</span>
          <span
            className={`rounded-full px-2 py-0.5 text-[11px] font-bold transition-colors ${
              mainTab === "posts"
                ? "bg-blue-50 text-blue-700 ring-1 ring-blue-600/20"
                : "bg-slate-100 text-slate-600 group-hover:bg-slate-200/70"
            }`}
          >
            {postStats.pending}
          </span>
        </button>
      </div>

      {/* ==================== PHẦN 1: KIỂM DUYỆT TIN TUYỂN DỤNG (DATABASE) ==================== */}
      {mainTab === "jobs" && (
        <div className="space-y-4">
          {/* Thanh công cụ lọc trạng thái tin từ Database & tìm kiếm */}
          <div className="rounded-2xl border border-slate-200/80 bg-white p-3 sm:p-3.5 shadow-2xs">
            <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
              <div className="inline-flex flex-wrap items-center gap-1 rounded-xl bg-slate-100/90 p-1 border border-slate-200/60 shadow-2xs">
                {[
                  { k: "PENDING", l: "Chờ duyệt", c: dbJobCounts.pending, dot: "bg-amber-500", activeBadge: "bg-amber-100 text-amber-800" },
                  { k: "APPROVED", l: "Đã duyệt", c: dbJobCounts.approved, dot: "bg-emerald-500", activeBadge: "bg-emerald-100 text-emerald-800" },
                  { k: "CHANGES_REQUESTED", l: "Cần chỉnh sửa", c: dbJobCounts.changes, dot: "bg-sky-500", activeBadge: "bg-sky-100 text-sky-800" },
                  { k: "REJECTED", l: "Từ chối", c: dbJobCounts.rejected, dot: "bg-rose-500", activeBadge: "bg-rose-100 text-rose-800" },
                  { k: "", l: "Tất cả", c: dbJobCounts.all, dot: "", activeBadge: "bg-slate-200/80 text-slate-700" },
                ].map(({ k, l, c, dot, activeBadge }) => {
                  const active = jobFilter === k
                  return (
                    <button
                      key={k}
                      type="button"
                      onClick={() => setJobFilter(k as "PENDING" | "APPROVED" | "CHANGES_REQUESTED" | "REJECTED" | "")}
                      className={`inline-flex items-center gap-2 rounded-lg px-3 py-1.5 text-xs transition-all cursor-pointer ${
                        active
                          ? "bg-white text-slate-900 shadow-xs ring-1 ring-slate-200/80 font-semibold"
                          : "text-slate-600 hover:text-slate-900 hover:bg-white/60 font-medium"
                      }`}
                    >
                      {dot && <span className={`size-2 rounded-full ${dot}`} />}
                      <span>{l}</span>
                      <span
                        className={`rounded-full px-1.5 py-0.2 text-[10px] min-w-5 text-center font-bold transition-colors ${
                          active ? activeBadge : "bg-slate-200/70 text-slate-500"
                        }`}
                      >
                        {c}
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
                placeholder="Tìm tiêu đề, công ty, vị trí…"
                value={jobSearch}
                onChange={(e) => setJobSearch(e.target.value)}
                className="h-9 w-full rounded-xl border border-slate-200 bg-white py-1.5 pl-9 pr-8 text-xs font-medium text-slate-900 placeholder:text-slate-400 focus:border-blue-500 focus:outline-none focus:ring-2 focus:ring-blue-500/15 shadow-2xs transition"
              />
              {jobSearch && (
                <button
                  type="button"
                  onClick={() => setJobSearch("")}
                  className="absolute inset-y-0 right-0 flex items-center pr-2.5 text-slate-400 hover:text-slate-600 cursor-pointer"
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

          {/* Hàng 2: Thống kê & Thứ tự duyệt */}
          <div className="flex flex-wrap items-center justify-between gap-3 border-t border-slate-100 pt-3">
            <div className="text-xs text-slate-500 font-medium">
              <span>
                Hiển thị <strong className="text-slate-900 font-semibold">{filteredJobs.length}</strong> tin tuyển dụng
              </span>
            </div>
            <div className="flex flex-wrap items-center gap-3 text-xs text-slate-500 font-medium">
              <div className="flex items-center gap-1.5">
                <span className="text-slate-500">Thứ tự:</span>
                <select
                  value={jobSortOrder}
                  onChange={(e) => setJobSortOrder(e.target.value as "FIFO" | "LIFO")}
                  className="rounded-lg border border-slate-200 bg-white px-2 py-1 text-xs font-semibold text-slate-800 shadow-2xs hover:border-slate-300 focus:outline-none cursor-pointer"
                >
                  <option value="FIFO">Gửi trước duyệt trước (Cũ → Mới)</option>
                  <option value="LIFO">Mới nhất lên đầu (Mới → Cũ)</option>
                </select>
              </div>
              {(jobFilter !== "PENDING" || jobSearch !== "" || jobSortOrder !== "FIFO") && (
                <button
                  type="button"
                  onClick={() => {
                    setJobFilter("PENDING")
                    setJobSearch("")
                    setJobSortOrder("FIFO")
                  }}
                  className="text-blue-600 hover:text-blue-700 hover:underline font-semibold cursor-pointer"
                >
                  Đặt lại bộ lọc
                </button>
              )}
            </div>
          </div>
        </div>

          {/* Lỗi tải tin tuyển dụng */}
          {jobsError && (
            <div className="flex items-center justify-between gap-3 rounded-2xl border border-rose-200 bg-rose-50/70 p-4 text-xs font-semibold text-rose-800">
              <span>{jobsError}</span>
              <Button variant="ghost" className="!px-3 !py-1 text-xs" onClick={loadJobs}>
                Thử lại
              </Button>
            </div>
          )}

          {/* Danh sách tin tuyển dụng từ Database */}
          {loadingJobs ? (
            <div className="rounded-2xl border border-slate-200 bg-white p-12 text-center shadow-xs">
              <svg
                className="mx-auto size-8 animate-spin text-brand"
                viewBox="0 0 24 24"
                fill="none"
                stroke="currentColor"
                strokeWidth="2"
              >
                <path d="M21.5 2v6h-6M21.34 15.57a10 10 0 1 1-.57-8.38l5.67-5.67" />
              </svg>
              <p className="mt-3 text-sm font-semibold text-navy">Đang tải tin tuyển dụng từ cơ sở dữ liệu...</p>
            </div>
          ) : filteredJobs.length === 0 ? (
            <div className="rounded-2xl border-2 border-dashed border-slate-200 bg-white/70 p-12 text-center">
              <p className="font-display text-lg font-bold text-navy">
                {jobFilter === "PENDING"
                  ? "Không có tin tuyển dụng nào đang chờ duyệt"
                  : "Không có tin tuyển dụng nào phù hợp"}
              </p>
              <p className="mx-auto mt-1 max-w-sm text-xs text-slate-500">
                {jobFilter === "PENDING"
                  ? "Tất cả tin tuyển dụng từ các doanh nghiệp đã được kiểm duyệt xong."
                  : "Thử thay đổi bộ lọc trạng thái hoặc từ khóa tìm kiếm."}
              </p>
              {jobFilter !== "PENDING" && (
                <div className="mt-4">
                  <Button
                    variant="ghost"
                    className="!px-4 !py-1.5 text-xs font-semibold"
                    onClick={() => {
                      setJobFilter("PENDING")
                      setJobSearch("")
                      setJobSortOrder("FIFO")
                    }}
                  >
                    Về hàng chờ duyệt
                  </Button>
                </div>
              )}
            </div>
          ) : (
            <div className="grid gap-4">
              {filteredJobs.map((j) => {
                const statusInfo = getJobStatusInfo(j)
                const isPending = statusInfo.key === "PENDING"

                return (
                  <div
                    key={j.id}
                    className={`group rounded-2xl border bg-white p-5 shadow-xs transition-all duration-200 hover:shadow-md ${
                      isPending
                        ? "border-slate-200/90 border-l-[5px] border-l-amber-500"
                        : statusInfo.key === "REJECTED"
                        ? "border-slate-200/70 border-l-[5px] border-l-rose-500 bg-slate-50/40"
                        : statusInfo.key === "CHANGES_REQUESTED"
                        ? "border-slate-200/80 border-l-[5px] border-l-sky-500"
                        : "border-slate-200/80 border-l-[5px] border-l-emerald-500"
                    }`}
                  >
                    {/* Hàng 1: ID, Tiêu đề, Tên công ty, Danh mục, Lương, Trạng thái */}
                    <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-100 pb-3">
                      <div className="flex flex-wrap items-center gap-2.5 min-w-0">
                        <span className="rounded-lg bg-slate-100 px-2 py-0.5 font-mono text-xs font-bold text-slate-700">
                          #{j.id}
                        </span>

                        <div className="flex items-center gap-2">
                          <span className="flex size-7 items-center justify-center rounded-full bg-navy text-white font-bold text-xs shadow-2xs">
                            {initials(j.companyName || "C")}
                          </span>
                          <span className="text-sm font-bold text-navy truncate">{j.companyName}</span>
                          <span className="rounded-md border px-1.5 py-0.5 text-[11px] font-semibold bg-blue-50 text-blue-800 border-blue-200">
                            {j.categoryName}
                          </span>
                        </div>

                        <span className="text-xs font-medium text-slate-500">· {formatDateTime(j.createdAtUtc)}</span>
                      </div>

                      <div className="flex items-center gap-2">
                        {j.salaryDisplay && (
                          <span className="inline-flex items-center rounded-lg border border-slate-200 bg-slate-50 px-2.5 py-0.5 text-xs font-bold text-slate-700">
                            {j.salaryDisplay}
                          </span>
                        )}

                        {/* Nhãn trạng thái chuẩn */}
                        <span className={`inline-flex items-center gap-1.5 rounded-full px-2.5 py-0.5 text-xs border ${statusInfo.badgeCls}`}>
                          <span className={`size-1.5 rounded-full ${statusInfo.dotCls}`} />
                          {statusInfo.label}
                        </span>
                      </div>
                    </div>

                    {/* Tiêu đề tin tuyển dụng */}
                    <div className="mt-3">
                      <p className="font-display text-lg font-bold text-navy leading-snug">{j.title}</p>
                      <p className="mt-1 text-xs text-slate-500 font-medium flex items-center gap-1.5">
                        <svg className="size-3.5 text-slate-400 shrink-0" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                          <path d="M21 10c0 7-9 13-9 13s-9-6-9-13a9 9 0 0 1 18 0z" />
                          <circle cx="12" cy="10" r="3" />
                        </svg>
                        <span>{j.address}</span>
                      </p>
                    </div>

                    {/* Khung giải trình AI kiểm duyệt (Thiết kế thanh lịch) */}
                    {(j.moderationReason || j.violationEvidence || j.aiModerationStatus === "FLAGGED" || isPending) && (
                      <div className="mt-3 rounded-xl border border-amber-200/70 bg-gradient-to-r from-amber-50/60 via-amber-50/30 to-orange-50/20 p-3.5 text-xs">
                        <div className="flex items-center justify-between gap-2 pb-2 border-b border-amber-200/50 mb-2">
                          <div className="flex items-center gap-2">
                            <span className="flex size-5 items-center justify-center rounded-md bg-amber-500 text-white text-[11px] font-bold shadow-2xs">
                              ✦
                            </span>
                            <span className="font-semibold text-amber-950 text-xs">
                              AI Đánh giá tin tuyển dụng
                            </span>
                          </div>
                          {j.aiConfidenceScore && (
                            <span className="inline-flex items-center gap-1 rounded-md bg-white/90 px-2 py-0.5 text-[11px] font-semibold text-amber-900 border border-amber-200/80 shadow-2xs">
                              <span className="size-1.5 rounded-full bg-amber-500" />
                              Độ tin cậy: {Math.round(j.aiConfidenceScore)}%
                            </span>
                          )}
                        </div>

                        <div className="space-y-1.5 text-xs text-slate-700">
                          {j.moderationReason && (
                            <div className="flex items-start gap-1.5">
                              <span className="font-semibold text-amber-950 shrink-0">Lý do:</span>
                              <span className="text-slate-700 leading-relaxed font-normal">{j.moderationReason}</span>
                            </div>
                          )}
                          {j.violationEvidence && (
                            <div className="flex items-start gap-1.5 pt-0.5">
                              <span className="font-semibold text-rose-900 shrink-0">Từ khóa vi phạm:</span>
                              <span className="rounded bg-rose-100/70 px-1.5 py-0.5 font-medium text-rose-950 border border-rose-200/60 leading-relaxed">
                                "{j.violationEvidence}"
                              </span>
                            </div>
                          )}
                        </div>
                      </div>
                    )}

                    {/* Ghi chú phản hồi kiểm duyệt trước đó nếu có */}
                    {j.modNote && (
                      <p className="mt-2.5 rounded-xl bg-slate-50 p-3 text-xs text-slate-700 border border-slate-200">
                        <b className="text-navy">Phản hồi kiểm duyệt:</b> {j.modNote}
                      </p>
                    )}

                    {/* Mô tả ngắn tin */}
                    <p className="mt-3 text-sm text-slate-800 line-clamp-2 leading-relaxed font-normal">
                      {j.description || "Chưa có mô tả chi tiết."}
                    </p>

                    {/* Hàng nút thao tác duyệt trực tiếp vào Database */}
                    <div className="mt-4 flex flex-wrap items-center justify-between gap-3 pt-3 border-t border-slate-100">
                      <span className="text-xs text-slate-500 font-medium">
                        Mã nhà tuyển dụng: <strong className="text-navy font-mono">{j.recruiterId}</strong>
                      </span>

                      <div className="flex items-center gap-2">
                        <button
                          type="button"
                          onClick={() => setViewingJob(j)}
                          className="inline-flex items-center gap-1.5 rounded-xl border border-slate-200 bg-white px-3.5 py-1.5 text-xs font-semibold text-slate-700 hover:text-navy hover:bg-slate-50 hover:border-slate-300 shadow-2xs transition cursor-pointer"
                        >
                          Xem chi tiết tin
                        </button>

                        {/* Thao tác khi tin đang Chờ duyệt: Đầy đủ nút Duyệt, Yêu cầu sửa, Từ chối */}
                        {isPending && (
                          <>
                            <button
                              type="button"
                              disabled={processingJobId === j.id}
                              onClick={() => setAskJob({ job: j, type: "CHANGES_REQUESTED" })}
                              className="inline-flex items-center gap-1 rounded-xl border border-sky-200 bg-sky-50 px-3.5 py-1.5 text-xs font-semibold text-sky-800 hover:bg-sky-100 transition shadow-2xs cursor-pointer disabled:opacity-50"
                            >
                              Yêu cầu sửa
                            </button>
                            <button
                              type="button"
                              disabled={processingJobId === j.id}
                              onClick={() => setAskJob({ job: j, type: "REJECTED" })}
                              className="inline-flex items-center gap-1 rounded-xl border border-rose-200 bg-white px-3.5 py-1.5 text-xs font-semibold text-rose-700 hover:bg-rose-50 transition shadow-2xs cursor-pointer disabled:opacity-50"
                            >
                              Từ chối
                            </button>
                            <button
                              type="button"
                              disabled={processingJobId === j.id}
                              onClick={() => handleDecideJob(j.id, "APPROVED")}
                              className="inline-flex items-center gap-1.5 rounded-xl bg-blue-600 px-4 py-1.5 text-xs font-semibold text-white shadow-xs hover:bg-blue-700 active:scale-[0.98] transition cursor-pointer disabled:opacity-50"
                            >
                              <svg className="size-3.5 text-white/90" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.5">
                                <polyline points="20 6 9 17 4 12" />
                              </svg>
                              <span>{processingJobId === j.id ? "Đang duyệt..." : "Phê duyệt"}</span>
                            </button>
                          </>
                        )}

                        {/* Thao tác khi tin Đã duyệt: Có thể gỡ/từ chối khi phát sinh vi phạm */}
                        {statusInfo.key === "APPROVED" && (
                          <button
                            type="button"
                            disabled={processingJobId === j.id}
                            onClick={() => setAskJob({ job: j, type: "REJECTED" })}
                            className="inline-flex items-center gap-1 rounded-xl border border-rose-200 bg-white px-3.5 py-1.5 text-xs font-semibold text-rose-700 hover:bg-rose-50 transition shadow-2xs cursor-pointer disabled:opacity-50"
                          >
                            Gỡ tin
                          </button>
                        )}

                        {/* Thao tác khi tin Bị từ chối hoặc Yêu cầu sửa: Có thể phê duyệt lại */}
                        {(statusInfo.key === "REJECTED" || statusInfo.key === "CHANGES_REQUESTED") && (
                          <button
                            type="button"
                            disabled={processingJobId === j.id}
                            onClick={() => handleDecideJob(j.id, "APPROVED")}
                            className="inline-flex items-center gap-1.5 rounded-xl border border-emerald-300 bg-emerald-50 px-3.5 py-1.5 text-xs font-semibold text-emerald-800 hover:bg-emerald-100 transition shadow-2xs cursor-pointer disabled:opacity-50"
                          >
                            Duyệt lại tin
                          </button>
                        )}
                      </div>
                    </div>
                  </div>
                )
              })}
            </div>
          )}

          {/* Modal xem chi tiết tin tuyển dụng */}
          {viewingJob && !askJob && (
            <div
              className="fixed inset-0 z-50 grid place-items-center bg-navy/40 p-4 backdrop-blur-xs"
              role="dialog"
              aria-modal="true"
              aria-label="Chi tiết tin tuyển dụng"
            >
              <div className="max-h-[90vh] w-full max-w-2xl overflow-y-auto rounded-[28px] bg-white p-6 shadow-2xl">
                <div className="flex items-start justify-between gap-3 border-b border-slate-100 pb-3">
                  <div>
                    <span className="rounded-lg bg-slate-100 px-2 py-0.5 font-mono text-xs font-bold text-slate-700">
                      #{viewingJob.id}
                    </span>
                    <h2 className="mt-1 font-display text-xl font-bold text-navy">{viewingJob.title}</h2>
                    <p className="mt-2 text-sm font-semibold">{getJobTypeBadge(viewingJob.jobType)[0]}{viewingJob.isRemote ? " · Từ xa" : " · Tại chỗ"}</p>
                    {viewingJob.coverImageUrl && <img src={viewingJob.coverImageUrl} alt="Ảnh bìa tin cần kiểm duyệt" className="mt-3 max-h-64 rounded-xl object-contain" />}
                    {normalizeJobType(viewingJob.jobType)===3 && <p className="mt-2 text-sm">Hạn bàn giao: {viewingJob.deadline ? new Date(viewingJob.deadline).toLocaleString("vi-VN") : "—"} · Chỉ tiêu: {viewingJob.vacancies}</p>}
                    {normalizeJobType(viewingJob.jobType)===2 && <ul className="mt-2 space-y-2 text-sm">{viewingJob.recurringShifts?.map(r=><li key={r.id}>{r.shiftName} · {formatDaysOfWeekVi(r.daysOfWeek)} · {r.startTime.slice(0,5)}–{r.endTime.slice(0,5)} · {r.startDate} → {r.endDate} · {r.vacancies} người</li>)}</ul>}
                    {normalizeJobType(viewingJob.jobType)===1 && viewingJob.timeSlots && viewingJob.timeSlots.length > 0 && <ul className="mt-2 space-y-1.5 text-sm">{viewingJob.timeSlots.map(s=><li key={s.id}>{s.workDate} · {s.startTime.slice(0,5)}–{s.endTime.slice(0,5)} · {s.vacancies} người</li>)}</ul>}
                    <p className="mt-1 text-xs text-slate-500 font-medium">
                      {viewingJob.companyName} · {viewingJob.categoryName} · {viewingJob.salaryDisplay || "Thỏa thuận"}
                    </p>
                  </div>
                  <button
                    onClick={() => setViewingJob(null)}
                    className="rounded-lg p-1 text-slate-400 hover:text-navy cursor-pointer font-bold"
                    aria-label="Đóng"
                  >
                    ✕
                  </button>
                </div>

                <div className="mt-4 space-y-3">
                  <div>
                    <h3 className="text-xs font-bold uppercase tracking-wider text-slate-400">Địa chỉ làm việc</h3>
                    <p className="mt-1 text-sm text-slate-800">{viewingJob.address}</p>
                  </div>

                  <div>
                    <h3 className="text-xs font-bold uppercase tracking-wider text-slate-400">Mô tả công việc</h3>
                    <p className="mt-1 text-sm text-slate-800 whitespace-pre-line leading-relaxed">
                      {viewingJob.description || "Chưa có mô tả."}
                    </p>
                  </div>

                  <div>
                    <h3 className="text-xs font-bold uppercase tracking-wider text-slate-400">Yêu cầu ứng viên</h3>
                    <p className="mt-1 text-sm text-slate-800 whitespace-pre-line leading-relaxed">
                      {viewingJob.requirements || "Không có yêu cầu đặc biệt."}
                    </p>
                  </div>

                  {/* Khung phân tích AI trong modal */}
                  <div className="rounded-2xl border border-slate-200 bg-slate-50 p-4 text-xs space-y-1.5">
                    <div className="flex items-center justify-between">
                      <p className="font-bold text-slate-800">Kết quả AI sơ duyệt</p>
                      {viewingJob.aiConfidenceScore && (
                        <span className="rounded-md bg-amber-100 px-2 py-0.5 text-[11px] font-bold text-amber-900 border border-amber-200">
                          Độ tin cậy: {Math.round(viewingJob.aiConfidenceScore)}%
                        </span>
                      )}
                    </div>
                    <p className="text-slate-700 font-medium">
                      {viewingJob.moderationReason || "Không phát hiện vi phạm theo các quy tắc kiểm duyệt đang bật."}
                    </p>
                    {viewingJob.violationEvidence && (
                      <p className="text-rose-700 font-semibold">
                        Từ khóa vi phạm: <span className="bg-rose-100 text-rose-800 px-1.5 py-0.5 rounded font-mono">{viewingJob.violationEvidence}</span>
                      </p>
                    )}
                  </div>

                  {viewingJob.modNote && (
                    <div className="rounded-xl bg-slate-50 p-3 text-xs text-slate-700 border border-slate-200">
                      <b className="text-navy">Phản hồi kiểm duyệt:</b> {viewingJob.modNote}
                    </div>
                  )}
                </div>

                <div className="mt-6 flex flex-wrap justify-end gap-2 border-t border-slate-100 pt-4">
                  <Button variant="ghost" onClick={() => setAskJob({ job: viewingJob, type: "CHANGES_REQUESTED" })}>
                    Yêu cầu chỉnh sửa
                  </Button>
                  <Button
                    variant="ghost"
                    className="!text-rose-600 hover:!bg-rose-50"
                    onClick={() => setAskJob({ job: viewingJob, type: "REJECTED" })}
                  >
                    Từ chối
                  </Button>
                  <Button onClick={() => handleDecideJob(viewingJob.id, "APPROVED")}>
                    Phê duyệt tin
                  </Button>
                </div>
              </div>
            </div>
          )}

          {/* Modal nhập lý do khi Từ chối hoặc Yêu cầu chỉnh sửa tin tuyển dụng */}
          {askJob && (
            <ReasonModal
              title={
                askJob.type === "REJECTED"
                  ? `Từ chối tin tuyển dụng #${askJob.job.id}`
                  : `Yêu cầu chỉnh sửa tin #${askJob.job.id}`
              }
              danger={askJob.type === "REJECTED"}
              onClose={() => setAskJob(null)}
              onSubmit={(note) => handleDecideJob(askJob.job.id, askJob.type, note)}
            />
          )}
        </div>
      )}

      {/* ==================== PHẦN 2: KIỂM DUYỆT BÀI VIẾT CỘNG ĐỒNG (DATABASE) ==================== */}
      {mainTab === "posts" && (
        <div className="space-y-4">
          {/* Thanh công cụ lọc trạng thái bài viết & Tìm kiếm */}
          <div className="rounded-2xl border border-slate-200/80 bg-white p-3 sm:p-3.5 shadow-2xs space-y-3">
            {/* Hàng 1: Tabs trạng thái bài viết (MẶC ĐỊNH: CHỜ DUYỆT) & Ô tìm kiếm */}
            <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
              <div className="inline-flex flex-wrap items-center gap-1 rounded-xl bg-slate-100/90 p-1 border border-slate-200/60 shadow-2xs">
                {[
                  {
                    k: "PENDING",
                    l: "Chờ duyệt",
                    c: postStats.pending,
                    dot: "bg-amber-500",
                    activeBadge: "bg-amber-100 text-amber-800",
                  },
                  {
                    k: "APPROVED",
                    l: "Đã duyệt",
                    c: postStats.approved,
                    dot: "bg-emerald-500",
                    activeBadge: "bg-emerald-100 text-emerald-800",
                  },
                  {
                    k: "HIDDEN",
                    l: "Đã ẩn",
                    c: postStats.hidden,
                    dot: "bg-rose-500",
                    activeBadge: "bg-rose-100 text-rose-800",
                  },
                  {
                    k: "",
                    l: "Tất cả",
                    c: postStats.all,
                    dot: "",
                    activeBadge: "bg-slate-200/80 text-slate-700",
                  },
                ].map(({ k, l, c, dot, activeBadge }) => {
                  const active = postStatusFilter === k
                  return (
                    <button
                      key={k}
                      type="button"
                      onClick={() => setPostStatusFilter(k as "PENDING" | "APPROVED" | "HIDDEN" | "")}
                      className={`inline-flex items-center gap-2 rounded-lg px-3 py-1.5 text-xs transition-all cursor-pointer ${
                        active
                          ? "bg-white text-slate-900 shadow-xs ring-1 ring-slate-200/80 font-semibold"
                          : "text-slate-600 hover:text-slate-900 hover:bg-white/60 font-medium"
                      }`}
                    >
                      {dot && <span className={`size-2 rounded-full ${dot}`} />}
                      <span>{l}</span>
                      <span
                        className={`rounded-full px-1.5 py-0.2 text-[10px] min-w-5 text-center font-bold transition-colors ${
                          active ? activeBadge : "bg-slate-200/70 text-slate-500"
                        }`}
                      >
                        {c}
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
                  placeholder="Tìm nội dung bài viết, tác giả…"
                  value={postSearch}
                  onChange={(e) => setPostSearch(e.target.value)}
                  className="h-9 w-full rounded-xl border border-slate-200 bg-white py-1.5 pl-9 pr-8 text-xs font-medium text-slate-900 placeholder:text-slate-400 focus:border-blue-500 focus:outline-none focus:ring-2 focus:ring-blue-500/15 shadow-2xs transition"
                />
                {postSearch && (
                  <button
                    type="button"
                    onClick={() => setPostSearch("")}
                    className="absolute inset-y-0 right-0 flex items-center pr-2.5 text-slate-400 hover:text-slate-600 cursor-pointer"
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

            {/* Hàng 2: Bộ lọc theo chủ đề bài viết & Số lượng kết quả */}
            <div className="flex flex-wrap items-center justify-between gap-3 border-t border-slate-100 pt-3">
              <div className="flex flex-wrap items-center gap-2">
                <span className="text-xs font-semibold text-slate-500 pr-1 flex items-center gap-1.5">
                  <svg className="size-3.5 text-slate-400" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                    <polygon points="22 3 2 3 10 12.46 10 19 14 21 14 12.46 22 3" />
                  </svg>
                  <span>Chủ đề:</span>
                </span>
                {[
                  {
                    k: "",
                    l: "Tất cả",
                    dot: "",
                    activeClass: "bg-blue-600 text-white font-semibold shadow-xs border border-blue-600",
                    idleClass: "bg-white text-slate-600 hover:text-slate-900 hover:bg-slate-50 border border-slate-200/80",
                  },
                  {
                    k: "0",
                    l: "Kinh nghiệm",
                    dot: "bg-[#2563EB]",
                    activeClass: "bg-blue-600 text-white font-semibold shadow-xs border border-blue-600",
                    idleClass: "border border-[#BFDBFE] bg-[#EFF6FF]/75 text-[#1D4ED8] hover:bg-[#EFF6FF]",
                  },
                  {
                    k: "1",
                    l: "Mẹo hữu ích",
                    dot: "bg-[#047857]",
                    activeClass: "bg-emerald-600 text-white font-semibold shadow-xs border border-emerald-600",
                    idleClass: "border border-[#A7F3D0] bg-[#ECFDF5]/75 text-[#047857] hover:bg-[#ECFDF5]",
                  },
                  {
                    k: "2",
                    l: "Cảnh báo",
                    dot: "bg-[#B91C1C]",
                    activeClass: "bg-rose-600 text-white font-semibold shadow-xs border border-rose-600",
                    idleClass: "border border-[#FECACA] bg-[#FEF2F2]/75 text-[#B91C1C] hover:bg-[#FEF2F2]",
                  },
                ].map(({ k, l, dot, activeClass, idleClass }) => {
                  const active = postTypeFilter === k
                  return (
                    <button
                      key={k}
                      type="button"
                      onClick={() => setPostTypeFilter(k)}
                      className={`inline-flex items-center gap-1.5 rounded-full px-3.5 py-1 text-xs transition-all cursor-pointer font-medium ${
                        active ? activeClass : idleClass
                      }`}
                    >
                      {dot && <span className={`size-1.5 rounded-full ${active ? "bg-white" : dot}`} />}
                      <span>{l}</span>
                    </button>
                  )
                })}
              </div>

              <div className="flex flex-wrap items-center gap-3 text-xs text-slate-500 font-medium">
                <span>
                  Hiển thị <strong className="text-slate-900 font-semibold">{filteredPosts.length}</strong> bài viết
                </span>
                <span className="text-slate-200">|</span>
                <div className="flex items-center gap-1.5">
                  <span className="text-slate-500">Thứ tự:</span>
                  <select
                    value={postSortOrder}
                    onChange={(e) => setPostSortOrder(e.target.value as "FIFO" | "LIFO")}
                    className="rounded-lg border border-slate-200 bg-white px-2 py-1 text-xs font-semibold text-slate-800 shadow-2xs hover:border-slate-300 focus:outline-none cursor-pointer"
                  >
                    <option value="FIFO">Gửi trước duyệt trước (Cũ → Mới)</option>
                    <option value="LIFO">Mới nhất lên đầu (Mới → Cũ)</option>
                  </select>
                </div>
                {(postStatusFilter !== "PENDING" || postTypeFilter !== "" || postSearch !== "" || postSortOrder !== "FIFO") && (
                  <button
                    type="button"
                    onClick={() => {
                      setPostStatusFilter("PENDING")
                      setPostTypeFilter("")
                      setPostSearch("")
                      setPostSortOrder("FIFO")
                    }}
                    className="text-blue-600 hover:text-blue-700 hover:underline font-semibold cursor-pointer"
                  >
                    Đặt lại bộ lọc
                  </button>
                )}
              </div>
            </div>
          </div>

          {/* Lỗi tải bài viết */}
          {postsError && (
            <div className="flex items-center justify-between gap-3 rounded-2xl border border-rose-200 bg-rose-50/70 p-4 text-xs font-semibold text-rose-800">
              <span>{postsError}</span>
              <Button variant="ghost" className="!px-3 !py-1 text-xs" onClick={loadPosts}>
                Thử lại
              </Button>
            </div>
          )}

          {/* Danh sách bài viết cộng đồng từ Database */}
          {loadingPosts ? (
            <div className="rounded-2xl border border-slate-200 bg-white p-12 text-center shadow-xs">
              <svg
                className="mx-auto size-8 animate-spin text-brand"
                viewBox="0 0 24 24"
                fill="none"
                stroke="currentColor"
                strokeWidth="2"
              >
                <path d="M21.5 2v6h-6M21.34 15.57a10 10 0 1 1-.57-8.38l5.67-5.67" />
              </svg>
              <p className="mt-3 text-sm font-semibold text-navy">Đang tải bài viết cộng đồng từ cơ sở dữ liệu...</p>
            </div>
          ) : filteredPosts.length === 0 ? (
            <div className="rounded-2xl border-2 border-dashed border-slate-200 bg-white/70 p-12 text-center">
              <p className="font-display text-lg font-bold text-navy">
                {postStatusFilter === "PENDING"
                  ? "Không có bài viết nào đang chờ duyệt"
                  : "Không có bài viết nào phù hợp"}
              </p>
              <p className="mx-auto mt-1 max-w-sm text-xs text-slate-500">
                {postStatusFilter === "PENDING"
                  ? "Tất cả bài viết cộng đồng đã được xử lý xong hoặc không có vi phạm mới."
                  : "Thử thay đổi điều kiện lọc trạng thái hoặc từ khóa tìm kiếm."}
              </p>
              {postStatusFilter !== "PENDING" && (
                <div className="mt-4">
                  <Button
                    variant="ghost"
                    className="!px-4 !py-1.5 text-xs font-semibold"
                    onClick={() => {
                      setPostStatusFilter("PENDING")
                      setPostTypeFilter("")
                      setPostSearch("")
                      setPostSortOrder("FIFO")
                    }}
                  >
                    Về hàng chờ duyệt
                  </Button>
                </div>
              )}
            </div>
          ) : (
            <div className="grid gap-4">
              {filteredPosts.map((p) => {
                const role = formatRoleBadge(p.authorRole, p.authorId)
                const typeLabel = getPostTypeLabel(p.type)
                const statusInfo = getPostStatusInfo(p)
                const isPending = statusInfo.key === "PENDING"
                const modDetails = getPostModerationDetails(p)

                return (
                  <div
                    key={p.id}
                    className={`rounded-2xl border bg-white p-5 shadow-xs transition-all duration-200 hover:shadow-md ${
                      isPending
                        ? "border-slate-200/90 border-l-[5px] border-l-amber-500"
                        : statusInfo.key === "HIDDEN"
                        ? "border-slate-200/70 border-l-[5px] border-l-rose-500 bg-slate-50/40"
                        : "border-slate-200/80 border-l-[5px] border-l-emerald-500"
                    }`}
                  >
                    {/* Hàng 1: Avatar, Tác giả, Vai trò, Ngày giờ, Loại bài viết, Trạng thái */}
                    <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-100 pb-3">
                      <div className="flex items-center gap-3">
                        <span className="flex size-9 shrink-0 items-center justify-center rounded-full bg-slate-800 text-white font-bold text-xs shadow-xs ring-2 ring-white">
                          {initials(p.authorName || "C")}
                        </span>

                        <div className="min-w-0">
                          <div className="flex items-center gap-2 flex-wrap">
                            <span className="font-semibold text-slate-900 text-sm">{p.authorName}</span>
                            <span className={`inline-flex items-center px-2 py-0.5 rounded-md text-[11px] font-medium border ${role.badgeClass}`}>
                              {role.label}
                            </span>
                            <span className="text-slate-300">·</span>
                            <span className="text-xs text-slate-400 font-normal">{formatDateTime(p.createdAtUtc)}</span>
                          </div>
                        </div>
                      </div>

                      <div className="flex items-center gap-2">
                        <span className={`inline-flex items-center rounded-lg border px-2.5 py-1 text-xs font-medium ${typeLabel.badgeCls}`}>
                          {typeLabel.label}
                        </span>

                        <span className={`inline-flex items-center gap-1.5 rounded-lg px-2.5 py-1 text-xs font-semibold border ${statusInfo.badgeCls}`}>
                          <span className={`size-1.5 rounded-full ${statusInfo.dotCls}`} />
                          {statusInfo.label}
                        </span>
                      </div>
                    </div>

                    {/* Nội dung bài viết (ĐẶT Ở TRÊN ĐỂ NGƯỜI DUYỆT ĐỌC NỘI DUNG THẬT TRƯỚC) */}
                    <div className="py-3">
                      <p className="text-[15px] font-normal text-slate-800 whitespace-pre-line leading-relaxed">
                        {getCleanPostText(p.content)}
                      </p>
                    </div>

                    {/* Ảnh đính kèm bài viết nếu có */}
                    {p.imageUrl && (
                      <div className="mb-3">
                        <img
                          src={p.imageUrl}
                          alt="Ảnh đính kèm"
                          className="max-h-72 rounded-xl border border-slate-200 object-cover"
                        />
                      </div>
                    )}

                    {/* Khung giải trình AI kiểm duyệt (Thiết kế thanh lịch, chuyên nghiệp) */}
                    {(modDetails.reason || modDetails.evidence || isPending) && (
                      <div className="rounded-xl border border-amber-200/70 bg-gradient-to-r from-amber-50/60 via-amber-50/30 to-orange-50/20 p-3.5 text-xs">
                        <div className="flex items-center justify-between gap-2 pb-2 border-b border-amber-200/50 mb-2">
                          <div className="flex items-center gap-2">
                            <span className="flex size-5 items-center justify-center rounded-md bg-amber-500 text-white text-[11px] font-bold shadow-2xs">
                              ✦
                            </span>
                            <span className="font-semibold text-amber-950 text-xs">
                              AI Đánh giá kiểm duyệt
                            </span>
                          </div>
                          {modDetails.confidence !== undefined && modDetails.confidence !== null && (
                            <span className="inline-flex items-center gap-1 rounded-md bg-white/90 px-2 py-0.5 text-[11px] font-semibold text-amber-900 border border-amber-200/80 shadow-2xs">
                              <span className="size-1.5 rounded-full bg-amber-500" />
                              Độ tin cậy: {Math.round(modDetails.confidence)}%
                            </span>
                          )}
                        </div>

                        <div className="space-y-1.5 text-xs text-slate-700">
                          {modDetails.reason ? (
                            <div className="flex items-start gap-1.5">
                              <span className="font-semibold text-amber-950 shrink-0">Lý do:</span>
                              <span className="text-slate-700 leading-relaxed font-normal">{modDetails.reason}</span>
                            </div>
                          ) : (
                            <p className="text-slate-600 italic">
                              Bài viết đang chờ ban quản lý kiểm duyệt theo quy chuẩn cộng đồng.
                            </p>
                          )}

                          {modDetails.evidence && (
                            <div className="flex items-start gap-1.5 pt-0.5">
                              <span className="font-semibold text-amber-950 shrink-0">Nội dung nghi vấn:</span>
                              <span className="rounded bg-amber-100/70 px-1.5 py-0.5 font-medium text-amber-950 border border-amber-200/60 leading-relaxed">
                                "{modDetails.evidence}"
                              </span>
                            </div>
                          )}
                        </div>
                      </div>
                    )}

                    {/* Hàng thao tác dưới cùng: Các nút duyệt / ẩn hiện đại */}
                    <div className="mt-4 flex flex-wrap items-center justify-end gap-2.5 pt-3 border-t border-slate-100">
                      {isPending && (
                        <>
                          <button
                            type="button"
                            disabled={togglingPostId === p.id}
                            onClick={() => setHidingPost(p)}
                            className="inline-flex items-center gap-1.5 rounded-xl border border-slate-200 bg-white px-3.5 py-2 text-xs font-semibold text-slate-700 hover:text-rose-600 hover:bg-rose-50 hover:border-rose-200 transition shadow-2xs cursor-pointer disabled:opacity-50"
                          >
                            <svg className="size-3.5 text-slate-400" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                              <line x1="18" y1="6" x2="6" y2="18" />
                              <line x1="6" y1="6" x2="18" y2="18" />
                            </svg>
                            <span>Từ chối / Ẩn</span>
                          </button>

                          <button
                            type="button"
                            disabled={togglingPostId === p.id}
                            onClick={() => handleApprovePost(p)}
                            className="inline-flex items-center gap-1.5 rounded-xl bg-blue-600 px-4 py-2 text-xs font-semibold text-white shadow-xs hover:bg-blue-700 active:scale-[0.98] transition cursor-pointer disabled:opacity-50"
                          >
                            <svg className="size-3.5 text-white/90" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.5">
                              <polyline points="20 6 9 17 4 12" />
                            </svg>
                            <span>{togglingPostId === p.id ? "Đang xử lý..." : "Phê duyệt"}</span>
                          </button>
                        </>
                      )}

                      {statusInfo.key === "HIDDEN" && (
                        <button
                          type="button"
                          disabled={togglingPostId === p.id}
                          onClick={() => handleRestorePost(p)}
                          className="inline-flex items-center gap-1.5 rounded-xl border border-emerald-300 bg-emerald-50 px-4 py-2 text-xs font-semibold text-emerald-800 hover:bg-emerald-100 transition shadow-2xs cursor-pointer disabled:opacity-50"
                        >
                          <svg className="size-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.5">
                            <polyline points="20 6 9 17 4 12" />
                          </svg>
                          <span>{togglingPostId === p.id ? "Đang xử lý..." : "Hiện lại bài"}</span>
                        </button>
                      )}

                      {statusInfo.key === "APPROVED" && (
                        <button
                          type="button"
                          disabled={togglingPostId === p.id}
                          onClick={() => setHidingPost(p)}
                          className="inline-flex items-center gap-1.5 rounded-xl border border-slate-200 bg-white px-3.5 py-2 text-xs font-semibold text-slate-700 hover:text-rose-600 hover:bg-rose-50 hover:border-rose-200 transition shadow-2xs cursor-pointer disabled:opacity-50"
                        >
                          <span>Ẩn bài viết</span>
                        </button>
                      )}
                    </div>
                  </div>
                )
              })}
            </div>
          )}

          {/* Modal xem chi tiết bài viết và bình luận */}
          {viewingPost && (
            <div
              className="fixed inset-0 z-50 grid place-items-center bg-navy/40 p-4 backdrop-blur-xs"
              role="dialog"
              aria-modal="true"
              aria-label="Chi tiết bài viết"
            >
              <div className="max-h-[90vh] w-full max-w-2xl overflow-y-auto rounded-[28px] bg-white p-6 shadow-2xl">
                <div className="flex items-start justify-between gap-3 border-b border-slate-100 pb-3">
                  <div className="flex items-center gap-3">
                    <span className="flex size-9 items-center justify-center rounded-full bg-brand text-white font-bold text-sm shadow-2xs">
                      {initials(viewingPost.authorName || "C")}
                    </span>
                    <div>
                      <div className="flex items-center gap-2">
                        <h2 className="font-display text-base font-bold text-navy">{viewingPost.authorName}</h2>
                        <span className={`rounded-md border px-1.5 py-0.2 text-[10px] font-semibold ${formatRoleBadge(viewingPost.authorRole, viewingPost.authorId).badgeClass}`}>
                          {formatRoleBadge(viewingPost.authorRole, viewingPost.authorId).label}
                        </span>
                      </div>
                      <p className="text-xs text-slate-500 font-medium">{formatDateTime(viewingPost.createdAtUtc)}</p>
                    </div>
                  </div>
                  <button
                    onClick={() => setViewingPost(null)}
                    className="rounded-lg p-1 text-slate-400 hover:text-navy cursor-pointer font-bold"
                    aria-label="Đóng"
                  >
                    ✕
                  </button>
                </div>

                <div className="mt-4 space-y-3">
                  <div className="text-sm text-slate-900 whitespace-pre-line leading-relaxed">
                    {getCleanPostText(viewingPost.content)}
                  </div>

                  {viewingPost.imageUrl && (
                    <img
                      src={viewingPost.imageUrl}
                      alt="Ảnh đính kèm"
                      className="max-h-80 w-full rounded-xl border border-slate-200 object-cover"
                    />
                  )}

                  {/* Khung phân tích AI trong modal */}
                  {(() => {
                    const mod = getPostModerationDetails(viewingPost)
                    const isPendingView = getPostStatusInfo(viewingPost).key === "PENDING"
                    if (!mod.reason && !mod.evidence && !isPendingView) return null
                    return (
                      <div className="rounded-2xl border border-amber-200 bg-amber-50/70 p-4 text-xs space-y-1.5">
                        <div className="flex items-center justify-between">
                          <p className="font-bold text-amber-950 flex items-center gap-2">
                            <span className="flex size-5 items-center justify-center rounded-md bg-amber-500 text-white text-[11px] font-black">
                              !
                            </span>
                            <span>Kết quả phân tích kiểm duyệt AI</span>
                          </p>
                          {mod.confidence !== undefined && mod.confidence !== null && (
                            <span className="rounded-md bg-amber-100 px-2 py-0.5 text-[11px] font-bold text-amber-900 border border-amber-300">
                              Độ tin cậy: {Math.round(mod.confidence)}%
                            </span>
                          )}
                        </div>
                        {mod.reason && (
                          <p className="text-amber-950 font-medium leading-relaxed">
                            <strong className="font-bold">Lý do chờ duyệt:</strong> {mod.reason}
                          </p>
                        )}
                        {mod.evidence && (
                          <p className="text-amber-900 font-medium leading-relaxed">
                            <strong className="font-bold">Nội dung nghi vấn:</strong> “{mod.evidence}”
                          </p>
                        )}
                      </div>
                    )
                  })()}

                  {/* Danh sách bình luận */}
                  <div className="border-t border-slate-100 pt-4">
                    <h3 className="font-bold text-xs uppercase tracking-wider text-slate-400 mb-3">
                      Bình luận ({postComments.length})
                    </h3>
                    {loadingComments ? (
                      <p className="text-xs text-slate-500 italic py-2">Đang tải bình luận...</p>
                    ) : postComments.length === 0 ? (
                      <p className="text-xs text-slate-400 italic py-2">Chưa có bình luận nào cho bài viết này.</p>
                    ) : (
                      <div className="space-y-2.5 max-h-60 overflow-y-auto pr-1">
                        {postComments.map((c) => (
                          <div key={c.id} className="rounded-xl bg-slate-50 p-3 text-xs border border-slate-100">
                            <div className="flex items-center justify-between gap-2 mb-1">
                              <span className="font-bold text-navy">{c.authorName}</span>
                              <span className="text-[10px] text-slate-400">{formatDateTime(c.createdAtUtc)}</span>
                            </div>
                            <p className="text-slate-700">{c.content}</p>
                          </div>
                        ))}
                      </div>
                    )}
                  </div>
                </div>

                <div className="mt-6 flex flex-wrap justify-end gap-2 border-t border-slate-100 pt-4">
                  {getPostStatusInfo(viewingPost).key === "PENDING" && (
                    <>
                      <Button
                        variant="ghost"
                        className="!text-rose-600 hover:!bg-rose-50"
                        onClick={() => {
                          setHidingPost(viewingPost)
                        }}
                      >
                        Từ chối / Ẩn bài
                      </Button>
                      <Button onClick={() => handleApprovePost(viewingPost)}>
                        Phê duyệt bài
                      </Button>
                    </>
                  )}
                  {getPostStatusInfo(viewingPost).key === "HIDDEN" && (
                    <Button onClick={() => handleRestorePost(viewingPost)}>
                      Hiện lại bài
                    </Button>
                  )}
                  {getPostStatusInfo(viewingPost).key === "APPROVED" && (
                    <Button
                      variant="ghost"
                      className="!text-rose-600 hover:!bg-rose-50"
                      onClick={() => setHidingPost(viewingPost)}
                    >
                      Ẩn bài viết
                    </Button>
                  )}
                </div>
              </div>
            </div>
          )}

          {/* Modal nhập lý do khi Từ chối / Ẩn bài viết */}
          {hidingPost && (
            <ReasonModal
              title={`Ẩn bài viết của ${hidingPost.authorName}`}
              danger
              onClose={() => setHidingPost(null)}
              onSubmit={handleConfirmHidePost}
            />
          )}
        </div>
      )}
    </ManagerShell>
  )
}
