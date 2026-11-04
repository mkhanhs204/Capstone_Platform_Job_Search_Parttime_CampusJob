import { useEffect, useMemo, useRef, useState, type ReactNode } from "react"
import { useStore } from "../store"
import { apiClient, getErrorMessage } from "../api"
import { Button } from "../components/ui"
import CommunitySortMenu from "../components/CommunitySortMenu"
import CommunityTopicMenu from "../components/CommunityTopicMenu"
import CommunityDeleteDialog from "../components/CommunityDeleteDialog"
import CommunityEditDialog from "../components/CommunityEditDialog"
import RichTextEditor from "../components/RichTextEditor"
import { formatCommunityTime, formatRelativeTime, mergeCommunityPosts } from "./communityPresentation"
import { avatarTone, initials } from "../components/seeker"

const reportOptions = [
  { id: "Spam / Quảng cáo", label: "Spam / Quảng cáo", desc: "Nội dung quảng cáo rác, lặp lại hoặc liên kết ngoài độc hại" },
  { id: "Lừa đảo hoặc đa cấp", label: "Lừa đảo / Đa cấp", desc: "Dấu hiệu thu phí ứng tuyển trái phép, thông tin tuyển dụng sai lệch" },
  { id: "Ngôn ngữ xúc phạm", label: "Ngôn từ xúc phạm / Thù ghét", desc: "Quấy rối, công kích cá nhân, xúc phạm danh dự người khác" },
  { id: "Nội dung không phù hợp", label: "Nội dung không phù hợp", desc: "Vi phạm thuần phong mỹ tục hoặc quy chuẩn cộng đồng" },
  { id: "Lý do khác", label: "Lý do khác", desc: "Vấn đề khác cần ban quản lý kiểm tra và can thiệp" },
]

type Post = { id: number; content: string; authorId: string; authorName: string; type: string | number; likeCount: number; createdAtUtc: string; commentCount: number; isHidden: boolean; moderationStatus?: string }
type Comment = { id: number; userId: string; userName?: string; content: string; createdAtUtc?: string }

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
const categoryOf = (post: Post) => categories.find((category) => String(post.type).toUpperCase() === category.id || post.type === category.value || String(post.type).toUpperCase() === ["EXPERIENCE", "TIP", "WARNING"][category.value])
const fold = (value: string) => value.normalize("NFD").replace(/[\u0300-\u036f]/g, "").replace(/đ/g, "d").toLowerCase()
const panel = "rounded-xl border border-rule bg-white"
const primary = "inline-flex items-center justify-center gap-2 rounded-lg bg-[#2563EB] px-4 py-2.5 text-sm font-semibold text-white transition-colors hover:bg-[#1D4ED8] disabled:opacity-50 cursor-pointer"

function Icon({ name, className = "size-4", fill = "none" }: { name: "people" | "search" | "plus" | "globe" | "fire" | "award" | "hash" | "comment" | "close" | "clock" | "shield" | "alert" | "trash" | "heart" | "pencil"; className?: string; fill?: string }) {
  const paths: Record<string, ReactNode> = {
    people: <><circle cx="9" cy="7" r="3" /><path d="M3 21v-3a6 6 0 0 1 12 0v3M16 4a3 3 0 0 1 0 6M21 21v-3a6 6 0 0 0-4-5" /></>,
    search: <><circle cx="10.5" cy="10.5" r="6.5" /><path d="m16 16 5 5" /></>,
    plus: <path d="M12 5v14M5 12h14" />,
    globe: <><circle cx="12" cy="12" r="9" /><ellipse cx="12" cy="12" rx="4" ry="9" /><path d="M3 12h18" /></>,
    fire: <path d="M14 3c1 5-3 5-2 9-2-1-3-3-3-5-3 3-5 6-4 9a7 7 0 0 0 14-1c0-5-3-9-5-12Z" />,
    award: <><circle cx="12" cy="9" r="6" /><path d="m8 14-1 8 5-3 5 3-1-8" /></>,
    hash: <path d="m10 3-4 18M18 3l-4 18M4 9h17M3 15h17" />,
    comment: <path d="M21 11.5a8.5 8.5 0 0 1-8.5 8.5H4l1-4a8.5 8.5 0 1 1 16-4.5Z" />,
    close: <path d="m6 6 12 12M6 18 18 6" />,
    clock: <><circle cx="12" cy="12" r="10" /><polyline points="12 6 12 12 16 14" /></>,
    shield: <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z" />,
    alert: <><circle cx="12" cy="12" r="10" /><line x1="12" y1="8" x2="12" y2="12" /><line x1="12" y1="16" x2="12.01" y2="16" /></>,
    trash: <path d="M3 6h18M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2" />,
    heart: <path d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />,
    pencil: <><path d="M17 3a2.85 2.83 0 1 1 4 4L7.5 20.5 2 22l1.5-5.5Z" /><path d="m15 5 4 4" /></>,
  }
  return <svg viewBox="0 0 24 24" fill={fill} stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" className={className} aria-hidden="true">{paths[name]}</svg>
}

