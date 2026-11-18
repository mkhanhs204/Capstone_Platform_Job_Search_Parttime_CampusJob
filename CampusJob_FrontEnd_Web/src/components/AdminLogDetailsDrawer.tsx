import { useEffect, useId, useMemo, useRef, useState, type ReactNode } from "react"
import { adminApi, type SystemLogDetail } from "../api/admin"
import {
  findEventTypeInfo,
  httpStatusBadgeClass,
  normalizeLogCategory,
  normalizeLogLevel,
  parseLogDetails,
  type CanonicalLogLevel,
} from "../utils/adminLogHelpers"
import { DataState, dateTime, useAdminQuery } from "./adminData"
import { useBodyScrollLock } from "../utils/useBodyScrollLock"

function splitDateTimeWithMs(value?: string | null): { time: string; ms: string; day: string } | null {
  if (!value) return null
  const date = new Date(/(?:Z|[+-][0-9]{2}:[0-9]{2})$/i.test(value) ? value : value + "Z")
  if (Number.isNaN(date.getTime())) return null
  const time = date.toLocaleTimeString("vi-VN", {
    timeZone: "Asia/Ho_Chi_Minh",
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
    hour12: false,
  })
  const day = date.toLocaleDateString("vi-VN", {
    timeZone: "Asia/Ho_Chi_Minh",
    day: "2-digit",
    month: "2-digit",
    year: "numeric",
  })
  const ms = String(date.getUTCMilliseconds()).padStart(3, "0")
  return { time, ms, day }
}

function getLevelVisuals(level?: CanonicalLogLevel) {
  switch (level) {
    case "WARNING":
      return {
        headerWash: "from-amber-50/75 via-white to-white",
        iconWrap: "bg-amber-50 text-amber-600 ring-1 ring-amber-200/80",
      }
    case "ERROR":
      return {
        headerWash: "from-rose-50/75 via-white to-white",
        iconWrap: "bg-rose-50 text-rose-600 ring-1 ring-rose-200/80",
      }
    case "CRITICAL":
      return {
        headerWash: "from-rose-100/75 via-white to-white",
        iconWrap: "bg-[#b4235a] text-white ring-1 ring-[#9f1239]/25",
      }
    default:
      return {
        headerWash: "from-sky/45 via-white to-white",
        iconWrap: "bg-sky/85 text-brand ring-1 ring-brand/15",
      }
  }
}

function describeHttpStatus(code: number): string {
  if (code >= 200 && code < 300) return `Thành công (${code})`
  if (code === 401) return "Chưa đăng nhập (401)"
  if (code === 403) return "Không đủ quyền (403)"
  if (code === 404) return "Không tìm thấy (404)"
  if (code === 429) return "Quá nhiều yêu cầu (429)"
  if (code >= 400 && code < 500) return `Yêu cầu lỗi (${code})`
  if (code >= 500) return `Lỗi máy chủ (${code})`
  return `HTTP ${code}`
}

function formatSourceLabel(source?: string | null): string | null {
  if (!source) return null
  const clean = source.trim()
  if (!clean) return null
  if (clean.toUpperCase() === "API") return "Máy chủ API"
  if (clean.toLowerCase() === "worker") return "Tiến trình nền"
  return clean
}

function httpMethodBadgeClass(method?: string | null): string {
  switch ((method ?? "").toUpperCase()) {
    case "GET":
      return "bg-emerald-600 text-white"
    case "POST":
      return "bg-brand text-white"
    case "PUT":
    case "PATCH":
      return "bg-amber-500 text-white"
    case "DELETE":
      return "bg-rose-600 text-white"
    default:
      return "bg-navy text-white"
  }
}

function isSystemActorName(name?: string | null): boolean {
  if (!name) return true
  const lower = name.trim().toLowerCase()
  return (
    lower === "hệ thống" ||
    lower === "system" ||
    lower === "campusjob" ||
    lower === "worker" ||
    lower.includes("worker")
  )
}

function isLocalIp(ip?: string | null): boolean {
  if (!ip) return false
  const clean = ip.trim().toLowerCase()
  return clean === "::1" || clean === "127.0.0.1" || clean === "::ffff:127.0.0.1"
}

