import { useEffect, useMemo, useRef, useState, type ReactNode } from "react"
import { useStore } from "../store"
import { apiClient, getErrorMessage } from "../api"
import { Button } from "../components/ui"
import CommunitySortMenu from "../components/CommunitySortMenu"
import CommunityTopicMenu from "../components/CommunityTopicMenu"
import CommunityDeleteDialog from "../components/CommunityDeleteDialog"
import { formatCommunityTime, mergeCommunityPosts } from "./communityPresentation"
import { areaCls, initials } from "../components/seeker"

const reasons = ["Spam / quảng cáo", "Lừa đảo", "Ngôn ngữ xúc phạm", "Nội dung không phù hợp"]

type Post = { id: number; content: string; authorId: string; authorName: string; type: string | number; likeCount: number; createdAtUtc: string; commentCount: number; isHidden: boolean; moderationStatus?: string }
type Comment = { id: number; userId: string; content: string }

const categories = [
  { id: "EXPERIENCE", label: "Kinh nghiệm", value: 0, color: "bg-lilac/50 text-[#6744b8]" },
  { id: "TIP", label: "Mẹo hữu ích", value: 1, color: "bg-sky text-brand" },
  { id: "WARNING", label: "Cảnh báo", value: 2, color: "bg-peach/60 text-[#b4531a]" },
]
const categoryOf = (post: Post) => categories.find((category) => String(post.type).toUpperCase() === category.id || post.type === category.value || String(post.type).toUpperCase() === ["EXPERIENCE", "TIP", "WARNING"][category.value])
const fold = (value: string) => value.normalize("NFD").replace(/[\u0300-\u036f]/g, "").replace(/đ/g, "d").toLowerCase()
const panel = "rounded-[20px] border border-rule/45 bg-white shadow-[0_1px_2px_rgba(15,23,42,0.06)]"
const primary = "inline-flex items-center justify-center gap-2 rounded-2xl bg-gradient-to-r from-[#1764ff] to-[#812bff] px-5 py-2.5 text-sm font-semibold text-white shadow-[0_5px_12px_-4px_rgba(59,87,255,.5)] transition-opacity hover:opacity-90 disabled:opacity-50"

