import { useEffect, useId, useRef, useState } from "react"
import { adminApi, type SystemLogDetail } from "../api/admin"
import { DataState, dateTime, useAdminQuery } from "./adminData"
import { Button } from "./ui"

function dateTimeWithMs(value?: string | null) {
  if (!value) return "—"
  const date = new Date(/(?:Z|[+-][0-9]{2}:[0-9]{2})$/i.test(value) ? value : value + "Z")
  if (Number.isNaN(date.getTime())) return dateTime(value)
  const base = date.toLocaleString("vi-VN", { timeZone: "Asia/Ho_Chi_Minh" })
  const ms = String(date.getUTCMilliseconds()).padStart(3, "0")
  return `${base}.${ms}`
}

export default function AdminLogDetailsDrawer({ id, onClose }: { id: number; onClose: () => void }) {
  const headingId = useId()
  const panelRef = useRef<HTMLElement>(null)
  const closeButtonRef = useRef<HTMLButtonElement>(null)
  const closeRef = useRef(onClose)
  closeRef.current = onClose
  const query = useAdminQuery(signal => adminApi.log(id, signal), [id])
  const [copyState, setCopyState] = useState<"idle" | "copying" | "copied" | "error">("idle")
  const [copiedEvent, setCopiedEvent] = useState(false)
  const json = query.data ? formatLogJson(query.data) : ""

  useEffect(() => {
    const previousFocus = document.activeElement instanceof HTMLElement ? document.activeElement : null
    const previousOverflow = document.body.style.overflow
    document.body.style.overflow = "hidden"
    closeButtonRef.current?.focus()
    const keydown = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        event.preventDefault()
        closeRef.current()
      }
      if (event.key !== "Tab" || !panelRef.current) return
      const controls = Array.from(panelRef.current.querySelectorAll<HTMLElement>(
        'button:not([disabled]), a[href], input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])',
      )).filter(element => element.getClientRects().length > 0)
      const first = controls[0]
      const last = controls[controls.length - 1]
      if (!first || !last) return
      const outside = !panelRef.current.contains(document.activeElement)
      if (event.shiftKey && (document.activeElement === first || outside)) {
        event.preventDefault()
        last.focus()
      } else if (!event.shiftKey && (document.activeElement === last || outside)) {
        event.preventDefault()
        first.focus()
      }
    }
    document.addEventListener("keydown", keydown)
    return () => {
      document.removeEventListener("keydown", keydown)
      document.body.style.overflow = previousOverflow
      const trigger = previousFocus?.isConnected ? previousFocus
        : document.querySelector<HTMLElement>(`[data-log-detail-id="${id}"]`)
      trigger?.focus()
    }
  }, [id])

  useEffect(() => {
    if (copyState !== "copied") return
    const timer = setTimeout(() => setCopyState("idle"), 2500)
    return () => clearTimeout(timer)
  }, [copyState])

  const copy = async () => {
    if (!json || copyState === "copying") return
    setCopyState("copying")
    try {
      await navigator.clipboard.writeText(json)
      setCopyState("copied")
    } catch { setCopyState("error") }
  }

  const copyEventCode = async (code: string) => {
    try {
      await navigator.clipboard.writeText(code)
      setCopiedEvent(true)
      setTimeout(() => setCopiedEvent(false), 2000)
    } catch {
      // ignore
    }
  }

  return <div className="theme-pro fixed inset-0 z-50 flex justify-end bg-black/40 backdrop-blur-[2px] sm:pb-6 sm:pr-6 sm:pt-20"
    onMouseDown={event => { if (event.target === event.currentTarget) onClose() }}>
    <section ref={panelRef} role="dialog" aria-modal="true" aria-labelledby={headingId} aria-describedby={headingId + "-intro"}
      className="flex h-full w-full max-w-[440px] flex-col overflow-hidden rounded-l-2xl border border-[#E2E8F0] bg-white shadow-2xl motion-safe:animate-[admin-log-drawer-in_180ms_ease-out] sm:rounded-2xl">
      <header className="shrink-0 border-b border-[#E2E8F0] px-6 py-4">
        <div className="flex items-start gap-3">
          <span className="grid size-10 shrink-0 place-items-center rounded-xl bg-[#EFF6FF] text-[#2563EB]" aria-hidden="true">
            <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round"><path d="M7 3h8l4 4v14H5V3h2ZM14 3v5h5M8 12h8M8 16h6" /></svg>
          </span>
          <div className="min-w-0 flex-1">
            <h2 id={headingId} className="break-words font-display text-lg font-bold text-[#111827]">Chi tiết #LOG-{id}</h2>
            <p className="mt-0.5 text-xs text-[#64748B]">Sự kiện đã ghi nhận</p>
          </div>
          <button ref={closeButtonRef} type="button" aria-label="Đóng chi tiết nhật ký" onClick={onClose}
            className="grid size-8 shrink-0 place-items-center rounded-lg text-[#64748B] hover:bg-[#F1F5F9] hover:text-[#111827]">
            <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" aria-hidden="true"><path d="m6 6 12 12M18 6 6 18" /></svg>
          </button>
        </div>
        <p id={headingId + "-intro"} className="mt-2.5 text-xs leading-4 text-[#64748B]">Thông tin chi tiết của sự kiện được ghi nhận trong hệ thống CampusJob.</p>
      </header>
      <div className="min-h-0 flex-1 space-y-5 overflow-y-auto px-6 py-5" aria-busy={query.loading}>
        <DataState loading={query.loading} error={query.error} retry={query.reload} />
        {query.data && <>
          <section className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4" aria-labelledby={headingId + "-basic"}>
            <h3 id={headingId + "-basic"} className="mb-3.5 text-xs font-semibold uppercase tracking-wide text-[#64748B]">Thông tin cơ bản</h3>
            <dl className="grid grid-cols-[105px_minmax(0,1fr)] gap-x-3 gap-y-3 text-xs">
              <dt className="text-[#64748B]">Mã sự kiện</dt>
              <dd className="min-w-0 text-right">
                <div className="inline-flex items-center gap-1.5">
                  <span className="inline-block max-w-full break-words rounded-md bg-[#F1F5F9] px-2 py-1 font-mono font-semibold text-[#334155]">
                    {query.data.eventType}
                  </span>
                  <button
                    type="button"
                    title="Sao chép mã sự kiện"
                    onClick={() => void copyEventCode(query.data!.eventType)}
                    className="rounded p-1 text-[#64748B] hover:bg-[#E2E8F0] hover:text-[#111827] cursor-pointer"
                  >
                    {copiedEvent ? "✓" : (
                      <svg viewBox="0 0 20 20" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="1.7"><rect x="7" y="7" width="10" height="10" rx="1.5" /><path d="M13 7V4.5A1.5 1.5 0 0 0 11.5 3h-7A1.5 1.5 0 0 0 3 4.5v7A1.5 1.5 0 0 0 4.5 13H7" /></svg>
                    )}
                  </button>
                </div>
              </dd>
              <dt className="text-[#64748B]">Thời gian (ms)</dt>
              <dd className="break-words text-right font-mono text-[#111827]">{dateTimeWithMs(query.data.createdAtUtc)}</dd>
              <dt className="text-[#64748B]">Người thực hiện</dt>
              <dd className="break-words text-right font-semibold text-[#111827]">{query.data.actorDisplayName || query.data.actorUserId || "Hệ thống"}</dd>
              <dt className="text-[#64748B]">Nội dung</dt>
              <dd className="whitespace-pre-wrap break-words text-right text-[#111827]">{query.data.message === "Bài viết khớp quy tắc kiểm duyệt tự động." ? "Bài viết bị gắn cờ." : (query.data.message || "—")}</dd>
            </dl>
          </section>
          <section aria-labelledby={headingId + "-json"}>
            <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
              <h3 id={headingId + "-json"} className="text-xs font-semibold uppercase tracking-wide text-[#64748B]">Dữ liệu chi tiết (Payload / JSON)</h3>
              <button type="button" aria-label="Sao chép dữ liệu JSON" disabled={copyState === "copying"} onClick={() => void copy()}
                className="inline-flex items-center gap-1.5 rounded-lg px-2.5 py-1 text-xs font-semibold text-[#2563EB] hover:bg-[#EFF6FF] disabled:opacity-60 cursor-pointer">
                <svg viewBox="0 0 24 24" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><rect x="8" y="8" width="12" height="13" rx="2" /><path d="M16 8V3H3v13h5" /></svg>
                {copyState === "copied" ? "Đã sao chép" : copyState === "copying" ? "Đang sao chép…" : "Sao chép JSON"}
              </button>
            </div>
            <pre tabIndex={0} aria-label="Nội dung JSON của nhật ký" className="max-h-64 overflow-auto rounded-xl bg-[#0F172A] p-4 font-mono text-xs leading-5 text-[#E2E8F0]"><code>{json}</code></pre>
            <p className={"mt-2 text-xs " + (copyState === "error" ? "text-[#B91C1C]" : "text-[#64748B]")} role={copyState === "error" ? "alert" : "status"}>
              {copyState === "copied" ? "Đã sao chép JSON vào bộ nhớ tạm." : copyState === "error" ? "Không thể tự sao chép. Bạn có thể chọn nội dung JSON để sao chép thủ công." : ""}
            </p>
          </section>
        </>}
      </div>
      <footer className="flex shrink-0 justify-end border-t border-[#E2E8F0] px-6 py-4">
        <Button type="button" onClick={onClose}>Đóng</Button>
      </footer>
    </section>
  </div>
}

function formatLogJson(log: SystemLogDetail): string {
  let details: unknown = log.detailsJson
  if (log.detailsJson) {
    try { details = JSON.parse(log.detailsJson) }
    catch { /* Keep unstructured details as a string in the JSON record. */ }
  }
  return JSON.stringify({ ...log, detailsJson: details }, null, 2)
}
