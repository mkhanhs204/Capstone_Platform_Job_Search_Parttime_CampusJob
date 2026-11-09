import { useEffect, useRef, useState } from "react"
import CommunityTopicMenu from "./CommunityTopicMenu"
import RichTextEditor from "./RichTextEditor"

interface CommunityCreateDialogProps {
  busy: boolean
  onCancel: () => void
  onSubmit: (content: string, type: number) => Promise<void>
}

export default function CommunityCreateDialog({ busy, onCancel, onSubmit }: CommunityCreateDialogProps) {
  const [content, setContent] = useState("")
  const [postType, setPostType] = useState<number>(1) // Default TIP (Mẹo hữu ích)
  const [error, setError] = useState("")
  const root = useRef<HTMLDivElement>(null)

  useEffect(() => {
    const overflow = document.body.style.overflow
    document.body.style.overflow = "hidden"
    return () => {
      document.body.style.overflow = overflow
    }
  }, [])

  const handleSubmit = async (finalContent?: string) => {
    const raw = typeof finalContent === "string" ? finalContent : content
    const trimmed = raw.trim()
    if (!trimmed) {
      setError("Vui lòng nhập nội dung bài viết.")
      return
    }
    setError("")
    try {
      await onSubmit(trimmed, postType)
    } catch (err: unknown) {
      if (err instanceof Error) {
        setError(err.message)
      } else {
        setError("Không thể đăng bài viết. Vui lòng thử lại sau.")
      }
    }
  }

  return (
    <div
      ref={root}
      className="fixed inset-0 z-50 grid place-items-center overflow-y-auto bg-[#101c41]/50 p-4 backdrop-blur-[6px]"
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
        aria-labelledby="create-post-title"
        className="relative my-auto w-full max-w-2xl rounded-2xl border border-white/90 bg-white shadow-2xl overflow-hidden animate-in fade-in zoom-in-95 duration-200"
      >
        {/* Header */}
        <div className="relative flex items-center justify-between border-b border-slate-100 bg-gradient-to-r from-blue-50/70 to-indigo-50/40 px-6 py-5 sm:px-7">
          <div className="flex items-center gap-3">
            <span className="grid size-10 place-items-center rounded-xl bg-blue-100 text-[#2563EB] shadow-2xs">
              <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
                <path d="M12 5v14M5 12h14" />
              </svg>
            </span>
            <div>
              <h2 id="create-post-title" className="font-display text-lg font-bold text-slate-900">
                Tạo bài viết chia sẻ mới
              </h2>
              <p className="text-xs text-slate-500">
                Chia sẻ kinh nghiệm hoặc cảnh báo thực tế tới cộng đồng sinh viên
              </p>
            </div>
          </div>

          <button
            type="button"
            aria-label="Đóng tạo bài viết"
            disabled={busy}
            onClick={onCancel}
            className="grid size-8 place-items-center rounded-full text-slate-400 transition-colors hover:bg-slate-100 hover:text-slate-700 disabled:opacity-40 cursor-pointer"
          >
            <svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round">
              <path d="m5 5 10 10M5 15 15 5" />
            </svg>
          </button>
        </div>

        {/* Body */}
        <div className="p-6 sm:p-7 space-y-4">
          <div className="flex items-center justify-between gap-3 rounded-xl bg-slate-50 px-4 py-2.5 border border-slate-200/80">
            <div className="flex items-center gap-2 text-xs font-semibold text-slate-800">
              <span className="size-2 rounded-full bg-[#2563EB]" />
              <span>Chủ đề bài viết</span>
            </div>
            <CommunityTopicMenu value={postType} onChange={setPostType} disabled={busy} />
          </div>

          {error && (
            <p role="alert" className="rounded-xl bg-rose-50 border border-rose-200 px-4 py-2.5 text-xs text-rose-700 font-medium">
              {error}
            </p>
          )}

          <div>
            <RichTextEditor
              value={content}
              onChange={setContent}
              placeholder="Hãy nhập suy nghĩ, kinh nghiệm hoặc cảnh báo của bạn…"
              disabled={busy}
              busy={busy}
              onCancel={onCancel}
              onSubmit={handleSubmit}
              submitLabel="Đăng bài"
            />
          </div>
        </div>
      </section>
    </div>
  )
}