function Icon({ name, className = "size-4" }: { name: "people" | "search" | "plus" | "globe" | "fire" | "award" | "hash" | "comment" | "close"; className?: string }) {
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
  }
  return <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" className={className} aria-hidden="true">{paths[name]}</svg>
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
  const [query, setQuery] = useState("")
  const [sort, setSort] = useState("newest")
  const [category, setCategory] = useState("ALL")
  const [compose, setCompose] = useState(false)
  const [postType, setPostType] = useState(1)
  const [deleting, setDeleting] = useState<Post | null>(null)
  const editor = useRef<HTMLTextAreaElement>(null)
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
    requestAnimationFrame(() => { editor.current?.scrollIntoView({ block: "center", behavior: "smooth" }); editor.current?.focus({ preventScroll: true }) })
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
    setComments((current) => ({ ...current, [id]: data.value.items }))
  }
  const toggleComments = async (id: number) => {
    if (open === id) { setOpen(null); return }
    setReply("")
    setError("")
    setOpen(id)
    try { await loadComments(id) } catch (err) { setError(getErrorMessage(err)) }
  }

  const send = async (e: React.FormEvent, parent?: number) => {
    e.preventDefault()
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

  const report = async (reason: string) => {
    if (rep === null || busy) return
    setBusy(true)
    setError("")
    try {
      await apiClient.post("/reports", { targetType: repType, targetId: String(rep), reason })
      setRep(null)
      setMsg("Cảm ơn bạn, báo cáo đã được gửi tới quản lý.")
    } catch (err) { setRep(null); setError(getErrorMessage(err)) }
    finally { setBusy(false) }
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

  return (
    <div className="min-h-[calc(100vh-72px)] flex-1 bg-[#f6f7fb]">
      <section className="border-b border-rule/55 bg-white" style={{ backgroundImage: "radial-gradient(#dce4fa 0.6px, transparent 0.6px)", backgroundSize: "28px 28px" }}>
        <div className="mx-auto max-w-7xl px-5 pb-7 pt-7 sm:px-8">
          <div className="flex flex-col justify-between gap-5 lg:flex-row lg:items-center">
            <div className="flex items-center gap-3">
              <span className="grid size-11 shrink-0 place-items-center rounded-2xl bg-gradient-to-br from-[#4b7aff] to-[#812bff] text-white shadow-lg shadow-brand/15"><Icon name="people" className="size-6" /></span>
              <div><h1 className="font-display text-xl font-extrabold tracking-tight text-navy sm:text-2xl">Cộng đồng CampusJob</h1><p className="mt-0.5 text-sm text-ink-soft/75">Nơi sinh viên chia sẻ kinh nghiệm & cảnh báo thật</p></div>
            </div>
            <div className="flex flex-wrap items-center gap-2">
              <div className="relative min-w-40 flex-1 sm:w-52 sm:flex-none">
                <span className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-ink-soft/55"><Icon name="search" /></span>
                <input aria-label="Tìm bài viết" value={query} onChange={(e) => setQuery(e.target.value)} placeholder="Tìm bài viết…" className="w-full rounded-2xl border border-transparent bg-[#f1f2f6] py-2.5 pl-9 pr-9 text-sm outline-none focus:border-brand focus:bg-white" />
                {query && <button type="button" aria-label="Xóa tìm kiếm bài viết" onClick={() => setQuery("")} className="absolute right-3 top-1/2 -translate-y-1/2 text-ink-soft hover:text-brand"><Icon name="close" className="size-3.5" /></button>}
              </div>
              <CommunitySortMenu value={sort} onChange={setSort} />
              <button type="button" onClick={startPost} className={primary}><Icon name="plus" />Đăng bài</button>
            </div>
          </div>
          <div className="mt-6 flex flex-wrap gap-2" aria-label="Chủ đề bài viết">
            <button onClick={() => setCategory("ALL")} aria-pressed={category === "ALL"} className={`inline-flex items-center gap-2 rounded-full px-4 py-2 text-sm font-semibold ${category === "ALL" ? "bg-[#1764ff] text-white shadow-sm shadow-brand/25" : "bg-white text-ink-soft hover:bg-mist"}`}><Icon name="globe" />Tất cả</button>
            {categories.map((item) => <button key={item.id} onClick={() => setCategory(item.id)} aria-pressed={category === item.id} className={`rounded-full px-4 py-2 text-sm font-medium transition-colors ${category === item.id ? "bg-[#1764ff] text-white" : "text-ink-soft hover:bg-mist"}`}>{item.label}</button>)}
          </div>
        </div>
      </section>

      <div className="mx-auto grid max-w-7xl items-start gap-7 px-5 py-8 sm:px-8 lg:grid-cols-[minmax(240px,1fr)_minmax(0,2.08fr)]">
        <aside className="order-2 grid gap-5 sm:grid-cols-2 lg:order-1 lg:grid-cols-1" aria-label="Thông tin cộng đồng">
          <section className={`${panel} p-5`}>
            <h2 className="flex items-center gap-2 text-sm font-bold text-navy"><span className="grid size-8 place-items-center rounded-xl bg-peach/65 text-orange-500"><Icon name="fire" /></span>Chủ đề nổi bật</h2>
            <div className="mt-4 space-y-1">
              {posts.length ? categories.map((item) => { const count = posts.filter((post) => categoryOf(post)?.id === item.id).length; return <button key={item.id} onClick={() => setCategory(category === item.id ? "ALL" : item.id)} className={`flex w-full items-center justify-between rounded-xl px-3 py-2.5 text-left text-sm transition-colors ${category === item.id ? "bg-sky text-brand" : "text-ink-soft hover:bg-snow"}`}><span>{item.label}</span><span className="rounded-lg bg-snow px-2 py-0.5 text-xs font-semibold tabular-nums">{count}</span></button> }) : <p className="py-6 text-center text-xs text-ink-soft/60">{loading ? "Đang tải…" : "Chưa có dữ liệu"}</p>}
            </div>
          </section>
          <section className={`${panel} p-5`}>
            <h2 className="flex items-center gap-2 text-sm font-bold text-navy"><span className="grid size-8 place-items-center rounded-xl bg-butter/65 text-amber-500"><Icon name="award" /></span>Top thành viên năng động</h2>
            <div className="mt-5 space-y-4">
              {members.map((member, index) => <div key={member.name + index} className="flex items-center gap-3"><span className="grid size-9 shrink-0 place-items-center rounded-full bg-lilac/55 text-xs font-bold text-[#6744b8]">{initials(member.name)}</span><div className="min-w-0 flex-1"><p className="truncate text-sm font-semibold text-navy">{member.name}</p><p className="mt-0.5 text-xs text-ink-soft/70">{member.count} bài chia sẻ</p></div><span className="text-xs font-semibold text-ink-soft/55">#{index + 1}</span></div>)}
              {!members.length && <p className="py-5 text-center text-xs text-ink-soft/60">{loading ? "Đang tải…" : "Chưa có dữ liệu"}</p>}
            </div>
            {members.length > 0 && <p className="mt-5 border-t border-rule/40 pt-3 text-[11px] text-ink-soft/55">Theo các bài viết trong danh sách hiện tại</p>}
          </section>
          <section className={`${panel} p-5`}>
            <h2 className="flex items-center gap-2 text-sm font-bold text-navy"><span className="text-ink-soft/60"><Icon name="hash" className="size-5" /></span>Tag phổ biến</h2>
            <div className="mt-5 flex flex-wrap gap-2">{tags.map(([tag, count]) => <button key={tag} onClick={() => setQuery(tag)} className="rounded-lg bg-snow px-3 py-1.5 text-xs font-medium text-brand hover:bg-sky">{tag} <span className="text-ink-soft/60">{count}</span></button>)}</div>
            {!tags.length && <p className="pb-3 text-xs text-ink-soft/60">Chưa có hashtag trong các bài viết.</p>}
          </section>
        </aside>

        <main className="order-1 min-w-0 lg:order-2" aria-label="Bảng tin cộng đồng">
          <div className={`${panel} p-4`}>
            <div className="flex items-center gap-3">
              <span className="grid size-10 shrink-0 place-items-center rounded-full bg-gradient-to-br from-[#5d8bff] to-[#8c52ff] text-sm font-bold text-white ring-2 ring-brand/10">{user ? initials(user.name) : <Icon name="people" className="size-5" />}</span>
              <button type="button" onClick={startPost} className="flex-1 rounded-2xl border border-rule/60 bg-[#f8f9fc] px-4 py-3 text-left text-sm text-ink-soft/65 transition-colors hover:border-brand/50 hover:bg-white">Bạn đang nghĩ gì? Chia sẻ với cộng đồng…</button>
            </div>
            {compose && canPost && <form onSubmit={(e) => void send(e)} className="mt-4 border-t border-rule/40 pt-4">
              <label htmlFor="post" className="mb-2 block text-sm font-semibold">Chia sẻ của bạn</label>
              <textarea ref={editor} id="post" rows={5} maxLength={1000} value={text} onChange={(e) => setText(e.target.value)} placeholder="Chia sẻ kinh nghiệm, mẹo hay hoặc cảnh báo tới cộng đồng…" className={areaCls} />
              <div className="mt-3 flex flex-wrap items-center gap-2"><div className="mr-auto flex items-center gap-3"><CommunityTopicMenu value={postType} onChange={setPostType} disabled={busy} /><span className="text-xs text-ink-soft/60">{text.length}/1.000 ký tự</span></div><button type="button" disabled={busy} onClick={() => setCompose(false)} className="px-4 py-2 text-sm text-ink-soft disabled:opacity-50">Hủy</button><button type="submit" className={primary} disabled={busy || !text.trim()}><Icon name="plus" />{busy ? "Đang đăng…" : "Đăng bài"}</button></div>
            </form>}
          </div>
          {msg && <p role="status" className="mt-4 rounded-2xl bg-butter/60 px-4 py-3 text-sm text-[#8a6a00]">{msg}</p>}
          {error && <p role="alert" className="mt-4 rounded-2xl bg-pink/40 px-4 py-3 text-sm text-danger">{error}</p>}
          <p className="px-1 py-5 text-xs text-ink-soft/65" aria-live="polite">{loading ? "Đang tải bài viết…" : <><span className="font-semibold text-ink-soft">{visiblePosts.length}</span> bài viết{query.trim() ? ` cho “${query.trim()}”` : ""}</>}</p>
          <div className="grid gap-5">
            {visiblePosts.map((post) => {
              const postCategory = categoryOf(post)
              const [title, ...body] = post.content.split("\n")
              return <article key={post.id} className={`${panel} p-5 sm:p-6`}>
                {(post.isHidden || post.moderationStatus === "FLAGGED") && <div className={`mb-4 rounded-xl border px-4 py-3 text-sm ${post.isHidden ? "border-rule bg-snow text-ink-soft" : "border-amber-200 bg-amber-50 text-amber-800"}`}>
                  <p className="font-semibold">{post.isHidden ? post.moderationStatus === "PENDING_REVIEW" ? "Chờ kiểm duyệt · Chỉ bạn nhìn thấy" : "Bài viết đã ẩn · Chỉ bạn nhìn thấy" : "Cảnh báo nội dung"}</p>
                  <p className="mt-1 text-xs leading-5">{post.isHidden ? "Bài viết chưa hiển thị công khai theo quy tắc kiểm duyệt. Bạn có thể xóa bài viết bên dưới." : "Bài viết có dấu hiệu cần kiểm duyệt. Hãy kiểm tra thông tin trước khi liên hệ hoặc chuyển tiền."}</p>
                </div>}
                <div className="flex items-center gap-3"><span className="grid size-10 shrink-0 place-items-center rounded-full bg-sky text-sm font-bold text-brand">{initials(post.authorName)}</span><div className="min-w-0 flex-1"><p className="truncate text-sm font-bold text-navy">{post.authorName}</p><time dateTime={post.createdAtUtc} title="Giờ Việt Nam (UTC+7)" className="mt-0.5 block text-xs text-ink-soft/65">{formatCommunityTime(post.createdAtUtc)}</time></div>{postCategory && <button onClick={() => setCategory(postCategory.id)} className={`rounded-full px-3 py-1 text-[11px] font-semibold ${postCategory.color}`}>{postCategory.label}</button>}</div>
                <h2 className="mt-5 font-display text-lg font-bold leading-snug text-navy">{title}</h2>
                {body.length > 0 && <p className="mt-3 whitespace-pre-line text-sm leading-7 text-ink-soft">{body.join("\n").trim()}</p>}
                <div className="mt-5 flex items-center gap-5 border-t border-rule/40 pt-4 text-xs font-medium text-ink-soft">
                  {!post.isHidden && <button aria-expanded={open === post.id} className="inline-flex items-center gap-2 hover:text-brand" onClick={() => void toggleComments(post.id)}><Icon name="comment" />Bình luận ({post.commentCount})</button>}
                  {post.authorId === user?.id ? <button className="ml-auto rounded-lg px-2 py-1 text-danger hover:bg-pink/40" onClick={() => setDeleting(post)}>Xóa bài viết</button> : user && <button className="ml-auto hover:text-danger" onClick={() => { setRepType("POST"); setRep(post.id) }}>Báo cáo</button>}
                </div>
                {!post.isHidden && open === post.id && <div className="mt-4 space-y-3 border-t border-rule/40 pt-4">
                  {(comments[post.id] ?? []).map((comment) => <p key={comment.id} className="rounded-2xl bg-snow px-4 py-3 text-sm"><b>{comment.userId === user?.id ? user.name : "Thành viên"}</b> · {comment.content}{user && <button className="ml-2 text-xs text-ink-soft hover:text-danger" onClick={() => { setRepType("COMMENT"); setRep(comment.id) }}>Báo cáo</button>}</p>)}
                  {canPost && <form onSubmit={(e) => void send(e, post.id)} className="flex gap-2"><input aria-label="Bình luận" value={reply} onChange={(e) => setReply(e.target.value)} placeholder="Viết bình luận…" className={areaCls} /><Button type="submit" disabled={busy || !reply.trim()}>Gửi</Button></form>}
                </div>}
              </article>
            })}
            {loading && <div role="status" className={`${panel} p-12 text-center text-sm text-ink-soft`}>Đang tải các chia sẻ từ cộng đồng…</div>}
            {!loading && !error && !visiblePosts.length && <div className={`${panel} flex min-h-72 flex-col items-center justify-center px-6 py-12 text-center`}><span className="mb-5 grid size-20 place-items-center rounded-full bg-sky/60 text-brand"><Icon name="search" className="size-10" /></span><h2 className="font-display text-lg font-bold text-navy">{posts.length ? "Không tìm thấy bài viết" : "Chưa có bài viết nào"}</h2><p className="mt-2 text-sm text-ink-soft">{posts.length ? "Thử từ khóa khác hoặc xem tất cả chủ đề." : "Hãy là người đầu tiên chia sẻ trong danh mục này!"}</p><button className={`${primary} mt-6`} onClick={posts.length ? () => { setQuery(""); setCategory("ALL") } : startPost}>{posts.length ? "Xem tất cả bài viết" : "Đăng bài ngay"}</button></div>}
          </div>
        </main>
      </div>
      {deleting && <CommunityDeleteDialog post={deleting} busy={busy} onCancel={() => setDeleting(null)} onConfirm={() => void deletePost()} />}
      {rep !== null && (
        <div className="fixed inset-0 z-50 grid place-items-center bg-navy/40 p-4" role="dialog" aria-modal="true" aria-label="Báo cáo nội dung">
          <div className="w-full max-w-sm rounded-[28px] bg-white p-6">
            <h2 className="font-display text-xl font-bold text-navy">Báo cáo nội dung</h2>
            <div className="mt-4 grid gap-2">{reasons.map((r) => <button key={r} disabled={busy} className="rounded-2xl border-2 border-rule px-4 py-2.5 text-left text-sm font-medium hover:border-brand" onClick={() => void report(r)}>{r}</button>)}</div>
            <div className="mt-4 text-right"><Button variant="ghost" onClick={() => setRep(null)}>Hủy</Button></div>
          </div>
        </div>
      )}
    </div>
  )
}