function CopyIcon({ copied }: { copied: boolean }) {
  if (copied) {
    return (
      <svg viewBox="0 0 20 20" className="size-3.5 text-[#12793a]" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
        <path d="m4.5 10.5 3.5 3.5 7.5-8" />
      </svg>
    )
  }
  return (
    <svg viewBox="0 0 20 20" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      <rect x="7" y="7" width="10" height="10" rx="1.8" />
      <path d="M13 7V4.5A1.5 1.5 0 0 0 11.5 3h-7A1.5 1.5 0 0 0 3 4.5v7A1.5 1.5 0 0 0 4.5 13H7" />
    </svg>
  )
}

const JSON_TOKEN_REGEX =
  /("(?:\\u[a-fA-F0-9]{4}|\\[^u]|[^\\"])*"(\s*:)?|\b(?:true|false|null)\b|-?\d+(?:\.\d*)?(?:[eE][+-]?\d+)?)/g

function renderHighlightedJson(json: string): ReactNode[] {
  const nodes: ReactNode[] = []
  let lastIndex = 0
  let match: RegExpExecArray | null
  let key = 0

  JSON_TOKEN_REGEX.lastIndex = 0
  while ((match = JSON_TOKEN_REGEX.exec(json)) !== null) {
    if (match.index > lastIndex) {
      nodes.push(
        <span key={key++} className="text-slate-400">
          {json.slice(lastIndex, match.index)}
        </span>,
      )
    }

    const token = match[0]
    const isKey = Boolean(match[2])
    let cls = "text-amber-300"
    if (isKey) {
      cls = "text-sky-300"
    } else if (token.startsWith('"')) {
      cls = "text-emerald-300"
    } else if (token === "true" || token === "false") {
      cls = "text-violet-300"
    } else if (token === "null") {
      cls = "text-rose-300"
    }

    nodes.push(
      <span key={key++} className={cls}>
        {token}
      </span>,
    )
    lastIndex = match.index + token.length
  }

  if (lastIndex < json.length) {
    nodes.push(
      <span key={key++} className="text-slate-400">
        {json.slice(lastIndex)}
      </span>,
    )
  }

  return nodes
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
  const [copiedField, setCopiedField] = useState<"event" | "trace" | "actor" | "path" | null>(null)
  const [stackExpanded, setStackExpanded] = useState(false)
  const [jsonExpanded, setJsonExpanded] = useState(false)
  const json = query.data ? formatLogJson(query.data) : ""
  const highlightedJson = useMemo(() => (json && jsonExpanded ? renderHighlightedJson(json) : null), [json, jsonExpanded])
  const levelMeta = query.data ? normalizeLogLevel(query.data.level) : null
  const categoryMeta = query.data ? normalizeLogCategory(query.data.category) : null
  const eventMeta = query.data ? findEventTypeInfo(query.data.eventType) : undefined
  const levelVisuals = getLevelVisuals(levelMeta?.key)
  const timeParts = query.data ? splitDateTimeWithMs(query.data.createdAtUtc) : null
  const sourceLabel = formatSourceLabel(query.data?.source)
  const parsedDetails = useMemo(
    () => (query.data ? parseLogDetails(query.data.detailsJson) : null),
    [query.data],
  )

  useBodyScrollLock(true)

  useEffect(() => {
    const previousFocus = document.activeElement instanceof HTMLElement ? document.activeElement : null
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
    setJsonExpanded(false)
    setCopiedField(null)
  }, [id])

  const copyField = async (field: "event" | "trace" | "actor" | "path", value: string) => {
    try {
      await navigator.clipboard.writeText(value)
      setCopiedField(field)
      setTimeout(() => setCopiedField(current => (current === field ? null : current)), 2000)
    } catch {
      // ignore clipboard errors when blocked by browser permissions
    }
  }

  const hasHttpEndpoint = Boolean(query.data && (query.data.requestMethod || query.data.requestPath))

  const actorDisplay = query.data?.actorDisplayName || query.data?.actorUserId || "Hệ thống"
  const isSystemActor = !query.data?.actorDisplayName && !query.data?.actorUserId
    ? true
    : isSystemActorName(query.data?.actorDisplayName)
  const displayMessage = query.data?.message === "Bài viết khớp quy tắc kiểm duyệt tự động."
    ? "Bài viết bị gắn cờ."
    : (query.data?.message || "—")

  return (
    <div
      className="manager-shell fixed inset-0 z-50 flex justify-end overscroll-contain bg-slate-950/35 backdrop-blur-[3px] sm:p-3.5"
      onMouseDown={event => { if (event.target === event.currentTarget) onClose() }}
    >
      <section
        ref={panelRef}
        role="dialog"
        aria-modal="true"
        aria-labelledby={headingId}
        aria-describedby={headingId + "-intro"}
        className="flex h-full w-full max-w-[560px] flex-col overflow-hidden rounded-l-3xl border border-slate-200/90 bg-white shadow-[0_24px_64px_-16px_rgba(15,23,42,0.28)] motion-safe:animate-[admin-log-drawer-in_180ms_ease-out] sm:rounded-3xl"
      >
        {/* Header: Tiêu đề sự kiện trước -> Mô tả dễ hiểu -> Nhãn trạng thái gọn */}
        <header className={"shrink-0 border-b border-slate-200/80 bg-gradient-to-b px-5 pb-4 pt-5 " + levelVisuals.headerWash}>
          <div className="flex items-start gap-3.5">
            <span className={"grid size-10 shrink-0 place-items-center rounded-2xl " + levelVisuals.iconWrap} aria-hidden="true">
              {levelMeta?.key === "ERROR" || levelMeta?.key === "CRITICAL" ? (
                <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
                  <circle cx="12" cy="12" r="9" />
                  <path d="M12 8v5M12 16h.01" />
                </svg>
              ) : levelMeta?.key === "WARNING" ? (
                <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
                  <path d="M10.3 3.9 2.6 17.5a2 2 0 0 0 1.7 3h15.4a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0Z" />
                  <path d="M12 9v4M12 17h.01" />
                </svg>
              ) : (
                <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
                  <path d="M7 3h8l4 4v14H5V3h2ZM14 3v5h5M8 12h8M8 16h6" />
                </svg>
              )}
            </span>

            <div className="min-w-0 flex-1">
              <div className="flex flex-wrap items-baseline gap-x-2 gap-y-0.5">
                <h2 id={headingId} className="break-words font-display text-lg font-bold leading-snug tracking-tight text-navy">
                  {eventMeta ? eventMeta.name : `Chi tiết nhật ký #${id}`}
                </h2>
                <span className="font-mono text-xs font-medium text-slate-400">#{id}</span>
              </div>
              <p id={headingId + "-intro"} className="mt-1 text-xs leading-relaxed text-slate-500">
                {eventMeta ? eventMeta.description : "Thông tin chi tiết của sự kiện được ghi nhận trong hệ thống CampusJob."}
              </p>

              {query.data && (
                <div className="mt-2.5 flex flex-wrap items-center gap-1.5">
                  {levelMeta && (
                    <span className={"inline-flex items-center gap-1.5 rounded-full px-2.5 py-0.5 text-[11px] font-semibold " + levelMeta.badgeClass}>
                      <span className={"size-1.5 rounded-full " + levelMeta.dotClass} aria-hidden="true" />
                      {levelMeta.label}
                    </span>
                  )}
                  {categoryMeta && (
                    <span className={"inline-flex items-center rounded-full px-2.5 py-0.5 text-[11px] font-semibold " + categoryMeta.badgeClass}>
                      {categoryMeta.label}
                    </span>
                  )}
                  {query.data.statusCode != null && (
                    <span className={"inline-flex items-center rounded-full px-2.5 py-0.5 text-[11px] font-semibold " + httpStatusBadgeClass(query.data.statusCode)}>
                      {describeHttpStatus(query.data.statusCode)}
                    </span>
                  )}
                </div>
              )}
            </div>

            <button
              ref={closeButtonRef}
              type="button"
              aria-label="Đóng chi tiết nhật ký"
              onClick={onClose}
              className="grid size-8 shrink-0 place-items-center rounded-full border border-slate-200/80 bg-white text-slate-400 shadow-2xs transition hover:border-slate-300 hover:bg-slate-50 hover:text-navy cursor-pointer"
            >
              <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" aria-hidden="true">
                <path d="m6 6 12 12M18 6 6 18" />
              </svg>
            </button>
          </div>
        </header>

        {/* Nội dung cuộn */}
        <div className="custom-scrollbar min-h-0 flex-1 space-y-3.5 overflow-y-auto bg-[#f8fafc] px-5 py-4" aria-busy={query.loading}>
          <DataState loading={query.loading} error={query.error} retry={query.reload} />

          {query.data && <>
            {/* Khối 1: Thông tin chính — ưu tiên nội dung dễ đọc với người quản trị */}
            <section
              className="overflow-hidden rounded-2xl border border-slate-200/85 bg-white shadow-[0_1px_2px_rgba(15,23,42,0.04)]"
              aria-labelledby={headingId + "-summary"}
            >
              <div className="border-b border-slate-100 bg-slate-50/70 px-4 py-2">
                <h3 id={headingId + "-summary"} className="inline-flex items-center gap-1.5 text-[11px] font-bold uppercase tracking-wider text-slate-500">
                  <svg viewBox="0 0 20 20" className="size-3.5 text-brand" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <circle cx="10" cy="10" r="7.5" />
                    <path d="M10 9v4.5M10 6.5h.01" />
                  </svg>
                  Thông tin chính
                </h3>
              </div>

              <dl className="divide-y divide-slate-100 px-4 text-xs">
                {/* Nội dung sự kiện */}
                <div className="grid grid-cols-[124px_minmax(0,1fr)] items-start gap-3 py-2.5">
                  <dt className="pt-0.5 font-medium text-slate-500">Nội dung</dt>
                  <dd className="whitespace-pre-wrap break-words text-right font-medium leading-relaxed text-navy">
                    {displayMessage}
                  </dd>
                </div>

                {/* Lý do / Mã lỗi (nếu có) */}
                {(parsedDetails?.reason || parsedDetails?.errorCode) && (
                  <div className="grid grid-cols-[124px_minmax(0,1fr)] items-start gap-3 py-2.5">
                    <dt className="pt-0.5 font-medium text-slate-500">Lý do / Mã lỗi</dt>
                    <dd className="break-words text-right leading-relaxed text-navy">
                      {parsedDetails.errorCode && (
                        <span className="mr-1.5 inline-block rounded-md border border-pink/80 bg-rose-50 px-2 py-0.5 font-mono text-[11px] font-semibold text-[#b4235a]">
                          {parsedDetails.errorCode}
                        </span>
                      )}
                      {parsedDetails.reason || ""}
                    </dd>
                  </div>
                )}

                {/* Người thực hiện */}
                <div className="grid grid-cols-[124px_minmax(0,1fr)] items-center gap-3 py-2.5">
                  <dt className="font-medium text-slate-500">Người thực hiện</dt>
                  <dd className="min-w-0 text-right">
                    {isSystemActor ? (
                      <span className="inline-flex items-center gap-1.5 rounded-full border border-slate-200/80 bg-slate-50 px-2.5 py-0.5 text-xs font-semibold text-slate-600">
                        <svg viewBox="0 0 20 20" className="size-3 text-slate-400" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" aria-hidden="true">
                          <path d="M3 6h14M3 10h14M3 14h14" />
                        </svg>
                        Hệ thống
                      </span>
                    ) : (
                      <div className="inline-flex max-w-full items-center gap-2">
                        <span className="grid size-6 shrink-0 place-items-center rounded-full bg-sky font-display text-[11px] font-bold text-brand">
                          {actorDisplay.slice(0, 1).toUpperCase()}
                        </span>
                        <span className="truncate text-[13px] font-semibold text-navy" title={actorDisplay}>
                          {actorDisplay}
                        </span>
                      </div>
                    )}
                  </dd>
                </div>

                {/* Thời gian ghi nhận */}
                <div className="grid grid-cols-[124px_minmax(0,1fr)] items-center gap-3 py-2.5">
                  <dt className="font-medium text-slate-500">Thời gian</dt>
                  <dd
                    className="text-right font-mono tabular-nums"
                    title={timeParts ? `${timeParts.time}.${timeParts.ms} · ${timeParts.day} (GMT+7)` : undefined}
                  >
                    {timeParts ? (
                      <span className="inline-flex items-baseline justify-end gap-1.5">
                        <span className="font-semibold text-navy">{timeParts.time}</span>
                        <span className="text-slate-400">·</span>
                        <span className="text-slate-600">{timeParts.day}</span>
                      </span>
                    ) : (
                      <span className="text-navy">{dateTime(query.data.createdAtUtc)}</span>
                    )}
                  </dd>
                </div>

                {/* Địa chỉ truy cập (IP) */}
                {parsedDetails?.ipAddress && (
                  <div className="grid grid-cols-[124px_minmax(0,1fr)] items-center gap-3 py-2.5">
                    <dt className="font-medium text-slate-500">Địa chỉ truy cập</dt>
                    <dd className="text-right">
                      {isLocalIp(parsedDetails.ipAddress) ? (
                        <span className="inline-flex items-center gap-1.5 rounded-lg border border-slate-200/80 bg-slate-50 px-2.5 py-0.5 text-[11.5px] text-navy">
                          <span className="font-medium">Máy nội bộ</span>
                          <span className="font-mono text-[11px] text-slate-400">({parsedDetails.ipAddress})</span>
                        </span>
                      ) : (
                        <span className="inline-block rounded-lg border border-slate-200/80 bg-slate-50 px-2.5 py-0.5 font-mono text-[11.5px] text-navy">
                          {parsedDetails.ipAddress}
                        </span>
                      )}
                    </dd>
                  </div>
                )}
              </dl>
            </section>

            {/* Khối 2 (nếu có): Thay đổi dữ liệu (Trước → Sau) */}
            {parsedDetails && parsedDetails.diffRows.length > 0 && (
              <section
                className="overflow-hidden rounded-2xl border border-slate-200/85 bg-white shadow-[0_1px_2px_rgba(15,23,42,0.04)]"
                aria-labelledby={headingId + "-diff"}
              >
                <div className="flex flex-wrap items-center justify-between gap-2 border-b border-slate-100 bg-slate-50/70 px-4 py-2">
                  <h3 id={headingId + "-diff"} className="text-[11px] font-bold uppercase tracking-wider text-slate-500">
                    Thay đổi dữ liệu (Trước → Sau)
                  </h3>
                  <div className="flex flex-wrap items-center gap-1.5 text-[11px]">
                    {parsedDetails.entity && (
                      <span className="rounded-full bg-lilac/70 px-2.5 py-0.5 font-mono font-semibold text-[#5b34c9]">
                        {parsedDetails.entity}{parsedDetails.targetId ? ` #${parsedDetails.targetId}` : ""}
                      </span>
                    )}
                    {parsedDetails.operation && (
                      <span className="rounded-full border border-slate-200/80 bg-white px-2.5 py-0.5 font-mono font-medium text-ink-soft">
                        {parsedDetails.operation}
                      </span>
                    )}
                  </div>
                </div>
                <div className="custom-scrollbar overflow-x-auto">
                  <table className="w-full border-collapse text-left text-xs">
                    <thead>
                      <tr className="border-b border-slate-100 bg-slate-50/50 text-[10px] font-bold uppercase tracking-wider text-slate-500">
                        <th className="px-4 py-2">Trường</th>
                        <th className="px-3 py-2">Trước</th>
                        <th className="px-4 py-2">Sau</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-100 font-mono text-[11px]">
                      {parsedDetails.diffRows.map(row => (
                        <tr key={row.field} className={row.changed ? "bg-amber-50/45" : ""}>
                          <td className="px-4 py-2 align-top font-semibold text-navy break-words">{row.field}</td>
                          <td className={"px-3 py-2 align-top break-all " + (row.changed ? "text-[#b4235a] line-through decoration-[#b4235a]/45" : "text-slate-500")}>
                            {row.before}
                          </td>
                          <td className={"px-4 py-2 align-top break-all " + (row.changed ? "font-semibold text-[#12793a]" : "text-slate-500")}>
                            {row.after}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </section>
            )}

            {/* Khối 3 (nếu có): Chi tiết ngoại lệ hệ thống */}
            {parsedDetails?.exception && (
              <section
                className="overflow-hidden rounded-2xl border border-rose-200/90 bg-white shadow-[0_1px_2px_rgba(190,18,60,0.06)]"
                aria-labelledby={headingId + "-exception"}
              >
                <div className="flex flex-wrap items-center justify-between gap-2 border-b border-rose-100 bg-rose-50/75 px-4 py-2">
                  <h3 id={headingId + "-exception"} className="inline-flex items-center gap-1.5 text-[11px] font-bold uppercase tracking-wider text-[#b4235a]">
                    <svg viewBox="0 0 20 20" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                      <circle cx="10" cy="10" r="7.5" />
                      <path d="M10 6.5v4M10 13.5h.01" />
                    </svg>
                    Chi tiết ngoại lệ hệ thống
                  </h3>
                  {parsedDetails.exception.stackTrace && (
                    <button
                      type="button"
                      onClick={() => setStackExpanded(v => !v)}
                      className="rounded-full border border-rose-200 bg-white px-2.5 py-0.5 text-[11px] font-semibold text-[#b4235a] transition hover:bg-rose-50 cursor-pointer"
                    >
                      {stackExpanded ? "Thu gọn dấu vết lỗi" : "Xem dấu vết lỗi"}
                    </button>
                  )}
                </div>
                <div className="p-4">
                  <p className="break-all font-mono text-xs font-semibold text-[#881337]">
                    {parsedDetails.exception.type}
                  </p>
                  {parsedDetails.exception.innerType && (
                    <p className="mt-1.5 break-all font-mono text-[11px] text-[#9f1239]">
                      Ngoại lệ gốc: {parsedDetails.exception.innerType}
                    </p>
                  )}
                  {(parsedDetails.exception.databaseErrorCode != null || parsedDetails.exception.providerErrorNumber != null) && (
                    <p className="mt-1.5 font-mono text-[11px] text-[#9f1239]">
                      Mã lỗi CSDL: {String(parsedDetails.exception.databaseErrorCode ?? "—")} · Mã nhà cung cấp: {String(parsedDetails.exception.providerErrorNumber ?? "—")}
                    </p>
                  )}
                  {parsedDetails.exception.stackTrace && stackExpanded && (
                    <pre className="custom-scrollbar mt-3 max-h-56 overflow-auto rounded-xl bg-[#0d1526] p-3.5 font-mono text-[11px] leading-4 text-rose-100 whitespace-pre-wrap break-all">
                      <code>{parsedDetails.exception.stackTrace}</code>
                    </pre>
                  )}
                </div>
              </section>
            )}

            {/* Khối 4: Chi tiết kỹ thuật — tách riêng các thông số tra soát sâu */}
            <section
              className="overflow-hidden rounded-2xl border border-slate-200/85 bg-white shadow-[0_1px_2px_rgba(15,23,42,0.04)]"
              aria-labelledby={headingId + "-tech"}
            >
              <div className="flex flex-wrap items-center justify-between gap-2 border-b border-slate-100 bg-slate-50/70 px-4 py-2">
                <h3 id={headingId + "-tech"} className="inline-flex items-center gap-1.5 text-[11px] font-bold uppercase tracking-wider text-slate-500">
                  <svg viewBox="0 0 20 20" className="size-3.5 text-slate-400" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <path d="m7 6-4 4 4 4M13 6l4 4-4 4M11 4l-2 12" />
                  </svg>
                  Chi tiết kỹ thuật
                </h3>
                {query.data.durationMilliseconds != null && (
                  <span
                    title="Thời gian máy chủ xử lý yêu cầu"
                    className={
                      "inline-flex items-center gap-1 rounded-full px-2 py-0.5 font-mono text-[10.5px] font-semibold " +
                      (query.data.durationMilliseconds >= 1000
                        ? "bg-butter text-[#8a6a00]"
                        : "border border-slate-200/80 bg-white text-slate-500")
                    }
                  >
                    Xử lý {query.data.durationMilliseconds} ms
                  </span>
                )}
              </div>

              <dl className="divide-y divide-slate-100 px-4 text-xs">
                {/* Đường dẫn API (gọn 1 thanh, không hộp lồng hộp) */}
                {hasHttpEndpoint && (
                  <div className="py-2.5">
                    <dt className="mb-1.5 text-[11px] font-medium text-slate-500">Đường dẫn API được gọi</dt>
                    <dd>
                      <div className="flex items-center gap-2 rounded-xl border border-slate-200/80 bg-slate-50/80 px-2.5 py-1.5">
                        {query.data.requestMethod && (
                          <span className={"shrink-0 rounded-md px-1.5 py-0.5 font-mono text-[10.5px] font-bold tracking-wide " + httpMethodBadgeClass(query.data.requestMethod)}>
                            {query.data.requestMethod}
                          </span>
                        )}
                        {query.data.requestPath && (
                          <>
                            <span className="min-w-0 flex-1 break-all font-mono text-[11.5px] font-medium text-navy">
                              {query.data.requestPath}
                            </span>
                            <button
                              type="button"
                              title="Sao chép đường dẫn API"
                              aria-label="Sao chép đường dẫn API"
                              onClick={() => void copyField("path", query.data!.requestPath!)}
                              className="grid size-6 shrink-0 place-items-center rounded-md text-slate-400 transition hover:bg-white hover:text-navy cursor-pointer"
                            >
                              <CopyIcon copied={copiedField === "path"} />
                            </button>
                          </>
                        )}
                      </div>
                    </dd>
                  </div>
                )}

                {/* Mã sự kiện */}
                <div className="grid grid-cols-[124px_minmax(0,1fr)] items-center gap-3 py-2.5">
                  <dt className="font-medium text-slate-500">Mã sự kiện</dt>
                  <dd className="min-w-0 text-right">
                    <button
                      type="button"
                      title="Bấm để sao chép mã sự kiện"
                      aria-label="Sao chép mã sự kiện"
                      onClick={() => void copyField("event", query.data!.eventType)}
                      className="inline-flex max-w-full items-center gap-1.5 rounded-lg border border-slate-200/80 bg-slate-50 px-2.5 py-0.5 font-mono text-[11.5px] font-semibold text-navy transition hover:border-slate-300 hover:bg-slate-100/80 cursor-pointer"
                    >
                      <span className="truncate">{query.data.eventType}</span>
                      <span className="text-slate-400">
                        <CopyIcon copied={copiedField === "event"} />
                      </span>
                    </button>
                  </dd>
                </div>

                {/* Nguồn ghi nhận */}
                {sourceLabel && (
                  <div className="grid grid-cols-[124px_minmax(0,1fr)] items-center gap-3 py-2.5">
                    <dt className="font-medium text-slate-500">Nguồn ghi nhận</dt>
                    <dd className="text-right font-medium text-navy" title={query.data.source ?? undefined}>
                      {sourceLabel}
                    </dd>
                  </div>
                )}

                {/* Mã tài khoản (nếu có) */}
                {query.data.actorDisplayName && query.data.actorUserId && (
                  <div className="grid grid-cols-[124px_minmax(0,1fr)] items-center gap-3 py-2.5">
                    <dt className="font-medium text-slate-500">Mã tài khoản</dt>
                    <dd className="min-w-0 text-right">
                      <button
                        type="button"
                        title={`Bấm để sao chép: ${query.data.actorUserId}`}
                        aria-label="Sao chép mã tài khoản"
                        onClick={() => void copyField("actor", query.data!.actorUserId!)}
                        className="inline-flex max-w-full items-center gap-1.5 rounded-lg border border-slate-200/80 bg-slate-50 px-2.5 py-0.5 font-mono text-[11px] text-slate-600 transition hover:border-slate-300 hover:bg-slate-100/80 cursor-pointer"
                      >
                        <span className="max-w-[220px] truncate">{query.data.actorUserId}</span>
                        <span className="text-slate-400">
                          <CopyIcon copied={copiedField === "actor"} />
                        </span>
                      </button>
                    </dd>
                  </div>
                )}

                {/* Mã truy vết */}
                {query.data.traceId && (
                  <div className="grid grid-cols-[124px_minmax(0,1fr)] items-start gap-3 py-2.5">
                    <dt className="pt-0.5">
                      <span className="block font-medium text-slate-500">Mã truy vết</span>
                      <span className="mt-0.5 block text-[10.5px] leading-tight text-slate-400">
                        Nhóm sự kiện cùng lượt
                      </span>
                    </dt>
                    <dd className="min-w-0 text-right">
                      <div className="inline-flex max-w-full flex-wrap items-center justify-end gap-1.5">
                        <button
                          type="button"
                          title={`Bấm để sao chép: ${query.data.traceId}`}
                          aria-label="Sao chép mã truy vết"
                          onClick={() => void copyField("trace", query.data!.traceId!)}
                          className="inline-flex max-w-[200px] items-center gap-1.5 rounded-lg border border-slate-200/80 bg-slate-50 px-2 py-0.5 font-mono text-[11px] text-navy transition hover:border-slate-300 hover:bg-slate-100/80 cursor-pointer"
                        >
                          <span className="truncate">{query.data.traceId}</span>
                          <span className="shrink-0 text-slate-400">
                            <CopyIcon copied={copiedField === "trace"} />
                          </span>
                        </button>
                        {onFilterTrace && (
                          <button
                            type="button"
                            onClick={() => {
                              onFilterTrace(query.data!.traceId!)
                              onClose()
                            }}
                            className="inline-flex h-6 items-center gap-1 rounded-full border border-brand/20 bg-sky/75 px-2.5 text-[11px] font-semibold text-brand transition hover:border-brand/40 hover:bg-sky cursor-pointer"
                          >
                            <svg viewBox="0 0 20 20" className="size-3" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                              <path d="M3 5h14l-5.5 6.2V16l-3-1.5v-3.3L3 5Z" />
                            </svg>
                            Lọc liên quan
                          </button>
                        )}
                      </div>
                    </dd>
                  </div>
                )}
              </dl>
            </section>

            {/* Khối 5: Dữ liệu gốc (JSON) — thu gọn mặc định để giao diện thoáng, bấm mở khi cần */}
            <section
              className="overflow-hidden rounded-2xl border border-slate-200/85 bg-white shadow-[0_1px_2px_rgba(15,23,42,0.04)]"
              aria-labelledby={headingId + "-json"}
            >
              <div className="flex items-center justify-between gap-2 px-4 py-2.5">
                <button
                  type="button"
                  aria-expanded={jsonExpanded}
                  onClick={() => setJsonExpanded(v => !v)}
                  className="flex min-w-0 flex-1 items-center gap-2 text-left cursor-pointer"
                >
                  <svg
                    viewBox="0 0 20 20"
                    className={"size-3.5 shrink-0 text-slate-400 transition-transform " + (jsonExpanded ? "rotate-90" : "")}
                    fill="none"
                    stroke="currentColor"
                    strokeWidth="2"
                    strokeLinecap="round"
                    strokeLinejoin="round"
                    aria-hidden="true"
                  >
                    <path d="m7.5 5 5 5-5 5" />
                  </svg>
                  <h3 id={headingId + "-json"} className="text-[11px] font-bold uppercase tracking-wider text-slate-600">
                    Dữ liệu gốc (JSON)
                  </h3>
                  <span className="text-[11px] text-slate-400">
                    {jsonExpanded ? "Thu gọn" : "Xem chi tiết"}
                  </span>
                </button>

                <button
                  type="button"
                  aria-label="Sao chép dữ liệu JSON"
                  disabled={copyState === "copying"}
                  onClick={() => void copy()}
                  className={
                    "inline-flex h-7 shrink-0 items-center gap-1.5 rounded-full border px-2.5 text-[11px] font-semibold transition disabled:opacity-60 cursor-pointer " +
                    (copyState === "copied"
                      ? "border-emerald-200 bg-emerald-50 text-[#12793a]"
                      : "border-slate-200/90 bg-slate-50 text-slate-600 hover:border-slate-300 hover:bg-slate-100 hover:text-navy")
                  }
                >
                  <CopyIcon copied={copyState === "copied"} />
                  {copyState === "copied" ? "Đã sao chép" : copyState === "copying" ? "Đang sao chép…" : "Sao chép"}
                </button>
              </div>

              {jsonExpanded && (
                <pre
                  tabIndex={0}
                  aria-label="Nội dung JSON của nhật ký"
                  className="custom-scrollbar max-h-64 overflow-auto border-t border-slate-800 bg-[#0d1526] p-4 font-mono text-[11.5px] leading-5 text-slate-200"
                >
                  <code>{highlightedJson}</code>
                </pre>
              )}

              {copyState === "error" && (
                <p className="border-t border-rose-100 bg-rose-50 px-4 py-2 text-[11px] text-danger" role="alert">
                  Không thể tự sao chép. Bạn có thể mở rộng và chọn nội dung JSON để sao chép thủ công.
                </p>
              )}
              {copyState === "copied" && (
                <span className="sr-only" role="status">
                  Đã sao chép JSON vào bộ nhớ tạm.
                </span>
              )}
            </section>
          </>}
        </div>

        {/* Footer gọn gàng, không lặp nút */}
        <footer className="flex shrink-0 items-center justify-between gap-3 border-t border-slate-200/80 bg-white px-5 py-3">
          <span className="hidden items-center gap-1.5 text-[11.5px] text-slate-400 sm:inline-flex">
            Nhấn
            <kbd className="rounded-md border border-slate-200 bg-slate-50 px-1.5 py-0.5 font-mono text-[10px] font-semibold text-slate-500 shadow-2xs">
              Esc
            </kbd>
            để đóng
          </span>
          <button
            type="button"
            onClick={onClose}
            className="ml-auto inline-flex h-9 items-center justify-center rounded-full bg-brand px-6 text-xs font-semibold text-white shadow-[0_6px_16px_-6px_rgba(29,78,216,.65)] transition hover:bg-[#1741b8] active:scale-[0.98] cursor-pointer"
          >
            Đóng
          </button>
        </footer>
      </section>
    </div>
  )
}

function formatLogJson(log: SystemLogDetail): string {
  let details: unknown = log.detailsJson
  if (log.detailsJson) {
    try { details = JSON.parse(log.detailsJson) }
    catch { /* Keep unstructured details as a string in the JSON record. */ }
  }
  return JSON.stringify({ ...log, detailsJson: details }, null, 2)
}
