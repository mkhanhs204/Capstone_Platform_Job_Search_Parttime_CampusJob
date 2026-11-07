import { useEffect, useRef } from "react"
import { avatarTone, initials } from "./seeker"
import { formatCommunityTime } from "../pages/communityPresentation"

function TrashIcon({ className = "size-6" }: { className?: string }) {
  return <svg viewBox="0 0 24 24" className={className} fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M3 6h18M9 6V4h6v2M5 6l1 14h12l1-14M10 10v6M14 10v6" /></svg>
}

function cleanPreviewText(content: string) {
  if (!content) return ""
  if (content.includes("<") && content.includes(">")) {
    try {
      const doc = new DOMParser().parseFromString(content, "text/html")
      return doc.body.textContent?.trim() || ""
    } catch {
      return content.replace(/<[^>]+>/g, " ").trim()
    }
  }
  return content
}

export default function CommunityDeleteDialog({ post, busy, onCancel, onConfirm }: {
  post: { authorName: string; content: string; createdAtUtc: string }
  busy: boolean
  onCancel: () => void
  onConfirm: () => void
}) {
  const cancel = useRef<HTMLButtonElement>(null)
  useEffect(() => {
    const previous = document.activeElement as HTMLElement | null
    const overflow = document.body.style.overflow
    document.body.style.overflow = "hidden"
    cancel.current?.focus({ preventScroll: true })
    return () => {
      document.body.style.overflow = overflow
      if (previous?.isConnected) previous.focus({ preventScroll: true })
    }
  }, [])

  return (
    <div className="theme-pro fixed inset-0 z-50 grid place-items-center overflow-y-auto bg-black/40 p-4 backdrop-blur-[3px]" onClick={(event) => {
      if (event.target === event.currentTarget && !busy) onCancel()
    }} onKeyDown={(event) => {
      if (event.key === "Escape" && !busy) { event.preventDefault(); onCancel() }
      if (event.key === "Tab") {
        const buttons = event.currentTarget.querySelectorAll<HTMLButtonElement>("button:not(:disabled)")
        const first = buttons[0], last = buttons[buttons.length - 1]
        if (event.shiftKey && document.activeElement === first) { event.preventDefault(); last?.focus() }
        else if (!event.shiftKey && document.activeElement === last) { event.preventDefault(); first?.focus() }
      }
    }}>
      <section role="alertdialog" aria-modal="true" aria-busy={busy} aria-labelledby="delete-post-title" aria-describedby="delete-post-description delete-post-warning" className="relative my-auto w-full max-w-[460px] overflow-hidden rounded-2xl border border-rule bg-white shadow-xl">
        <button type="button" aria-label="Đóng xác nhận xóa bài" disabled={busy} onClick={onCancel} className="absolute right-4 top-4 z-10 grid size-8 place-items-center rounded-lg text-ink-soft transition-colors hover:bg-mist/70 hover:text-navy focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand/40 disabled:opacity-40"><svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" aria-hidden="true"><path d="m5 5 10 10M5 15 15 5" /></svg></button>
        <div className="relative px-6 pb-5 pt-6">
          <span className="grid size-11 place-items-center rounded-xl border border-danger/20 bg-pink text-danger"><TrashIcon className="size-5" /></span>
          <h2 id="delete-post-title" className="mt-4 font-display text-[19px] font-bold tracking-tight text-navy">Xóa bài viết này?</h2>
          <p id="delete-post-description" className="mt-1.5 text-sm leading-6 text-ink-soft">Bạn có chắc muốn xóa chia sẻ này khỏi cộng đồng?</p>

          <div className="mt-4 rounded-xl border border-rule bg-snow p-3.5">
            <div className="flex items-center gap-2.5"><span className={`grid size-8 shrink-0 place-items-center rounded-full text-xs font-bold ${avatarTone(post.authorName)}`}>{initials(post.authorName)}</span><div className="min-w-0"><p className="truncate text-xs font-semibold text-navy">{post.authorName}</p><p className="mt-0.5 text-[11px] text-ink-soft/75">{formatCommunityTime(post.createdAtUtc)}</p></div></div>
            <p className="mt-2.5 line-clamp-3 whitespace-pre-line break-words text-[13px] leading-5 text-ink-soft">{cleanPreviewText(post.content)}</p>
          </div>

          <div id="delete-post-warning" className="mt-3.5 flex items-start gap-2.5 rounded-xl border border-danger/20 bg-pink/60 px-3.5 py-2.5 text-[12px] leading-5 text-danger"><svg viewBox="0 0 24 24" className="mt-0.5 size-4 shrink-0" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M12 3 2 21h20L12 3ZM12 9v5M12 17h.01" /></svg><p>Bình luận và lượt thích cũng sẽ bị xóa.<br /><span className="font-semibold">Thao tác này không thể hoàn tác.</span></p></div>
        </div>
        <div className="flex gap-2.5 border-t border-rule bg-snow px-6 py-3.5">
          <button ref={cancel} type="button" disabled={busy} onClick={onCancel} className="flex-1 rounded-lg border border-rule bg-white px-4 py-2.5 text-sm font-medium text-ink-soft transition-colors hover:bg-mist/50 hover:text-navy focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand/30 disabled:opacity-50">Giữ bài viết</button>
          <button type="button" disabled={busy} onClick={onConfirm} className="inline-flex flex-1 items-center justify-center gap-2 rounded-lg bg-danger px-4 py-2.5 text-sm font-medium text-white transition-colors hover:bg-[#a83625] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-danger/40 disabled:cursor-wait disabled:opacity-60">{busy ? <span aria-hidden="true" className="size-4 animate-spin rounded-full border-2 border-white/40 border-t-white motion-reduce:animate-none" /> : <TrashIcon className="size-4" />}{busy ? "Đang xóa…" : "Xóa bài viết"}</button>
        </div>
      </section>
    </div>
  )
}