export default function Community() {
  const { user } = useStore()
  const [posts, setPosts] = useState<Post[]>([])
  const [comments, setComments] = useState<Record<number, Comment[]>>({})
  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState("")
  const [text, setText] = useState("")
  const [msg, setMsg] = useState("")
  const [open, setOpen] = useState<number | null>(null)
  const [reply, setReply] = useState("")
  const [rep, setRep] = useState<number | null>(null)
  const [repType, setRepType] = useState<"POST" | "COMMENT">("POST")
  const [selectedReason, setSelectedReason] = useState<string>("")
  const [reportDetail, setReportDetail] = useState<string>("")
  const [query, setQuery] = useState("")
  const [sort, setSort] = useState("newest")
  const [category, setCategory] = useState("ALL")
  const [compose, setCompose] = useState(false)
  const [postType, setPostType] = useState(1)
  const [deleting, setDeleting] = useState<Post | null>(null)
  const [editing, setEditing] = useState<Post | null>(null)
  const [replyingTo, setReplyingTo] = useState<{ commentId: number; authorName: string } | null>(null)
  const replyInputRef = useRef<HTMLInputElement>(null)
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

  const canPost = !!user && user.role !== "admin" && user.role !== "manager"
  const visiblePosts = useMemo(() => posts.filter((post) =>
    (!post.isHidden || post.authorId === user?.id) &&
    (category === "ALL" || categoryOf(post)?.id === category) &&
    fold(post.content + " " + post.authorName).includes(fold(query.trim()))
  ).sort((a, b) => sort === "popular" ? (b.likeCount + b.commentCount) - (a.likeCount + a.commentCount) || b.id - a.id : sort === "oldest" ? a.id - b.id : b.id - a.id), [posts, category, query, sort, user?.id])
  const members = useMemo(() => {
    const counts = new Map<string, { name: string; count: number }>()
    for (const post of posts.filter((post) => !post.isHidden)) {
      const key = post.authorId || post.authorName
      const entry = counts.get(key) ?? { name: post.authorName, count: 0 }
      entry.count++
      counts.set(key, entry)
    }
    return [...counts.values()].sort((a, b) => b.count - a.count).slice(0, 5)
  }, [posts])
  const tags = useMemo(() => {
    const counts = new Map<string, number>()
    for (const post of posts.filter((post) => !post.isHidden)) for (const tag of new Set(post.content.match(/#[\p{L}\p{N}_]+/gu) ?? [])) counts.set(tag, (counts.get(tag) ?? 0) + 1)
    return [...counts.entries()].sort((a, b) => b[1] - a[1]).slice(0, 8)
  }, [posts])
  const startPost = () => {
    if (!user) { window.location.hash = "#/login?next=community"; return }
    if (!canPost) { setMsg("Tài khoản quản trị có thể xem và kiểm duyệt nội dung. Chỉ sinh viên và nhà tuyển dụng được đăng bài."); return }
    setCompose(true)
  }
  const loadPosts = async (signal?: AbortSignal) => {
    const [publicPosts, ownPosts] = await Promise.all([
      apiClient.get<{ items: Post[] }>("/community/posts", { params: { limit: 50, isHidden: false }, signal }),
      user ? apiClient.get<{ items: Post[] }>("/community/posts/mine", { params: { limit: 50 }, signal }) : Promise.resolve(null),
    ])
    if (!signal?.aborted) setPosts(mergeCommunityPosts(publicPosts.data.items, ownPosts?.data.items ?? [], user?.id))
  }
  useEffect(() => {
    const controller = new AbortController()
    void loadPosts(controller.signal).catch((err) => {
      if (!controller.signal.aborted) setError(getErrorMessage(err))
    }).finally(() => { if (!controller.signal.aborted) setLoading(false) })
    return () => controller.abort()
  }, [user?.id])
  const loadComments = async (id: number) => {
    const { data } = await apiClient.get<{ value: { items: Comment[] } }>(`/community/posts/${id}/comments`, { params: { limit: 50 } })
    const items = [...(data.value?.items ?? [])].sort((a, b) => a.id - b.id)
    setComments((current) => ({ ...current, [id]: items }))
  }
  const toggleComments = async (id: number) => {
    if (open === id) { setOpen(null); setReplyingTo(null); return }
    setReply("")
    setReplyingTo(null)
    setError("")
    setOpen(id)
    try { await loadComments(id) } catch (err) { setError(getErrorMessage(err)) }
  }

  const getCommentAuthor = (comment: Comment, post: Post) => {
    if (comment.userName && comment.userName !== "Thành viên") return comment.userName
    if (comment.userId === user?.id) return user.name
    if (comment.userId === post.authorId) return post.authorName
    return "Thành viên"
  }

  const handleReply = (targetComment: Comment, post: Post) => {
    const authorName = getCommentAuthor(targetComment, post)
    setReplyingTo({ commentId: targetComment.id, authorName })
    setReply(`@${authorName} `)
    setTimeout(() => {
      replyInputRef.current?.focus()
    }, 50)
  }

  const renderCommentContent = (content: string, knownNames: string[] = []) => {
    const imgRegex = /(https?:\/\/[^\s]+(?:\.png|\.jpe?g|\.gif|\.webp|res\.cloudinary\.com[^\s]+))/i
    const imgMatch = content.match(imgRegex)
    const imgUrl = imgMatch ? imgMatch[0] : null
    const textWithoutImg = imgUrl ? content.replace(imgUrl, "").trim() : content

    let mentionPart = ""
    let restPart = textWithoutImg

    // Ưu tiên so khớp chính xác với danh sách tên tác giả/người dùng trong bài viết (sắp xếp tên dài trước)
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

    // Nếu không khớp tên cụ thể nhưng bắt đầu bằng @, lấy toàn bộ từ trước dấu cách cuối cùng của tag
    if (!matched && textWithoutImg.startsWith("@")) {
      const fallbackRegex = /^(@[^\s:,!?]+(?:\s+[^\s:,!?]+){0,4})/
      const m = textWithoutImg.match(fallbackRegex)
      if (m) {
        mentionPart = m[1]
        restPart = textWithoutImg.slice(mentionPart.length)
      }
    }

    return (
      <div className="mt-0.5 text-[13px] sm:text-sm text-slate-800 break-words [overflow-wrap:break-word] leading-relaxed">
        {mentionPart && (
          <span className="font-semibold text-blue-600 hover:underline cursor-pointer mr-1">
            {mentionPart}
          </span>
        )}
        <span>{restPart}</span>
        {imgUrl && (
          <div className="mt-2">
            <img
              src={imgUrl}
              alt="Đính kèm"
              className="max-h-64 max-w-full rounded-xl border border-rule/50 shadow-xs object-cover"
              loading="lazy"
            />
          </div>
        )}
      </div>
    )
  }

  const toggleLike = async (postId: number) => {
    if (!user) {
      setError("Vui lòng đăng nhập để thích bài viết.")
      return
    }

    const isLiked = likedPostIds.has(postId)
    const nextLiked = new Set(likedPostIds)
    if (isLiked) {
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

    // Cập nhật giao diện tức thì (optimistic update)
    setPosts((prev) =>
      prev.map((p) => {
        if (p.id !== postId) return p
        return {
          ...p,
          likeCount: isLiked ? Math.max(0, p.likeCount - 1) : p.likeCount + 1,
        }
      })
    )

    try {
      if (isLiked) {
        await apiClient.delete(`/community/posts/${postId}/unlike`)
      } else {
        await apiClient.put(`/community/posts/${postId}/like`)
      }
    } catch (err: any) {
      // Hoàn tác nếu có lỗi
      setLikedPostIds(likedPostIds)
      try {
        localStorage.setItem(`community_liked_posts_${user.id}`, JSON.stringify(Array.from(likedPostIds)))
      } catch {
        // ignore
      }
      setPosts((prev) =>
        prev.map((p) => {
          if (p.id !== postId) return p
          return {
            ...p,
            likeCount: isLiked ? p.likeCount + 1 : Math.max(0, p.likeCount - 1),
          }
        })
      )
      setError(getErrorMessage(err) || "Không thể cập nhật lượt thích. Vui lòng thử lại.")
    }
  }

  const send = async (e?: React.FormEvent, parent?: number) => {
    if (e) e.preventDefault()
    const t = (parent ? reply : text).trim()
    if (!t || busy) return
    setBusy(true)
    setError("")
    setMsg("")
    try {
      let message = "Đã gửi bình luận."
      if (parent) {
        await apiClient.post(`/community/posts/${parent}/comments`, { content: t }, { timeout: 60000 })
        setReply("")
        setReplyingTo(null)
        await loadComments(parent)
      } else {
        const { data } = await apiClient.post<{ message: string }>("/community/posts", { content: t, type: postType }, { timeout: 60000 })
        message = data.message
        setText("")
        setCompose(false)
        setCategory("ALL")
        setQuery("")
        setSort("newest")
      }
      await loadPosts()
      setMsg(message)
    } catch (err) { setError(getErrorMessage(err)) }
    finally { setBusy(false) }
  }

  const openReport = (type: "POST" | "COMMENT", id: number) => {
    setRepType(type)
    setRep(id)
    setSelectedReason("")
    setReportDetail("")
  }

  const submitReport = async () => {
    if (rep === null || !selectedReason || busy) return
    setBusy(true)
    setError("")
    const fullReason = reportDetail.trim()
      ? `${selectedReason}: ${reportDetail.trim()}`
      : selectedReason
    const targetType = repType === "POST" ? 4 : 5
    try {
      await apiClient.post("/reports", { targetType, targetId: String(rep), reason: fullReason })
      setRep(null)
      setSelectedReason("")
      setReportDetail("")
      setMsg("Cảm ơn bạn! Báo cáo đã được gửi tới ban quản lý xem xét.")
    } catch (err) {
      setError(getErrorMessage(err) || "Không thể gửi báo cáo. Vui lòng thử lại sau.")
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
      setComments((current) => { const next = { ...current }; delete next[id]; return next })
      if (open === id) setOpen(null)
      setDeleting(null)
      setMsg("Đã xóa bài viết của bạn.")
    } catch (err) { setDeleting(null); setError(getErrorMessage(err)) }
    finally { setBusy(false) }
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
      <section className="border-b border-rule bg-white">
        <div className="mx-auto max-w-7xl px-5 pb-7 pt-7 sm:px-8">
          <div className="flex flex-col justify-between gap-5 lg:flex-row lg:items-center">
            <div className="flex items-center gap-3">
              <span className="grid size-10 shrink-0 place-items-center rounded-lg border border-[#BFDBFE] bg-[#EFF6FF] text-[#2563EB]"><Icon name="people" className="size-5" /></span>
              <div><h1 className="font-display text-xl font-bold tracking-tight text-[#111827] sm:text-[22px]">Cộng đồng CampusJob</h1><p className="mt-0.5 text-sm text-[#64748B]">Nơi sinh viên chia sẻ kinh nghiệm & cảnh báo thật</p></div>
            </div>
            <div className="flex flex-wrap items-center gap-2">
              <div className="relative min-w-40 flex-1 sm:w-56 sm:flex-none">
                <span className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-[#64748B]"><Icon name="search" /></span>
                <input aria-label="Tìm bài viết" value={query} onChange={(e) => setQuery(e.target.value)} placeholder="Tìm bài viết…" className="w-full rounded-lg border border-[#E2E8F0] bg-white py-2.5 pl-9 pr-9 text-sm text-[#111827] outline-none placeholder:text-[#64748B] focus:border-[#2563EB] focus:ring-2 focus:ring-[#2563EB]/15" />
                {query && <button type="button" aria-label="Xóa tìm kiếm bài viết" onClick={() => setQuery("")} className="absolute right-3 top-1/2 -translate-y-1/2 text-[#64748B] hover:text-[#2563EB]"><Icon name="close" className="size-3.5" /></button>}
              </div>
              <CommunitySortMenu value={sort} onChange={setSort} />
              <button type="button" onClick={startPost} className={primary}><Icon name="plus" />Đăng bài</button>
            </div>
          </div>
          <div className="mt-6 flex flex-wrap gap-2" aria-label="Chủ đề bài viết">
            <button onClick={() => setCategory("ALL")} aria-pressed={category === "ALL"} className={`inline-flex items-center gap-2 rounded-full border px-3.5 py-1.5 text-sm font-medium transition-colors cursor-pointer ${category === "ALL" ? "border-[#2563EB] bg-[#2563EB] text-white" : "border-[#E2E8F0] bg-white text-[#64748B] hover:border-[#CBD5E1] hover:text-[#111827]"}`}><Icon name="globe" />Tất cả</button>
            {categories.map((item) => <button key={item.id} onClick={() => setCategory(item.id)} aria-pressed={category === item.id} className={`inline-flex items-center gap-2 rounded-full border px-3.5 py-1.5 text-sm font-medium transition-all cursor-pointer ${category === item.id ? item.chipActive : item.chipIdle}`}><span className={`size-1.5 rounded-full ${item.dot}`} />{item.label}</button>)}
          </div>
        </div>
      </section>

      <div className="mx-auto grid max-w-7xl items-start gap-7 px-5 py-8 sm:px-8 lg:grid-cols-[minmax(240px,1fr)_minmax(0,2.08fr)]">
        <aside className="order-2 grid gap-5 sm:grid-cols-2 lg:order-1 lg:grid-cols-1" aria-label="Thông tin cộng đồng">
          <section className={`${panel} p-5`}>
            <h2 className="flex items-center gap-2 text-sm font-bold text-[#111827]"><span className="grid size-8 place-items-center rounded-xl bg-[#FFEDD5] text-[#EA580C]"><Icon name="fire" /></span>Chủ đề nổi bật</h2>
            <div className="mt-4 space-y-1.5">
              {posts.length ? categories.map((item) => { const count = posts.filter((post) => categoryOf(post)?.id === item.id).length; return <button key={item.id} onClick={() => setCategory(category === item.id ? "ALL" : item.id)} className={`flex w-full items-center justify-between rounded-xl px-3 py-2.5 text-left text-sm font-medium transition-colors cursor-pointer ${category === item.id ? "bg-[#EFF6FF] text-[#1D4ED8]" : "text-[#111827] hover:bg-[#F8FAFC]"}`}><span className="flex items-center gap-2.5"><span className={`size-2 rounded-full ${item.dot}`} />{item.label}</span><span className={`rounded-md px-2 py-0.5 text-xs font-semibold tabular-nums ${item.badge}`}>{count}</span></button> }) : <p className="py-6 text-center text-xs text-[#64748B]">{loading ? "Đang tải…" : "Chưa có dữ liệu"}</p>}
            </div>
          </section>
          <section className={`${panel} p-5`}>
            <h2 className="flex items-center gap-2 text-sm font-bold text-[#111827]"><span className="grid size-8 place-items-center rounded-xl bg-[#FEF3C7] text-[#D97706]"><Icon name="award" /></span>Top thành viên năng động</h2>
            <div className="mt-5 space-y-4">
              {members.map((member, index) => <div key={member.name + index} className="flex items-center gap-3"><span className={`grid size-9 shrink-0 place-items-center rounded-full text-xs font-bold ${avatarTone(member.name)}`}>{initials(member.name)}</span><div className="min-w-0 flex-1"><p className="truncate text-sm font-semibold text-[#111827]">{member.name}</p><p className="mt-0.5 text-xs text-[#64748B]">{member.count} bài chia sẻ</p></div><span className="rounded-md bg-[#F1F5F9] px-2 py-0.5 text-xs font-semibold text-[#64748B]">#{index + 1}</span></div>)}
              {!members.length && <p className="py-5 text-center text-xs text-[#64748B]">{loading ? "Đang tải…" : "Chưa có dữ liệu"}</p>}
            </div>
            {members.length > 0 && <p className="mt-5 border-t border-[#E2E8F0] pt-3 text-xs text-[#64748B]">Theo các bài viết trong danh sách hiện tại</p>}
          </section>
          <section className={`${panel} p-5`}>
            <h2 className="flex items-center gap-2 text-sm font-bold text-[#111827]"><span className="grid size-8 place-items-center rounded-xl bg-[#EFF6FF] text-[#2563EB]"><Icon name="hash" className="size-4" /></span>Tag phổ biến</h2>
            <div className="mt-4 flex flex-wrap gap-2">{tags.map(([tag, count]) => <button key={tag} onClick={() => setQuery(tag)} className="rounded-lg border border-[#BFDBFE] bg-[#EFF6FF] px-3 py-1.5 text-xs font-semibold text-[#1D4ED8] hover:bg-[#DBEAFE] cursor-pointer">{tag} <span className="ml-1 text-[#2563EB]">{count}</span></button>)}</div>
            {!tags.length && <p className="mt-3 pb-2 text-xs text-[#64748B]">Chưa có hashtag trong các bài viết.</p>}
          </section>
        </aside>

        <main className="order-1 min-w-0 lg:order-2" aria-label="Bảng tin cộng đồng">
          {/* Card Soạn thảo bài viết */}
          <div className={`${panel} p-4 sm:p-5 transition-all`}>
            <div className="flex items-center gap-3">
              <span className={`grid size-10 shrink-0 place-items-center rounded-full text-sm font-bold ${avatarTone(user?.name)}`} >
                {user ? initials(user.name) : <Icon name="people" className="size-5" />}
              </span>
              {!compose ? (
                <button
                  type="button"
                  onClick={startPost}
                  className="flex-1 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3 text-left text-sm text-[#64748B] transition-colors hover:border-[#CBD5E1] hover:bg-white cursor-pointer"
                >
                  Hãy nhập suy nghĩ của bạn…
                </button>
              ) : (
                <div className="flex flex-1 items-center justify-between">
                  <h3 className="font-semibold text-navy text-sm">Tạo bài viết chia sẻ mới</h3>
                  <div className="flex items-center gap-2">
                    <CommunityTopicMenu value={postType} onChange={setPostType} disabled={busy} />
                    <button
                      type="button"
                      disabled={busy}
                      onClick={() => setCompose(false)}
                      className="rounded-full p-1.5 text-ink-soft hover:bg-slate-100 hover:text-navy cursor-pointer"
                      title="Đóng soạn thảo"
                    >
                      <Icon name="close" className="size-4" />
                    </button>
                  </div>
                </div>
              )}
            </div>

            {/* Trình soạn thảo Rich Text Editor (Gmail Style) */}
            {compose && canPost && (
              <div className="mt-4 pt-3 border-t border-rule/40">
                <RichTextEditor
                  value={text}
                  onChange={setText}
                  placeholder="Hãy nhập suy nghĩ của bạn…"
                  disabled={busy}
                  busy={busy}
                  onCancel={() => setCompose(false)}
                  onSubmit={() => void send()}
                  submitLabel="Đăng bài"
                />
              </div>
            )}
          </div>

          {msg && <p role="status" className="mt-4 rounded-lg border border-[#e7dcbc] bg-butter px-4 py-3 text-sm text-[#6b5214]">{msg}</p>}
          {error && <p role="alert" className="mt-4 rounded-2xl bg-pink/40 px-4 py-3 text-sm text-danger">{error}</p>}
          <p className="px-1 py-5 text-xs text-[#64748B]" aria-live="polite">{loading ? "Đang tải bài viết…" : <><span className="font-semibold text-[#111827]">{visiblePosts.length}</span> bài viết{query.trim() ? ` cho “${query.trim()}”` : ""}</>}</p>
          <div className="grid gap-5">
            {visiblePosts.map((post) => {
              const postCategory = categoryOf(post)
              const rawLines = post.content.split("\n")
              const hasMultiLines = rawLines.length > 1
              const title = rawLines[0] || post.content
              const body = rawLines.slice(1).join("\n").trim()
              const isHtml = post.content.includes("<") && post.content.includes(">")

              return (
                <article key={post.id} className={`${panel} p-5 sm:p-6 transition-all hover:shadow-md min-w-0 overflow-hidden`}>
                  {/* Hộp thông báo trạng thái kiểm duyệt */}
                  {(post.isHidden || post.moderationStatus === "FLAGGED") && (
                    <div className={`mb-4 flex items-start gap-3 rounded-2xl border px-4 py-3 text-sm ${
                      post.isHidden
                        ? post.moderationStatus === "PENDING_REVIEW"
                          ? "border-amber-200/90 bg-amber-50/80 text-amber-900"
                          : "border-slate-200 bg-slate-50 text-slate-700"
                        : "border-rose-200 bg-rose-50/80 text-rose-900"
                    }`}>
                      <span className="mt-0.5 shrink-0">
                        {post.isHidden ? (
                          post.moderationStatus === "PENDING_REVIEW" ? (
                            <Icon name="clock" className="size-4 text-amber-600" />
                          ) : (
                            <Icon name="shield" className="size-4 text-slate-500" />
                          )
                        ) : (
                          <Icon name="alert" className="size-4 text-rose-600" />
                        )}
                      </span>
                      <div className="flex-1">
                        <p className="font-semibold text-[13px]">
                          {post.isHidden
                            ? post.moderationStatus === "PENDING_REVIEW"
                              ? "Chờ kiểm duyệt · Chỉ bạn nhìn thấy"
                              : "Bài viết đã ẩn · Chỉ bạn nhìn thấy"
                            : "Cảnh báo nội dung"}
                        </p>
                        <p className="mt-0.5 text-xs leading-relaxed opacity-90">
                          {post.isHidden
                            ? post.moderationStatus === "PENDING_REVIEW"
                              ? "Bài viết đang chờ ban quản trị phê duyệt theo quy chuẩn cộng đồng. Trong thời gian này, bài viết chỉ hiển thị với bạn."
                              : "Bài viết chưa hiển thị công khai theo quy tắc kiểm duyệt."
                            : "Bài viết có dấu hiệu cần lưu ý. Hãy kiểm tra thông tin cẩn thận trước khi liên hệ hoặc giao dịch."}
                        </p>
                      </div>
                    </div>
                  )}

                  {/* Header tác giả */}
                  <div className="flex items-center gap-3">
                    <span className={`grid size-10 shrink-0 place-items-center rounded-full text-sm font-bold ${avatarTone(post.authorName)}`}>
                      {initials(post.authorName)}
                    </span>
                    <div className="min-w-0 flex-1">
                      <p className="truncate text-sm font-bold text-[#111827]">{post.authorName}</p>
                      <time dateTime={post.createdAtUtc} title="Giờ Việt Nam (UTC+7)" className="mt-0.5 block text-xs text-[#64748B]">
                        {formatCommunityTime(post.createdAtUtc)}
                      </time>
                    </div>
                    {postCategory && (
                      <button onClick={() => setCategory(postCategory.id)} className={`rounded-full px-3 py-1 text-xs font-semibold transition hover:opacity-90 cursor-pointer ${postCategory.color}`}>
                        {postCategory.label}
                      </button>
                    )}
                  </div>

                  {/* Nội dung bài viết (Hỗ trợ cả HTML Rich Text & Plain Text) */}
                  <div className="mt-4 min-w-0 overflow-hidden">
                    {isHtml ? (
                      <div
                        className="prose prose-sm max-w-none text-navy leading-relaxed break-words [overflow-wrap:break-word] [&_img]:my-3 [&_img]:max-h-96 [&_img]:rounded-2xl [&_img]:border [&_img]:border-rule/50 [&_img]:shadow-sm [&_ul]:list-disc [&_ul]:pl-5 [&_ol]:list-decimal [&_ol]:pl-5 [&_blockquote]:border-l-4 [&_blockquote]:border-brand/40 [&_blockquote]:pl-3 [&_blockquote]:italic"
                        dangerouslySetInnerHTML={{ __html: post.content }}
                      />
                    ) : hasMultiLines ? (
                      <>
                        <h2
                          className="font-display text-base sm:text-lg font-bold leading-snug text-navy break-words [overflow-wrap:break-word]"
                        >
                          {title}
                        </h2>
                        {body.length > 0 && (
                          <p
                            className="mt-2.5 whitespace-pre-line text-sm leading-relaxed text-ink-soft break-words [overflow-wrap:break-word]"
                          >
                            {body}
                          </p>
                        )}
                      </>
                    ) : (
                      <p
                        className="whitespace-pre-line text-[15px] leading-relaxed text-navy break-words [overflow-wrap:break-word]"
                      >
                        {post.content}
                      </p>
                    )}
                  </div>

                  {/* Footer của bài viết */}
                  <div className="mt-5 flex items-center justify-between gap-4 border-t border-rule/40 pt-3.5 text-xs font-medium text-ink-soft">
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
                        <span className="inline-flex items-center gap-1.5 rounded-full bg-amber-50 px-2.5 py-1 text-[11px] font-semibold text-amber-700 ring-1 ring-inset ring-amber-600/20">
                          <span className="size-1.5 rounded-full bg-amber-500 animate-pulse" />
                          {post.moderationStatus === "PENDING_REVIEW" ? "Đang chờ duyệt" : "Đã ẩn"}
                        </span>
                      )}
                    </div>

                    <div>
                      {post.authorId === user?.id ? (
                        <div className="flex items-center gap-2">
                          <button
                            type="button"
                            className="inline-flex items-center gap-1.5 rounded-xl border border-rule/70 bg-white px-3 py-1.5 text-xs font-semibold text-ink-soft transition hover:border-brand/40 hover:bg-sky/30 hover:text-navy cursor-pointer"
                            onClick={() => setEditing(post)}
                          >
                            <Icon name="pencil" className="size-3.5 text-brand" />
                            Chỉnh sửa
                          </button>
                          <button
                            type="button"
                            className="inline-flex items-center gap-1.5 rounded-xl border border-red-200 bg-red-50/70 px-3 py-1.5 text-xs font-semibold text-danger transition hover:bg-red-100 hover:border-red-300 cursor-pointer"
                            onClick={() => setDeleting(post)}
                          >
                            <Icon name="trash" className="size-3.5" />
                            Xóa bài viết
                          </button>
                        </div>
                      ) : user ? (
                        <button className="rounded-lg px-2 py-1 text-ink-soft/80 transition hover:bg-slate-100 hover:text-danger cursor-pointer" onClick={() => openReport("POST", post.id)}>
                          Báo cáo
                        </button>
                      ) : null}
                    </div>
                  </div>

                  {/* Phần bình luận (Định dạng phân cấp / YouTube & Facebook Style) */}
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
                            const postComments = comments[post.id] ?? []
                            const knownNames = Array.from(
                              new Set([
                                post.authorName,
                                ...(user?.name ? [user.name] : []),
                                ...postComments.map((c) => getCommentAuthor(c, post)),
                              ])
                            )

                            return postComments.map((comment) => {
                              const commentAuthor = getCommentAuthor(comment, post)
                              const isAuthor = comment.userId === post.authorId
                              const timeDisplay = formatRelativeTime(comment.createdAtUtc)
                              const isReply = comment.content.trim().startsWith("@")

                              return (
                                <div
                                  key={comment.id}
                                  className={`flex items-start gap-3 transition-colors ${
                                    isReply ? "ml-9 sm:ml-12" : ""
                                  }`}
                                >
                                {/* Avatar */}
                                <span
                                  className={`shrink-0 grid place-items-center rounded-full font-bold ${avatarTone(commentAuthor)} ${
                                    isReply ? "size-7 sm:size-8 text-[11px]" : "size-8 sm:size-9 text-xs"
                                  }`}
                                >
                                  {initials(commentAuthor)}
                                </span>

                                {/* Khung nội dung comment */}
                                <div className="min-w-0 flex-1">
                                  {/* Tên tác giả · Thời gian · Huy hiệu Author */}
                                  <div className="flex flex-wrap items-center gap-1.5 text-xs">
                                    <span className="font-semibold text-slate-900 text-[13px] sm:text-sm">
                                      {commentAuthor}
                                    </span>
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
                                            <path d="M12 14c1.66 0 3-1.34 3-3V5c0-1.66-1.34-3-3-3S9 3.34 9 5v6c0 1.66 1.34 3 3 3z"/>
                                            <path d="M17 11c0 2.76-2.24 5-5 5s-5-2.24-5-5H5c0 3.53 2.61 6.43 6 6.92V21h2v-3.08c3.39-.49 6-3.39 6-6.92h-2z"/>
                                          </svg>
                                          Author
                                        </span>
                                      </>
                                    )}
                                  </div>

                                  {/* Nội dung bình luận (Highlight @Tag màu xanh, render ảnh nếu có) */}
                                  {renderCommentContent(comment.content, knownNames)}

                                  {/* Nút thao tác: Trả lời / Báo cáo (không cần like comment) */}
                                  <div className="mt-1 flex items-center gap-3 text-xs font-semibold text-ink-soft">
                                    {canPost && (
                                      <button
                                        type="button"
                                        onClick={() => handleReply(comment, post)}
                                        className="text-ink-soft hover:text-navy hover:underline cursor-pointer transition"
                                      >
                                        Trả lời
                                      </button>
                                    )}
                                    {user && (
                                      <button
                                        type="button"
                                        onClick={() => openReport("COMMENT", comment.id)}
                                        className="text-ink-soft/60 hover:text-danger cursor-pointer transition font-normal"
                                      >
                                        Báo cáo
                                      </button>
                                    )}
                                  </div>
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
                                <svg className="size-3.5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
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
                          <form onSubmit={(e) => void send(e, post.id)} className="flex items-start gap-2.5">
                            <span className={`grid size-8 shrink-0 place-items-center rounded-full text-xs font-bold mt-0.5 ${avatarTone(user?.name)}`} >
                              {user ? initials(user.name) : <Icon name="people" className="size-4" />}
                            </span>
                            <div className="flex-1 flex gap-2">
                              <input
                                ref={replyInputRef}
                                aria-label="Bình luận"
                                value={reply}
                                onChange={(e) => setReply(e.target.value)}
                                placeholder="Viết bình luận…"
                                className="flex-1 rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm text-[#111827] placeholder:text-[#64748B] outline-none transition focus:border-[#2563EB] focus:ring-2 focus:ring-[#2563EB]/15"
                              />
                              <button type="submit" disabled={busy || !reply.trim()} className="rounded-lg bg-[#2563EB] px-4 py-2 text-xs font-semibold text-white transition hover:bg-[#1D4ED8] disabled:opacity-50 cursor-pointer">
                                Gửi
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
            {loading && <div role="status" className={`${panel} p-12 text-center text-sm text-ink-soft`}>Đang tải các chia sẻ từ cộng đồng…</div>}
            {!loading && !error && !visiblePosts.length && <div className={`${panel} flex min-h-72 flex-col items-center justify-center px-6 py-12 text-center`}><span className="mb-5 grid size-20 place-items-center rounded-full bg-sky/60 text-brand"><Icon name="search" className="size-10" /></span><h2 className="font-display text-lg font-bold text-navy">{posts.length ? "Không tìm thấy bài viết" : "Chưa có bài viết nào"}</h2><p className="mt-2 text-sm text-ink-soft">{posts.length ? "Thử từ khóa khác hoặc xem tất cả chủ đề." : "Hãy là người đầu tiên chia sẻ trong danh mục này!"}</p><button className={`${primary} mt-6`} onClick={posts.length ? () => { setQuery(""); setCategory("ALL") } : startPost}>{posts.length ? "Xem tất cả bài viết" : "Đăng bài ngay"}</button></div>}
          </div>
        </main>
      </div>
      {deleting && <CommunityDeleteDialog post={deleting} busy={busy} onCancel={() => setDeleting(null)} onConfirm={() => void deletePost()} />}
      {editing && <CommunityEditDialog post={editing} busy={busy} onCancel={() => setEditing(null)} onSave={savePostEdit} />}
      {rep !== null && (
        <div
          className="theme-pro fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4 transition-opacity"
          role="dialog"
          aria-modal="true"
          aria-labelledby="report-modal-title"
        >
          <div className="w-full max-w-md overflow-hidden rounded-xl border border-rule bg-white p-6 shadow-xl transition-all">
            {/* Header */}
            <div className="flex items-start justify-between gap-3">
              <div className="flex items-center gap-3">
                <span className="grid size-9 place-items-center rounded-lg border border-rule bg-snow text-danger shrink-0">
                  <svg className="size-5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
                    <path d="M4 15s1-1 4-1 5 2 8 2 4-1 4-1V3s-1 1-4 1-5-2-8-2-4 1-4 1z" />
                    <line x1="4" y1="22" x2="4" y2="15" />
                  </svg>
                </span>
                <div>
                  <h2 id="report-modal-title" className="font-display text-lg font-bold text-navy">
                    Báo cáo {repType === "POST" ? "bài viết" : "bình luận"}
                  </h2>
                  <p className="text-xs text-[#64748B] mt-0.5">
                    Báo cáo sẽ được gửi tới ban quản lý xem xét bảo mật.
                  </p>
                </div>
              </div>
              <button
                type="button"
                onClick={() => setRep(null)}
                disabled={busy}
                className="rounded-full p-1.5 text-ink-soft hover:bg-slate-100 hover:text-navy cursor-pointer transition"
                title="Đóng"
              >
                <Icon name="close" className="size-4" />
              </button>
            </div>

            {/* Danh sách lý do vi phạm */}
            <div className="mt-5 space-y-2">
              <label className="block text-xs font-semibold text-slate-700">
                Chọn lý do vi phạm:
              </label>
              <div className="grid gap-2">
                {reportOptions.map((opt) => {
                  const isSelected = selectedReason === opt.id
                  return (
                    <button
                      key={opt.id}
                      type="button"
                      disabled={busy}
                      onClick={() => setSelectedReason(opt.id)}
                      className={`flex w-full items-start gap-3 rounded-xl border p-3 text-left transition cursor-pointer ${
                        isSelected
                          ? "border-[#2563EB] bg-[#EFF6FF]/60"
                          : "border-[#E2E8F0] bg-white hover:bg-[#F8FAFC]"
                      }`}
                    >
                      <div className="flex-1 min-w-0">
                        <p className="text-sm font-medium text-[#111827]">
                          {opt.label}
                        </p>
                        <p className="text-xs text-[#64748B] mt-0.5 line-clamp-2">
                          {opt.desc}
                        </p>
                      </div>
                      <span
                        className={`size-4 rounded-full border-2 grid place-items-center mt-1 shrink-0 ${
                          isSelected ? "border-[#2563EB] bg-[#2563EB]" : "border-[#CBD5E1] bg-white"
                        }`}
                      >
                        {isSelected && <span className="size-1.5 rounded-full bg-white" />}
                      </span>
                    </button>
                  )
                })}
              </div>
            </div>

            {/* Chi tiết thêm (tùy chọn) */}
            <div className="mt-4">
              <label htmlFor="report-detail-input" className="block text-xs font-semibold text-slate-700">
                Mô tả thêm chi tiết (tùy chọn):
              </label>
              <textarea
                id="report-detail-input"
                rows={2}
                value={reportDetail}
                onChange={(e) => setReportDetail(e.target.value)}
                disabled={busy}
                placeholder="Cung cấp thêm ngữ cảnh hoặc chi tiết vi phạm…"
                className="mt-1.5 w-full rounded-lg border border-rule bg-white p-2.5 text-xs text-navy outline-none transition focus:border-brand/60 focus:ring-2 focus:ring-brand/15 resize-none"
              />
            </div>

            {/* Nút hành động */}
            <div className="mt-6 flex items-center justify-end gap-2.5 border-t border-rule/40 pt-4">
              <Button
                variant="ghost"
                type="button"
                disabled={busy}
                onClick={() => setRep(null)}
                className="!rounded-xl !px-4 !py-2 text-xs"
              >
                Hủy
              </Button>
              <Button
                type="button"
                disabled={busy || !selectedReason}
                onClick={() => void submitReport()}
                className="!rounded-lg !px-5 !py-2 text-xs !bg-danger hover:!bg-[#a83625] text-white font-medium disabled:opacity-40"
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
