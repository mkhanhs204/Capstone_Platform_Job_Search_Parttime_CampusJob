import { useEffect, useRef } from "react"
import { initials } from "./seeker"
import { formatCommunityTime } from "../pages/communityPresentation"

function TrashIcon({ className = "size-6" }: { className?: string }) {
  return <svg viewBox="0 0 24 24" className={className} fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M3 6h18M9 6V4h6v2M5 6l1 14h12l1-14M10 10v6M14 10v6" /></svg>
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
    <div className="fixed inset-0 z-50 grid place-items-center overflow-y-auto bg-[#101c41]/40 p-4 backdrop-blur-[6px]" onClick={(event) => {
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
      <section role="alertdialog" aria-modal="true" aria-busy={busy} aria-labelledby="delete-post-title" aria-describedby="delete-post-description delete-post-warning" className="relative my-auto w-full max-w-[480px] overflow-hidden rounded-[28px] border border-white/90 bg-white shadow-[0_28px_90px_-18px_rgba(9,20,53,0.4)]">
        <div aria-hidden="true" className="pointer-events-none absolute inset-x-0 top-0 h-36 bg-gradient-to-b from-rose-50/80 to-transparent" />
        <button type="button" aria-label="Đóng xác nhận xóa bài" disabled={busy} onClick={onCancel} className="absolute right-4 top-4 z-10 grid size-8 place-items-center rounded-full text-ink-soft/65 transition-colors hover:bg-white hover:text-navy focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand/40 disabled:opacity-40"><svg viewBox="0 0 20 20" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" aria-hidden="true"><path d="m5 5 10 10M5 15 15 5" /></svg></button>
        <div className="relative px-6 pb-6 pt-7 sm:px-7">
          <span className="grid size-14 place-items-center rounded-[18px] border border-rose-100 bg-white text-rose-500 shadow-[0_5px_16px_-7px_rgba(244,63,94,.35)] ring-4 ring-rose-50"><TrashIcon /></span>
          <h2 id="delete-post-title" className="mt-5 font-display text-[22px] font-bold tracking-tight text-navy">Xóa bài viết này?</h2>
          <p id="delete-post-description" className="mt-2 text-sm leading-6 text-ink-soft">Bạn có chắc muốn xóa chia sẻ này khỏi cộng đồng?</p>

          <div className="mt-5 rounded-2xl border border-rule/55 bg-[#f9faff] p-4">
            <div className="flex items-center gap-2.5"><span className="grid size-9 shrink-0 place-items-center rounded-full bg-gradient-to-br from-[#6687ff] to-[#9256ff] text-xs font-bold text-white">{initials(post.authorName)}</span><div className="min-w-0"><p className="truncate text-xs font-semibold text-navy">{post.authorName}</p><p className="mt-0.5 text-[11px] text-ink-soft/65">{formatCommunityTime(post.createdAtUtc)}</p></div></div>
            <p className="mt-3 line-clamp-3 whitespace-pre-line break-words text-[13px] leading-6 text-ink-soft">{post.content}</p>
          </div>

          <div id="delete-post-warning" className="mt-4 flex items-start gap-2.5 rounded-xl border border-rose-100/70 bg-rose-50/70 px-3 py-3 text-[12px] leading-5 text-[#ad3c4e]"><svg viewBox="0 0 24 24" className="mt-0.5 size-4 shrink-0" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M12 3 2 21h20L12 3ZM12 9v5M12 17h.01" /></svg><p>Bình luận và lượt thích cũng sẽ bị xóa.<br /><span className="font-semibold">Thao tác này không thể hoàn tác.</span></p></div>
        </div>
        <div className="flex gap-3 border-t border-rule/40 bg-[#fafbfe] px-6 py-4 sm:px-7">
          <button ref={cancel} type="button" disabled={busy} onClick={onCancel} className="flex-1 rounded-2xl border border-rule bg-white px-4 py-3 text-sm font-semibold text-ink-soft transition-colors hover:border-brand/30 hover:text-brand focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand/30 focus-visible:ring-offset-2 disabled:opacity-50">Giữ bài viết</button>
          <button type="button" disabled={busy} onClick={onConfirm} className="inline-flex flex-1 items-center justify-center gap-2 rounded-2xl bg-gradient-to-r from-[#ed4b5e] to-[#df3545] px-4 py-3 text-sm font-semibold text-white shadow-[0_6px_16px_-5px_rgba(225,53,69,0.5)] transition-all hover:brightness-95 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-rose-400 focus-visible:ring-offset-2 disabled:cursor-wait disabled:opacity-60">{busy ? <span aria-hidden="true" className="size-4 animate-spin rounded-full border-2 border-white/40 border-t-white motion-reduce:animate-none" /> : <TrashIcon className="size-4" />}{busy ? "Đang xóa…" : "Xóa bài viết"}</button>
        </div>
      </section>
    </div>
  )
}
