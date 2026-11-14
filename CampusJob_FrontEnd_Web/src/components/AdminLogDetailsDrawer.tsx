import { useEffect, useId, useMemo, useRef, useState } from "react"
import { adminApi, type SystemLogDetail } from "../api/admin"
import {
  findEventTypeInfo,
  httpStatusBadgeClass,
  normalizeLogCategory,
  normalizeLogLevel,
  parseLogDetails,
} from "../utils/adminLogHelpers"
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

export default function AdminLogDetailsDrawer({
  id,
  onClose,
  onFilterTrace,
}: {
  id: number
  onClose: () => void
  onFilterTrace?: (traceId: string) => void
}) {
  const headingId = useId()
  const panelRef = useRef<HTMLElement>(null)
  const closeButtonRef = useRef<HTMLButtonElement>(null)
  const closeRef = useRef(onClose)
  closeRef.current = onClose
  const query = useAdminQuery(signal => adminApi.log(id, signal), [id])
  const [copyState, setCopyState] = useState<"idle" | "copying" | "copied" | "error">("idle")
  const [copiedField, setCopiedField] = useState<"event" | "trace" | null>(null)
  const [stackExpanded, setStackExpanded] = useState(false)
  const json = query.data ? formatLogJson(query.data) : ""
  const levelMeta = query.data ? normalizeLogLevel(query.data.level) : null
  const categoryMeta = query.data ? normalizeLogCategory(query.data.category) : null
  const eventMeta = query.data ? findEventTypeInfo(query.data.eventType) : undefined
  const parsedDetails = useMemo(
    () => (query.data ? parseLogDetails(query.data.detailsJson) : null),
    [query.data],
  )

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

  useEffect(() => {
    setStackExpanded(false)
    setCopiedField(null)
  }, [id])

  const copyField = async (field: "event" | "trace", value: string) => {
    try {
      await navigator.clipboard.writeText(value)
      setCopiedField(field)
      setTimeout(() => setCopiedField(current => (current === field ? null : current)), 2000)
    } catch {
      // ignore clipboard errors when blocked by browser permissions
    }
  }

  const hasHttpMetadata = Boolean(
    query.data &&
      (query.data.requestMethod ||
        query.data.requestPath ||
        query.data.statusCode != null ||
        query.data.durationMilliseconds != null),
  )

  return <div className="manager-shell fixed inset-0 z-50 flex justify-end bg-navy/40 backdrop-blur-[2px] sm:pb-6 sm:pr-6 sm:pt-20"
    onMouseDown={event => { if (event.target === event.currentTarget) onClose() }}>
    <section ref={panelRef} role="dialog" aria-modal="true" aria-labelledby={headingId} aria-describedby={headingId + "-intro"}
      className="flex h-full w-full max-w-[540px] flex-col overflow-hidden rounded-l-[28px] border border-slate-200/85 bg-white shadow-2xl motion-safe:animate-[admin-log-drawer-in_180ms_ease-out] sm:rounded-[28px]">
      <header className="shrink-0 border-b border-slate-100 px-6 py-4">
        <div className="flex items-start gap-3">
          <span className="grid size-10 shrink-0 place-items-center rounded-2xl bg-sky text-brand" aria-hidden="true">
            <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round"><path d="M7 3h8l4 4v14H5V3h2ZM14 3v5h5M8 12h8M8 16h6" /></svg>
          </span>
          <div className="min-w-0 flex-1">
            <h2 id={headingId} className="break-words font-display text-lg font-bold text-navy">Chi tiết #LOG-{id}</h2>
            <p className="mt-0.5 text-xs text-ink-soft">{eventMeta ? eventMeta.name : "Sự kiện đã ghi nhận"}</p>
          </div>
          <button ref={closeButtonRef} type="button" aria-label="Đóng chi tiết nhật ký" onClick={onClose}
            className="grid size-8 shrink-0 place-items-center rounded-full text-ink-soft hover:bg-snow hover:text-navy cursor-pointer">
            <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" aria-hidden="true"><path d="m6 6 12 12M18 6 6 18" /></svg>
          </button>
        </div>
        {query.data && levelMeta && categoryMeta && (
          <div className="mt-3 flex flex-wrap items-center gap-1.5">
            <span className={"inline-flex items-center gap-1.5 rounded-full px-2.5 py-0.5 text-[11px] font-semibold " + levelMeta.badgeClass}>
              <span className={"size-1.5 rounded-full " + levelMeta.dotClass} aria-hidden="true" />
              {levelMeta.label}
            </span>
            <span className={"inline-flex items-center rounded-full px-2.5 py-0.5 text-[11px] font-semibold " + categoryMeta.badgeClass}>
              {categoryMeta.label}
            </span>
            {query.data.source && (
              <span className="inline-flex max-w-full items-center truncate rounded-full bg-slate-100 px-2.5 py-0.5 font-mono text-[11px] text-ink-soft" title={query.data.source}>
                {query.data.source}
              </span>
            )}
          </div>
        )}
        <p id={headingId + "-intro"} className="mt-2.5 text-xs leading-4 text-ink-soft">
          {eventMeta ? eventMeta.description : "Thông tin chi tiết của sự kiện được ghi nhận trong hệ thống CampusJob."}
        </p>
      </header>
      <div className="min-h-0 flex-1 space-y-4 overflow-y-auto px-6 py-5" aria-busy={query.loading}>
        <DataState loading={query.loading} error={query.error} retry={query.reload} />
        {query.data && <>
          {hasHttpMetadata && (
            <section className="rounded-2xl border border-slate-200/75 bg-slate-50/75 px-4 py-3" aria-labelledby={headingId + "-http"}>
              <h3 id={headingId + "-http"} className="mb-2 text-[11px] font-bold uppercase tracking-wider text-ink-soft">Ngữ cảnh HTTP Request</h3>
              <div className="flex flex-wrap items-center gap-2 text-xs">
                {query.data.requestMethod && (
                  <span className="rounded-lg bg-navy px-2 py-0.5 font-mono text-[11px] font-bold text-white">
                    {query.data.requestMethod}
                  </span>
                )}
                {query.data.requestPath && (
                  <span className="min-w-0 flex-1 break-all font-mono text-xs font-medium text-navy">
                    {query.data.requestPath}
                  </span>
                )}
                {query.data.statusCode != null && (
                  <span className={"shrink-0 rounded-full px-2.5 py-0.5 font-mono text-[11px] font-bold " + httpStatusBadgeClass(query.data.statusCode)}>
                    HTTP {query.data.statusCode}
                  </span>
                )}
                {query.data.durationMilliseconds != null && (
                  <span
                    className={
                      "shrink-0 rounded-full px-2.5 py-0.5 font-mono text-[11px] font-semibold " +
                      (query.data.durationMilliseconds >= 1000
                        ? "bg-butter text-[#8a6a00]"
                        : "bg-white text-ink-soft border border-slate-200")
                    }
                  >
                    {query.data.durationMilliseconds} ms
                  </span>
                )}
              </div>
            </section>
          )}

          <section className="rounded-2xl bg-snow p-4" aria-labelledby={headingId + "-basic"}>
            <h3 id={headingId + "-basic"} className="mb-3.5 text-xs font-bold uppercase tracking-wider text-ink-soft">Thông tin cơ bản</h3>
            <dl className="grid grid-cols-[110px_minmax(0,1fr)] gap-x-3 gap-y-3 text-xs">
              <dt className="text-ink-soft">Mã sự kiện</dt>
              <dd className="min-w-0 text-right">
                <div className="inline-flex max-w-full items-center gap-1.5">
                  <span className="inline-block max-w-full break-words rounded-full bg-white px-2.5 py-1 font-mono font-semibold text-navy shadow-2xs">
                    {query.data.eventType}
                  </span>
                  <button
                    type="button"
                    title="Sao chép mã sự kiện"
                    aria-label="Sao chép mã sự kiện"
                    onClick={() => void copyField("event", query.data!.eventType)}
                    className="rounded-full p-1 text-ink-soft hover:bg-white hover:text-navy cursor-pointer"
                  >
                    {copiedField === "event" ? "✓" : (
                      <svg viewBox="0 0 20 20" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="1.7"><rect x="7" y="7" width="10" height="10" rx="1.5" /><path d="M13 7V4.5A1.5 1.5 0 0 0 11.5 3h-7A1.5 1.5 0 0 0 3 4.5v7A1.5 1.5 0 0 0 4.5 13H7" /></svg>
                    )}
                  </button>
                </div>
              </dd>
              <dt className="text-ink-soft">Thời gian (ms)</dt>
              <dd className="break-words text-right font-mono text-navy">{dateTimeWithMs(query.data.createdAtUtc)}</dd>
              <dt className="text-ink-soft">Người thực hiện</dt>
              <dd className="break-words text-right font-semibold text-navy">
                {query.data.actorDisplayName || query.data.actorUserId || "Hệ thống"}
                {query.data.actorDisplayName && query.data.actorUserId && (
                  <span className="ml-1.5 font-mono text-[11px] font-normal text-ink-soft">#{query.data.actorUserId}</span>
                )}
              </dd>
              {query.data.traceId && (
                <>
                  <dt className="text-ink-soft">Trace ID</dt>
                  <dd className="min-w-0 text-right">
                    <div className="inline-flex max-w-full flex-wrap items-center justify-end gap-1.5">
                      <span className="max-w-[200px] truncate rounded-lg bg-white px-2 py-0.5 font-mono text-[11px] text-navy border border-slate-200/80" title={query.data.traceId}>
                        {query.data.traceId}
                      </span>
                      <button
                        type="button"
                        title="Sao chép Trace ID"
                        aria-label="Sao chép Trace ID"
                        onClick={() => void copyField("trace", query.data!.traceId!)}
                        className="rounded-full p-1 text-ink-soft hover:bg-white hover:text-navy cursor-pointer"
                      >
                        {copiedField === "trace" ? "✓" : (
                          <svg viewBox="0 0 20 20" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="1.7"><rect x="7" y="7" width="10" height="10" rx="1.5" /><path d="M13 7V4.5A1.5 1.5 0 0 0 11.5 3h-7A1.5 1.5 0 0 0 3 4.5v7A1.5 1.5 0 0 0 4.5 13H7" /></svg>
                        )}
                      </button>
                      {onFilterTrace && (
                        <button
                          type="button"
                          onClick={() => {
                            onFilterTrace(query.data!.traceId!)
                            onClose()
                          }}
                          className="rounded-full bg-sky/75 px-2.5 py-0.5 text-[11px] font-semibold text-brand hover:bg-sky cursor-pointer"
                        >
                          Lọc cùng Trace
                        </button>
                      )}
                    </div>
                  </dd>
                </>
              )}
              {parsedDetails?.ipAddress && (
                <>
                  <dt className="text-ink-soft">Địa chỉ IP</dt>
                  <dd className="break-all text-right font-mono text-navy">{parsedDetails.ipAddress}</dd>
                </>
              )}
              {(parsedDetails?.reason || parsedDetails?.errorCode) && (
                <>
                  <dt className="text-ink-soft">Lý do / Mã lỗi</dt>
                  <dd className="break-words text-right text-navy">
                    {parsedDetails.errorCode && (
                      <span className="mr-1.5 inline-block rounded bg-pink/60 px-1.5 py-0.5 font-mono text-[11px] font-semibold text-[#b4235a]">
                        {parsedDetails.errorCode}
                      </span>
                    )}
                    {parsedDetails.reason || ""}
                  </dd>
                </>
              )}
              <dt className="text-ink-soft">Nội dung</dt>
              <dd className="whitespace-pre-wrap break-words text-right text-navy">{query.data.message === "Bài viết khớp quy tắc kiểm duyệt tự động." ? "Bài viết bị gắn cờ." : (query.data.message || "—")}</dd>
            </dl>
          </section>

          {parsedDetails && parsedDetails.diffRows.length > 0 && (
            <section className="rounded-2xl border border-slate-200/80 bg-white p-4" aria-labelledby={headingId + "-diff"}>
              <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
                <h3 id={headingId + "-diff"} className="text-xs font-bold uppercase tracking-wider text-ink-soft">
                  Thay đổi dữ liệu (Before → After)
                </h3>
                <div className="flex flex-wrap items-center gap-1.5 text-[11px]">
                  {parsedDetails.entity && (
                    <span className="rounded-full bg-lilac/70 px-2 py-0.5 font-mono font-semibold text-[#5b34c9]">
                      {parsedDetails.entity}{parsedDetails.targetId ? ` #${parsedDetails.targetId}` : ""}
                    </span>
                  )}
                  {parsedDetails.operation && (
                    <span className="rounded-full bg-slate-100 px-2 py-0.5 font-mono font-medium text-ink-soft">
                      {parsedDetails.operation}
                    </span>
                  )}
                </div>
              </div>
              <div className="overflow-x-auto rounded-xl border border-slate-100">
                <table className="w-full border-collapse text-left text-xs">
                  <thead>
                    <tr className="border-b border-slate-100 bg-slate-50/80 text-[10px] font-bold uppercase tracking-wider text-ink-soft">
                      <th className="px-2.5 py-2">Trường</th>
                      <th className="px-2.5 py-2">Trước</th>
                      <th className="px-2.5 py-2">Sau</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100 font-mono text-[11px]">
                    {parsedDetails.diffRows.map(row => (
                      <tr key={row.field} className={row.changed ? "bg-amber-50/45" : ""}>
                        <td className="px-2.5 py-1.5 font-semibold text-navy align-top break-words">{row.field}</td>
                        <td className={"px-2.5 py-1.5 align-top break-all " + (row.changed ? "text-[#b4235a] line-through decoration-[#b4235a]/45" : "text-ink-soft")}>
                          {row.before}
                        </td>
                        <td className={"px-2.5 py-1.5 align-top break-all " + (row.changed ? "font-semibold text-[#12793a]" : "text-ink-soft")}>
                          {row.after}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </section>
          )}

          {parsedDetails?.exception && (
            <section className="rounded-2xl border border-pink/70 bg-rose-50/45 p-4" aria-labelledby={headingId + "-exception"}>
              <div className="flex flex-wrap items-center justify-between gap-2">
                <h3 id={headingId + "-exception"} className="text-xs font-bold uppercase tracking-wider text-[#b4235a]">
                  Ngoại lệ hệ thống (Exception)
                </h3>
                {parsedDetails.exception.stackTrace && (
                  <button
                    type="button"
                    onClick={() => setStackExpanded(v => !v)}
                    className="rounded-full bg-white px-2.5 py-0.5 text-[11px] font-semibold text-[#b4235a] border border-pink/60 hover:bg-pink/20 cursor-pointer"
                  >
                    {stackExpanded ? "Thu gọn Stack Trace" : "Xem Stack Trace"}
                  </button>
                )}
              </div>
              <p className="mt-2 break-all font-mono text-xs font-semibold text-[#881337]">
                {parsedDetails.exception.type}
              </p>
              {parsedDetails.exception.innerType && (
                <p className="mt-1 break-all font-mono text-[11px] text-[#9f1239]">
                  Inner: {parsedDetails.exception.innerType}
                </p>
              )}
              {(parsedDetails.exception.databaseErrorCode != null || parsedDetails.exception.providerErrorNumber != null) && (
                <p className="mt-1 font-mono text-[11px] text-[#9f1239]">
                  DB Error: {String(parsedDetails.exception.databaseErrorCode ?? "—")} · Provider: {String(parsedDetails.exception.providerErrorNumber ?? "—")}
                </p>
              )}
              {parsedDetails.exception.stackTrace && stackExpanded && (
                <pre className="mt-3 max-h-52 overflow-auto rounded-xl bg-navy p-3 font-mono text-[11px] leading-4 text-rose-100 whitespace-pre-wrap break-all">
                  <code>{parsedDetails.exception.stackTrace}</code>
                </pre>
              )}
            </section>
          )}

          <section aria-labelledby={headingId + "-json"}>
            <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
              <h3 id={headingId + "-json"} className="text-xs font-bold uppercase tracking-wider text-ink-soft">Dữ liệu chi tiết (Payload / JSON)</h3>
              <button type="button" aria-label="Sao chép dữ liệu JSON" disabled={copyState === "copying"} onClick={() => void copy()}
                className="inline-flex items-center gap-1.5 rounded-full px-3 py-1 text-xs font-semibold text-brand hover:bg-sky/50 disabled:opacity-60 cursor-pointer">
                <svg viewBox="0 0 24 24" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><rect x="8" y="8" width="12" height="13" rx="2" /><path d="M16 8V3H3v13h5" /></svg>
                {copyState === "copied" ? "Đã sao chép" : copyState === "copying" ? "Đang sao chép…" : "Sao chép JSON"}
              </button>
            </div>
            <pre tabIndex={0} aria-label="Nội dung JSON của nhật ký" className="max-h-64 overflow-auto rounded-2xl bg-navy p-4 font-mono text-xs leading-5 text-slate-200"><code>{json}</code></pre>
            <p className={"mt-2 text-xs " + (copyState === "error" ? "text-danger" : "text-ink-soft")} role={copyState === "error" ? "alert" : "status"}>
              {copyState === "copied" ? "Đã sao chép JSON vào bộ nhớ tạm." : copyState === "error" ? "Không thể tự sao chép. Bạn có thể chọn nội dung JSON để sao chép thủ công." : ""}
            </p>
          </section>
        </>}
      </div>
      <footer className="flex shrink-0 justify-end border-t border-slate-100 px-6 py-4">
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
