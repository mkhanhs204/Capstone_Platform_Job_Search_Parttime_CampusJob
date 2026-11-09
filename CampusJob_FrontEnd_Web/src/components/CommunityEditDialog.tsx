import { useEffect, useRef, useState } from "react"
import CommunityTopicMenu from "./CommunityTopicMenu"
import RichTextEditor from "./RichTextEditor"

function PencilIcon({ className = "size-5" }: { className?: string }) {
  return (
    <svg viewBox="0 0 24 24" className={className} fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      <path d="M17 3a2.85 2.83 0 1 1 4 4L7.5 20.5 2 22l1.5-5.5Z" />
      <path d="m15 5 4 4" />
    </svg>
  )
}

interface CommunityEditDialogProps {
  post: {
    id: number
    content: string
    type: string | number
  }
  busy: boolean
  onCancel: () => void
  onSave: (id: number, content: string, type: number) => Promise<void>
}

const parseInitialType = (type: string | number): number => {
  if (typeof type === "number" && type >= 0 && type <= 2) return type
  const upper = String(type).toUpperCase()
  if (upper === "EXPERIENCE") return 0
  if (upper === "WARNING") return 2
  return 1 // Default TIP
}

export default function CommunityEditDialog({ post, busy, onCancel, onSave }: CommunityEditDialogProps) {
  const [content, setContent] = useState(post.content)
  const [postType, setPostType] = useState(() => parseInitialType(post.type))
  const [error, setError] = useState("")
  const root = useRef<HTMLDivElement>(null)

  useEffect(() => {
    const overflow = document.body.style.overflow
    document.body.style.overflow = "hidden"
    return () => {
      document.body.style.overflow = overflow
    }
  }, [])

  const handleSave = async (finalContent?: string) => {
    const raw = typeof finalContent === "string" ? finalContent : content
    const trimmed = raw.trim()
    if (!trimmed) {
      setError("Vui lòng nhập nội dung bài viết.")
      return
    }
    setError("")
    try {
      await onSave(post.id, trimmed, postType)
    } catch (err: unknown) {
      if (err instanceof Error) {
        setError(err.message)
      } else {
        setError("Không thể cập nhật bài viết. Vui lòng thử lại sau.")
      }
    }
  }

  return (
    <div
      ref={root}
      className="fixed inset-0 z-50 grid place-items-center overflow-y-auto bg-[#101c41]/45 p-4 backdrop-blur-[6px]"
      onClick={(event) => {
        if (event.target === event.currentTarget && !busy) onCancel()
      }}
      onKeyDown={(event) => {
        if (event.key === "Escape" && !busy) {
          event.preventDefault()
          onCancel()
        }
      }}
    >
      <section
        role="dialog"
        aria-modal="true"
        aria-busy={busy}
        aria-labelledby="edit-post-title"
        className="relative my-auto w-full max-w-2xl rounded-[28px] border border-white/90 bg-white shadow-[0_28px_90px_-18px_rgba(9,20,53,0.35)]"
      >
        <div aria-hidden="true" className="pointer-events-none absolute inset-x-0 top-0 h-32 rounded-t-[28px] bg-gradient-to-b from-sky/60 to-transparent" />
        
        {/* Header */}
        <div className="relative flex items-center justify-between border-b border-rule/50 px-6 py-5 sm:px-7">
          <div className="flex items-center gap-3">
            <span className="grid size-11 place-items-center rounded-2xl bg-sky text-brand shadow-xs">
              <PencilIcon />
            </span>
            <div>
              <h2 id="edit-post-title" className="font-display text-lg font-bold text-navy">
                Chỉnh sửa bài viết
              </h2>
              <p className="text-xs text-ink-soft/75">
                Cập nhật nội dung hoặc chủ đề bài chia sẻ cộng đồng của bạn
              </p>
            </div>
          </div>

          <button
            type="button"
            aria-label="Đóng chỉnh sửa bài viết"
            disabled={busy}
            onClick={onCancel}
            className="grid size-8 place-items-center rounded-full text-ink-soft/65 transition-colors hover:bg-slate-100 hover:text-navy disabled:opacity-40 cursor-pointer"
          >
            <svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" aria-hidden="true">
              <path d="m5 5 10 10M5 15 15 5" />
            </svg>
          </button>
        </div>

        {/* Body */}
        <div className="relative p-6 sm:p-7 space-y-4">
          <div className="flex items-center justify-between gap-3 rounded-2xl bg-slate-50/80 px-4 py-2.5 border border-rule/60">
            <div className="flex items-center gap-2 text-xs font-semibold text-navy">
              <span className="size-2 rounded-full bg-brand" />
              <span>Chủ đề bài viết</span>
            </div>
            <CommunityTopicMenu value={postType} onChange={setPostType} disabled={busy} />
          </div>

          {error && (
            <p role="alert" className="rounded-2xl bg-pink/40 px-4 py-2.5 text-xs text-danger font-medium">
              {error}
            </p>
          )}

          <div>
            <RichTextEditor
              value={content}
              onChange={setContent}
              placeholder="Nhập nội dung chia sẻ cập nhật…"
              disabled={busy}
              busy={busy}
              onCancel={onCancel}
              onSubmit={handleSave}
              submitLabel="Lưu thay đổi"
            />
          </div>
        </div>
      </section>
    </div>
  )
}
